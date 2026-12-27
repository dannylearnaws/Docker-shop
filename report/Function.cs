using System.Net.Http.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.Serialization.SystemTextJson;

[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace Report;

public record Product(int Id, string Name, decimal Price);
public record Summary(int Products, decimal Cheapest, decimal MostExpensive);

public class Function
{
    // Made once, and used again as long as this copy of the function is warm.
    private static readonly HttpClient Http = new();

    public async Task<Summary> HandleAsync(ILambdaContext context)
    {
        var shop = Environment.GetEnvironmentVariable("SHOP");
        var products = await Http.GetFromJsonAsync<Product[]>($"{shop}/api/products") ?? [];

        var summary = new Summary(products.Length, products.Min(p => p.Price), products.Max(p => p.Price));
        context.Logger.LogInformation($"Good morning! {summary}");
        return summary;
    }
}
