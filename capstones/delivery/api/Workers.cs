using System.Text.Json;
using Confluent.Kafka;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;

public class TrackingHub(IConnectionMultiplexer redis) : Hub
{
    public async Task<Position?> Follow(string orderId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, orderId);
        var last = await redis.GetDatabase().StringGetAsync($"position:{orderId}");
        return last.HasValue ? JsonSerializer.Deserialize<Position>((string)last!) : null;
    }
}

// Plays the part of the driver's phone: it sends a position twice a second.
public class DriverSimulator(IProducer<string, string> producer)
{
    public async Task DriveAsync(string orderId, CancellationToken token)
    {
        for (int percent = 0; percent <= 100; percent += 2)
        {
            var position = Route.At(orderId, percent);
            await producer.ProduceAsync("positions",
                new Message<string, string> { Key = orderId, Value = JsonSerializer.Serialize(position) }, token);
            await Task.Delay(percent == 0 ? 2500 : 400, token);
        }
    }
}

public class PositionReader(IConfiguration config, IConnectionMultiplexer redis,
    IHubContext<TrackingHub> hub, ILogger<PositionReader> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stopping) => Task.Run(() => ReadAsync(stopping), stopping);

    private async Task ReadAsync(CancellationToken stopping)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = config["Kafka"], GroupId = "map",
            AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false, AllowAutoCreateTopics = true
        }).Build();
        consumer.Subscribe("positions");

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var message = consumer.Consume(stopping);
                var position = JsonSerializer.Deserialize<Position>(message.Message.Value)!;

                await redis.GetDatabase().StringSetAsync($"position:{position.OrderId}", message.Message.Value, TimeSpan.FromHours(1));
                await hub.Clients.Group(position.OrderId).SendAsync("Moved", position, stopping);
                consumer.Commit(message);

                if (position.Percent == 100) logger.LogInformation("Order {OrderId} delivered", position.OrderId);
            }
            catch (ConsumeException e) { logger.LogWarning("Kafka: {Reason}", e.Error.Reason); await Task.Delay(1000, stopping); }
            catch (OperationCanceledException) { break; }
        }
        consumer.Close();
    }
}
