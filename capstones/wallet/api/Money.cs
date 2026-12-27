using Microsoft.EntityFrameworkCore;

public class Account
{
    public int Id { get; set; }
    public required string Owner { get; set; }
    public decimal Balance { get; private set; }

    public void Apply(decimal amount)
    {
        if (Balance + amount < 0) throw new NotEnoughMoneyException();
        Balance += amount;
    }
}

public class NotEnoughMoneyException() : Exception("There isn't enough money in this account.");

// One line in the ledger. Lines are only added, never changed and never deleted.
public class Entry
{
    public long Id { get; init; }
    public Guid TransferId { get; init; }
    public int AccountId { get; init; }
    public decimal Amount { get; init; }
    public required string Text { get; init; }
    public DateTime At { get; init; } = DateTime.UtcNow;
}

public class Transfer
{
    public Guid Id { get; init; }
    public int FromId { get; init; }
    public int ToId { get; init; }
    public decimal Amount { get; init; }
}

public class OutboxEvent
{
    public long Id { get; init; }
    public required string Type { get; init; }
    public required string Body { get; init; }
    public DateTime? SentAt { get; set; }
}

public class WalletDb(DbContextOptions<WalletDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Entry> Entries => Set<Entry>();
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<OutboxEvent> Outbox => Set<OutboxEvent>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>().Property(a => a.Balance).HasPrecision(18, 2);
        model.Entity<Account>().ToTable(t => t.HasCheckConstraint("balance_not_negative", "\"Balance\" >= 0"));
        model.Entity<Entry>().Property(e => e.Amount).HasPrecision(18, 2);
        model.Entity<Entry>().HasIndex(e => new { e.AccountId, e.Id });
        model.Entity<Transfer>().Property(t => t.Amount).HasPrecision(18, 2);
        model.Entity<Account>().HasData(
            new { Id = 1, Owner = "Maya", Balance = 100m }, new { Id = 2, Owner = "Leo", Balance = 20m });
        model.Entity<Entry>().HasData(
            new { Id = 1L, TransferId = Guid.Empty, AccountId = 1, Amount = 100m, Text = "Welcome gift", At = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new { Id = 2L, TransferId = Guid.Empty, AccountId = 2, Amount = 20m, Text = "Welcome gift", At = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
    }
}
