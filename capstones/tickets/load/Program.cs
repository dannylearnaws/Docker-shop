using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;

int people = args.Length > 0 ? int.Parse(args[0]) : 5000;
var address = args.Length > 1 ? args[1] : "http://localhost:8080";
using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 200 })
    { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(60) };
var results = new ConcurrentDictionary<int, int>();
var times = new ConcurrentBag<double>();
var watch = Stopwatch.StartNew();

await Parallel.ForEachAsync(Enumerable.Range(1, people), new ParallelOptions { MaxDegreeOfParallelism = 200 }, async (i, token) =>
{
    var start = Stopwatch.GetTimestamp();
    using var response = await http.PostAsJsonAsync("/api/sales", new { Customer = $"Fan {i}" }, token);
    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    results.AddOrUpdate((int)response.StatusCode, 1, (_, n) => n + 1);
});

var sorted = times.Order().ToArray();
Console.WriteLine($"{people} people in {watch.Elapsed.TotalSeconds:F1} s");
foreach (var (status, count) in results.OrderBy(r => r.Key))
    Console.WriteLine($"  {status} {(status switch { 202 => "got a ticket", 410 => "sold out", 409 => "had one", _ => "problem" })}: {count}");
Console.WriteLine($"  95 of 100 people waited less than {sorted[(int)(sorted.Length * 0.95)]:F0} ms");
