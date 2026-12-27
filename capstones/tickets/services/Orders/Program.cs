using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<OrdersDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Orders")));
builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAWSService<IAmazonSimpleNotificationService>();
builder.Services.AddAWSService<IAmazonSQS>();
builder.Services.AddHostedService<OrderWriter>();
builder.Services.AddHostedService<Mailer>();
builder.Services.AddHealthChecks();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<OrdersDb>().Database.EnsureCreatedAsync();

app.MapHealthChecks("/health");
app.MapGet("/api/orders", async (OrdersDb db) => new
{
    Saved = await db.Orders.CountAsync(),
    Mailed = await db.Orders.CountAsync(o => o.Mailed),
    Latest = await db.Orders.OrderByDescending(o => o.SoldAt).Take(5).Select(o => o.Customer).ToListAsync()
});
app.Run();
