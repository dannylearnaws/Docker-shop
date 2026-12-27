using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ShopDb>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Shop")));
builder.Services.AddStackExchangeRedisCache(options =>
    options.Configuration = builder.Configuration.GetConnectionString("Redis"));
builder.Services.AddHybridCache();
builder.Services.AddHealthChecks().AddDbContextCheck<ShopDb>();

var app = builder.Build();

if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ShopDb>().Database.MigrateAsync();
    return;
}

app.MapHealthChecks("/health");

app.MapGet("/api/products", async (ShopDb db, HybridCache cache, CancellationToken token) =>
    await cache.GetOrCreateAsync("products", async t =>
        await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync(t), cancellationToken: token));

app.MapPost("/api/products", async (Product product, ShopDb db, HybridCache cache) =>
{
    if (PriceRules.Check(product.Name, product.Price) is { } problem)
        return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);

    db.Products.Add(product);
    await db.SaveChangesAsync();
    await cache.RemoveAsync("products");
    return Results.Created($"/api/products/{product.Id}", product);
});

app.MapGet("/api/server", () => new { Name = Environment.MachineName });

app.Run();
