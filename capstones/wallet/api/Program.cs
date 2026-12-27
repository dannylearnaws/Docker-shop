using Amazon.EventBridge;
using Amazon.SQS;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<WalletDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Wallet")));
builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAWSService<IAmazonEventBridge>();
builder.Services.AddAWSService<IAmazonSQS>();
builder.Services.AddScoped<TransferService>();
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddHostedService<BigTransferAlarm>();
builder.Services.AddHealthChecks();

var app = builder.Build();
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<WalletDb>().Database.MigrateAsync();
    return;
}

app.MapHealthChecks("/health");
var api = app.MapGroup("/api");

api.MapGet("/accounts", (WalletDb db) => db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync());

api.MapGet("/accounts/{id:int}/entries", (int id, WalletDb db) =>
    db.Entries.AsNoTracking().Where(e => e.AccountId == id).OrderByDescending(e => e.Id).Take(20)
        .Select(e => new { e.Id, e.Amount, e.Text, e.At }).ToListAsync());

// The browser makes the key. The same key twice means: the same transfer, only once.
api.MapPost("/transfers/{key:guid}", async (Guid key, Send input, TransferService service, CancellationToken token) =>
{
    if (input.Amount is <= 0 or > 10_000 || decimal.Round(input.Amount, 2) != input.Amount)
        return Results.Problem("Please enter an amount between 0.01 and 10,000.", statusCode: 400);

    return await service.SendAsync(key, input.FromId, input.ToId, input.Amount, token) switch
    {
        Outcome.Done => Results.Created(),
        Outcome.AlreadyDone => Results.Ok(new { Message = "This transfer was already done." }),
        Outcome.NotEnough => Results.Problem("There isn't enough money in this account.", statusCode: 422),
        _ => Results.NotFound()
    };
});

// Do the balances match the ledger? A bank checks this every night.
api.MapGet("/check", async (WalletDb db) =>
{
    var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id)
        .Select(a => new { a.Owner, a.Balance, Ledger = db.Entries.Where(e => e.AccountId == a.Id).Sum(e => e.Amount) }).ToListAsync();
    return new { Correct = accounts.All(a => a.Balance == a.Ledger), Accounts = accounts };
});

app.Run();

public record Send(int FromId, int ToId, decimal Amount);
