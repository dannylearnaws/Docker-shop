using System.Text.Json;
using Amazon.SQS;
using Amazon.SQS.Model;
using Microsoft.EntityFrameworkCore;

public record Reminder(Guid AppointmentId, string Patient, string Doctor, DateTime Start);

// Every minute: find visits in the next 24 hours, and put one reminder for each in the queue.
public class ReminderFinder(IServiceScopeFactory scopes, IAmazonSQS sqs, IConfiguration config,
    ILogger<ReminderFinder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("ReminderSeconds", 60)));
        do
        {
            try { await FindAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("Reminders have to wait: {Reason}", e.Message);
            }
        } while (await timer.WaitForNextTickAsync(stopping));
    }

    private async Task FindAsync(CancellationToken token)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicDb>();
        var now = DateTime.UtcNow;
        var due = await db.Appointments.Include(a => a.Doctor)
            .Where(a => !a.ReminderSent && a.Start > now && a.Start < now.AddDays(1)).Take(100).ToListAsync(token);

        foreach (var visit in due)
        {
            var reminder = new Reminder(visit.Id, visit.Patient, visit.Doctor!.Name, visit.Start);
            await sqs.SendMessageAsync(config["Queue"], JsonSerializer.Serialize(reminder), token);
            visit.ReminderSent = true;
            await db.SaveChangesAsync(token);
        }
    }
}

public class ReminderSender(IAmazonSQS sqs, IConfiguration config, ILogger<ReminderSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try { await SendAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("The queue is not answering: {Reason}", e.Message);
                await Task.Delay(5000, stopping);
            }
        }
    }

    private async Task SendAsync(CancellationToken token)
    {
        var response = await sqs.ReceiveMessageAsync(
            new ReceiveMessageRequest(config["Queue"]) { WaitTimeSeconds = 20 }, token);
        foreach (var message in response.Messages ?? [])
        {
            var r = JsonSerializer.Deserialize<Reminder>(message.Body)!;
            logger.LogInformation("Reminder to {Patient}: {Doctor} at {Start:HH:mm}", r.Patient, r.Doctor, r.Start);
            await sqs.DeleteMessageAsync(config["Queue"], message.ReceiptHandle, token);
        }
    }
}
