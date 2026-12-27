using Confluent.Kafka;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
var redis = builder.Configuration.GetConnectionString("Redis")!;
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
builder.Services.AddSingleton<IProducer<string, string>>(_ =>
    new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = builder.Configuration["Kafka"], Acks = Acks.All }).Build());
builder.Services.AddSignalR().AddStackExchangeRedis(redis);
builder.Services.AddSingleton<DriverSimulator>();
builder.Services.AddHostedService<PositionReader>();
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapHealthChecks("/health");
app.MapHub<TrackingHub>("/api/tracking");
app.MapGet("/api/streets", () => Route.Streets);

app.MapPost("/api/orders", (DriverSimulator driver, IHostApplicationLifetime life, ILogger<Program> logger) =>
{
    var id = Random.Shared.Next(1000, 9999).ToString();
    _ = Task.Run(async () =>
    {
        try { await driver.DriveAsync(id, life.ApplicationStopping); }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "Order {OrderId} lost its driver", id); }
    });
    return Results.Accepted(value: new { Id = id });
});

app.Run();
