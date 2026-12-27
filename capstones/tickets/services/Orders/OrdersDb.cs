using Microsoft.EntityFrameworkCore;

public class Order
{
    public Guid Id { get; init; }
    public required string Customer { get; init; }
    public DateTime SoldAt { get; init; }
    public bool Mailed { get; set; }
}

public class OrdersDb(DbContextOptions<OrdersDb> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    protected override void OnModelCreating(ModelBuilder model) => model.Entity<Order>().HasIndex(o => o.Customer).IsUnique();
}
