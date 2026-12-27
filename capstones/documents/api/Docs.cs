using Microsoft.EntityFrameworkCore;

public class Document
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string Status { get; set; } = "waiting";
    public int Words { get; set; }
    public int Minutes { get; set; }
    public string[] TopWords { get; set; } = [];
    public string? Problem { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Key => $"uploads/{Id}.txt";
}

public class DocsDb(DbContextOptions<DocsDb> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
    protected override void OnModelCreating(ModelBuilder model) => model.Entity<Document>().Ignore(d => d.Key);
}
