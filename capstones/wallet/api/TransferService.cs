using System.Text.Json;
using Microsoft.EntityFrameworkCore;

public record MoneySent(Guid TransferId, string From, string To, decimal Amount);
public enum Outcome { Done, AlreadyDone, NotFound, NotEnough }

public class TransferService(WalletDb db)
{
    public async Task<Outcome> SendAsync(Guid key, int fromId, int toId, decimal amount, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);

        // Lock both accounts, always the lower id first, so two transfers can never block each other.
        var accounts = await db.Accounts
            .FromSql($"""SELECT * FROM "Accounts" WHERE "Id" IN ({fromId}, {toId}) ORDER BY "Id" FOR UPDATE""")
            .ToListAsync(token);
        if (await db.Transfers.AnyAsync(t => t.Id == key, token)) return Outcome.AlreadyDone;

        var from = accounts.Find(a => a.Id == fromId);
        var to = accounts.Find(a => a.Id == toId);
        if (from is null || to is null || fromId == toId) return Outcome.NotFound;

        try { from.Apply(-amount); }
        catch (NotEnoughMoneyException) { return Outcome.NotEnough; }
        to.Apply(amount);

        db.Transfers.Add(new Transfer { Id = key, FromId = fromId, ToId = toId, Amount = amount });
        db.Entries.AddRange(
            new Entry { TransferId = key, AccountId = fromId, Amount = -amount, Text = $"To {to.Owner}" },
            new Entry { TransferId = key, AccountId = toId, Amount = amount, Text = $"From {from.Owner}" });
        db.Outbox.Add(new OutboxEvent
        {
            Type = "MoneySent",
            Body = JsonSerializer.Serialize(new MoneySent(key, from.Owner, to.Owner, amount))
        });

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Outcome.Done;
    }
}
