using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<DocsDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Docs")));
builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAWSService<IAmazonS3>();
builder.Services.AddAWSService<IAmazonSQS>();
builder.Services.AddAWSService<IAmazonSimpleNotificationService>();
builder.Services.AddHostedService<DocumentWorker>();
builder.Services.AddHealthChecks();

var app = builder.Build();
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DocsDb>().Database.MigrateAsync();
    return;
}

app.MapHealthChecks("/health");
var api = app.MapGroup("/api/documents");

api.MapGet("/", (DocsDb db) =>
    db.Documents.AsNoTracking().OrderByDescending(d => d.CreatedAt).Take(20).ToListAsync());

// Step 1: the browser asks for permission, and gets an address that works for five minutes.
api.MapPost("/", async (NewDocument input, DocsDb db, IAmazonS3 s3, IConfiguration config) =>
{
    if (!input.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || input.Size is < 0 or > 1_000_000)
        return Results.Problem("Only .txt files up to 1 MB, please.", statusCode: 400);

    var document = new Document { Name = Path.GetFileName(input.Name) };
    db.Documents.Add(document);
    await db.SaveChangesAsync();

    var url = await s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
    {
        BucketName = config["Bucket"],
        Key = document.Key,
        Verb = HttpVerb.PUT,
        ContentType = "text/plain",
        Expires = DateTime.UtcNow.AddMinutes(5),
        Protocol = config["AWS:ServiceURL"] is null ? Protocol.HTTPS : Protocol.HTTP
    });
    return Results.Ok(new { document.Id, UploadUrl = url.Replace("http://aws:", "http://localhost:") });
});

// Step 2: the browser says that the upload is finished. We tell everybody who is interested.
api.MapPost("/{id:guid}/uploaded", async (Guid id, DocsDb db, IAmazonSimpleNotificationService sns, IConfiguration config) =>
{
    if (!await db.Documents.AnyAsync(d => d.Id == id)) return Results.NotFound();
    await sns.PublishAsync(config["Topic"], JsonSerializer.Serialize(new DocumentUploaded(id)));
    return Results.Accepted();
});

app.Run();

public record NewDocument(string Name, long Size);
