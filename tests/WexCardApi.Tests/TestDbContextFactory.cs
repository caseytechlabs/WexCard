using Microsoft.EntityFrameworkCore;
using WexCardApi.Data;
using WexCardApi.Models;

namespace WexCardApi.Tests;

/// <summary>
/// Provides a fresh in-memory <see cref="AppDbContext"/> for each test.
/// </summary>
public static class TestDbContextFactory
{
    public static AppDbContext Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // unique per test
            .Options;

        var ctx = new AppDbContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }
}

/// <summary>
/// Fluent builder for seeding test data.
/// </summary>
public class TestDataBuilder
{
    private readonly AppDbContext _db;

    public TestDataBuilder(AppDbContext db) => _db = db;

    public async Task<Card> SeedCardAsync(decimal creditLimit = 1000m)
    {
        var card = new Card { CreditLimit = creditLimit };
        _db.Cards.Add(card);
        await _db.SaveChangesAsync();
        return card;
    }

    public async Task<Transaction> SeedTransactionAsync(Guid cardId, decimal amount = 100m,
        string description = "Test purchase", DateTime? date = null)
    {
        var tx = new Transaction
        {
            CardId = cardId,
            Amount = amount,
            Description = description,
            TransactionDate = date ?? DateTime.UtcNow.Date
        };
        _db.Transactions.Add(tx);
        await _db.SaveChangesAsync();
        return tx;
    }
}
