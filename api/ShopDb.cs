using Microsoft.EntityFrameworkCore;

public class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
}

public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder model) =>
        model.Entity<Product>().HasData(
            new Product { Id = 1, Name = "Keyboard", Price = 45m },
            new Product { Id = 2, Name = "Mouse", Price = 20m },
            new Product { Id = 3, Name = "Monitor", Price = 230m });
}
