using System.Text.Json;
using Amazon.EventBridge;
using Amazon.EventBridge.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using Microsoft.EntityFrameworkCore;

public class OutboxWorker(IServiceScopeFactory scopes, IAmazonEventBridge bus, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stopping))
        {
            try { while (await SendOneAsync(stopping)) { } }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("EventBridge is not answering, the event stays in the outbox: {Reason}", e.Message);
            }
        }
    }

    private async Task<bool> SendOneAsync(CancellationToken token)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WalletDb>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var next = await db.Outbox.FromSql($"""
            SELECT * FROM "Outbox" WHERE "SentAt" IS NULL ORDER BY "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(token);
        if (next is null) return false;

        var response = await bus.PutEventsAsync(new PutEventsRequest
        {
            Entries = [new PutEventsRequestEntry { Source = "wallet", DetailType = next.Type, Detail = next.Body, EventBusName = "default" }]
        }, token);
        if (response.FailedEntryCount > 0) throw new InvalidOperationException(response.Entries[0].ErrorMessage);

        next.SentAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}

// EventBridge sends only transfers of 50 or more to this queue. The rule lives in AWS, not in our code.
public class BigTransferAlarm(IAmazonSQS sqs, IConfiguration config, ILogger<BigTransferAlarm> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try { await ReadAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("The alarm queue is not answering: {Reason}", e.Message);
                await Task.Delay(5000, stopping);
            }
        }
    }

    private async Task ReadAsync(CancellationToken token)
    {
        var response = await sqs.ReceiveMessageAsync(new ReceiveMessageRequest(config["AlarmQueue"]) { WaitTimeSeconds = 20 }, token);
        foreach (var message in response.Messages ?? [])
        {
            var sent = JsonDocument.Parse(message.Body).RootElement.GetProperty("detail").Deserialize<MoneySent>()!;
            logger.LogWarning("Big transfer: {From} sent {Amount} to {To}", sent.From, sent.Amount, sent.To);
            await sqs.DeleteMessageAsync(config["AlarmQueue"], message.ReceiptHandle, token);
        }
    }
}
