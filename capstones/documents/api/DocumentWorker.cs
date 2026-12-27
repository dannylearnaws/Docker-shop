using System.Text.Json;
using Amazon.S3;
using Amazon.SQS;
using Amazon.SQS.Model;

public record DocumentUploaded(Guid Id);

public class DocumentWorker(
    IServiceScopeFactory scopes, IAmazonSQS sqs, IAmazonS3 s3,
    IConfiguration config, ILogger<DocumentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try { await ReadAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("The queue is not answering: {Reason}", e.Message);
                await Task.Delay(5000, stopping);
            }
        }
    }

    private async Task ReadAsync(CancellationToken token)
    {
        var response = await sqs.ReceiveMessageAsync(
            new ReceiveMessageRequest(config["Queue"]) { WaitTimeSeconds = 20 }, token);

        foreach (var message in response.Messages ?? [])
        {
            try
            {
                await HandleAsync(JsonSerializer.Deserialize<DocumentUploaded>(message.Body)!.Id, token);
                await sqs.DeleteMessageAsync(config["Queue"], message.ReceiptHandle, token);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Document failed, SQS will try again");
            }
        }
    }

    private async Task HandleAsync(Guid id, CancellationToken token)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DocsDb>();
        var document = await db.Documents.FindAsync([id], token);
        if (document is null || document.Status is "done" or "refused") return;

        document.Status = "reading";
        await db.SaveChangesAsync(token);
        await Task.Delay(2500, token);

        using var file = await s3.GetObjectAsync(config["Bucket"], document.Key, token);
        using var reader = new StreamReader(file.ResponseStream);
        try
        {
            var report = TextReport.Create(await reader.ReadToEndAsync(token));
            (document.Words, document.Minutes, document.TopWords) = (report.Words, report.Minutes, report.TopWords);
            document.Status = "done";
        }
        catch (InvalidDataException e)
        {
            document.Status = "refused";
            document.Problem = e.Message;
        }
        await db.SaveChangesAsync(token);
        logger.LogInformation("{Name} is {Status}", document.Name, document.Status);
    }
}
