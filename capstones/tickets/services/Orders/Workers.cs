using System.Text.Json;
using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Amazon.SQS.Model;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;

public record TicketSold(Guid Id, string Customer, DateTime At);

// Reads the rush from Kafka, at a speed that the database likes.
public class OrderWriter(IServiceScopeFactory scopes, IAmazonSimpleNotificationService sns,
    IConfiguration config, ILogger<OrderWriter> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stopping) => Task.Run(() => RunAsync(stopping), stopping);

    private async Task RunAsync(CancellationToken stopping)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = config["Kafka"], GroupId = "orders",
            AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false
        }).Build();
        consumer.Subscribe("tickets-sold");

        while (!stopping.IsCancellationRequested)
        {
            ConsumeResult<string, string>? message = null;
            try
            {
                message = consumer.Consume(stopping);
                await SaveAsync(JsonSerializer.Deserialize<TicketSold>(message.Message.Value)!, stopping);
                consumer.Commit(message);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("Order has to wait: {Reason}", e.Message);
                await Task.Delay(2000, stopping);
                if (message is not null) consumer.Seek(message.TopicPartitionOffset);
            }
        }
    }

    private async Task SaveAsync(TicketSold sold, CancellationToken token)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDb>();
        if (!await db.Orders.AnyAsync(o => o.Id == sold.Id, token))
        {
            db.Orders.Add(new Order { Id = sold.Id, Customer = sold.Customer, SoldAt = sold.At });
            await db.SaveChangesAsync(token);
        }
        await sns.PublishAsync(config["Topic"], JsonSerializer.Serialize(sold), token);
    }
}

public class Mailer(IServiceScopeFactory scopes, IAmazonSQS sqs, IConfiguration config, ILogger<Mailer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try { await SendAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("Mail has to wait: {Reason}", e.Message);
                await Task.Delay(3000, stopping);
            }
        }
    }

    private async Task SendAsync(CancellationToken token)
    {
        var response = await sqs.ReceiveMessageAsync(
            new ReceiveMessageRequest(config["MailQueue"]) { WaitTimeSeconds = 20, MaxNumberOfMessages = 10 }, token);
        foreach (var message in response.Messages ?? [])
        {
            var sold = JsonSerializer.Deserialize<TicketSold>(message.Body)!;
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<OrdersDb>().Orders
                .Where(o => o.Id == sold.Id).ExecuteUpdateAsync(s => s.SetProperty(o => o.Mailed, true), token);
            await sqs.DeleteMessageAsync(config["MailQueue"], message.ReceiptHandle, token);
        }
    }
}
