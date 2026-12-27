using System.Security.Claims;
using Amazon.SQS;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ClinicDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Clinic")));
builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAWSService<IAmazonSQS>();
builder.Services.AddHostedService<ReminderFinder>();
builder.Services.AddHostedService<ReminderSender>();
builder.Services.AddHealthChecks();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();

var app = builder.Build();
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ClinicDb>().Database.MigrateAsync();
    return;
}

app.MapHealthChecks("/health");
var api = app.MapGroup("/api");

// Practice login: a name and a role, without a password. Use Module 15 or Cognito in a real clinic.
api.MapPost("/login", async (Login input, HttpContext context) =>
{
    var role = input.Role == "doctor" ? "doctor" : "patient";
    var identity = new ClaimsIdentity([new(ClaimTypes.Name, input.Name.Trim()), new(ClaimTypes.Role, role)],
        CookieAuthenticationDefaults.AuthenticationScheme);
    await context.SignInAsync(new ClaimsPrincipal(identity));
    return Results.Ok(new { input.Name, Role = role });
});

api.MapGet("/doctors", (ClinicDb db) => db.Doctors.AsNoTracking().OrderBy(d => d.Id).ToListAsync());

api.MapGet("/doctors/{id:int}/free", async (int id, DateOnly day, ClinicDb db) =>
{
    var from = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    var taken = await db.Appointments.Where(a => a.DoctorId == id && a.Start >= from && a.Start < from.AddDays(1))
        .Select(a => a.Start).ToListAsync();
    return Schedule.Slots(day).Where(s => s > DateTime.UtcNow).Except(taken);
});

api.MapPost("/appointments", async (Book input, ClaimsPrincipal user, ClinicDb db) =>
{
    var start = input.Start.UtcDateTime;
    if (!Schedule.IsValid(start, DateTime.UtcNow))
        return Results.Problem("The clinic is closed at that time.", statusCode: 400);

    db.Appointments.Add(new Appointment { DoctorId = input.DoctorId, Patient = user.Identity!.Name!, Start = start });
    try { await db.SaveChangesAsync(); }
    catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
    {
        return Results.Problem("Someone else has just taken that time.", statusCode: 409);
    }
    return Results.Created();
}).RequireAuthorization();

api.MapGet("/appointments", async (ClaimsPrincipal user, ClinicDb db) =>
{
    var query = db.Appointments.AsNoTracking();
    if (!user.IsInRole("doctor")) query = query.Where(a => a.Patient == user.Identity!.Name);
    return await query.OrderBy(a => a.Start)
        .Select(a => new { a.Id, a.Patient, Doctor = a.Doctor!.Name, a.Start, a.ReminderSent }).ToListAsync();
}).RequireAuthorization();

app.Run();

public record Login(string Name, string Role);
public record Book(int DoctorId, DateTimeOffset Start);
