using System.Text.Json;
using Confluent.Kafka;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
builder.Services.AddSingleton<Stock>();
builder.Services.AddSingleton<IProducer<string, string>>(_ => new ProducerBuilder<string, string>(
    new ProducerConfig { BootstrapServers = builder.Configuration["Kafka"], Acks = Acks.All, EnableIdempotence = true, LingerMs = 5 }).Build());
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapHealthChecks("/health");
await app.Services.GetRequiredService<Stock>().OpenAsync(app.Configuration.GetValue("Tickets", 100));

app.MapGet("/api/sales", async (Stock stock) => new { Left = await stock.LeftAsync() });

app.MapPost("/api/sales", async (Buy input, Stock stock, IProducer<string, string> kafka, ILogger<Program> logger) =>
{
    var customer = input.Customer.Trim();
    if (customer.Length is < 1 or > 50) return Results.Problem("Please tell us your name.", statusCode: 400);

    switch (await stock.TakeAsync(customer))
    {
        case Claim.SoldOut: return Results.Problem("Sorry, the concert is sold out.", statusCode: 410);
        case Claim.AlreadyHasOne: return Results.Problem("You already have a ticket.", statusCode: 409);
    }

    var sold = new TicketSold(Guid.NewGuid(), customer, DateTime.UtcNow);
    try
    {
        await kafka.ProduceAsync("tickets-sold",
            new Message<string, string> { Key = customer, Value = JsonSerializer.Serialize(sold) });
        return Results.Accepted(value: new { sold.Id });
    }
    catch (ProduceException<string, string> e)
    {
        logger.LogError(e, "Kafka is down, the ticket goes back");
        await stock.GiveBackAsync(customer);
        return Results.Problem("Please try again in a moment.", statusCode: 503);
    }
});

app.Run();

public record Buy(string Customer);
public record TicketSold(Guid Id, string Customer, DateTime At);
