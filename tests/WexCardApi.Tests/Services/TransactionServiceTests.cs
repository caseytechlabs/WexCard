using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WexCardApi.DTOs;
using WexCardApi.Services;
using Xunit;

namespace WexCardApi.Tests.Services;

public class TransactionServiceTests
{
    private readonly Mock<IExchangeRateService> _exchangeRateMock = new();

    private TransactionService CreateService(out TestDataBuilder builder)
    {
        var db = TestDbContextFactory.Create();
        builder = new TestDataBuilder(db);
        return new TransactionService(db, _exchangeRateMock.Object, NullLogger<TransactionService>.Instance);
    }

    // ── CreateTransaction ──────────────────────────────────────────────────

    [Fact]
    public async Task CreateTransaction_ForExistingCard_ReturnsTransaction()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var txDate = new DateTime(2024, 3, 15);

        var request = new CreateTransactionRequest
        {
            Description = "Coffee shop",
            Amount = 4.99m,
            TransactionDate = txDate
        };

        var result = await svc.CreateTransactionAsync(card.Id, request);

        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(card.Id, result.CardId);
        Assert.Equal("Coffee shop", result.Description);
        Assert.Equal(4.99m, result.Amount);
        Assert.Equal(txDate.Date, result.TransactionDate);
    }

    [Fact]
    public async Task CreateTransaction_ForUnknownCard_ReturnsNull()
    {
        var svc = CreateService(out _);

        var request = new CreateTransactionRequest
        {
            Description = "Test",
            Amount = 10m,
            TransactionDate = DateTime.Today
        };

        var result = await svc.CreateTransactionAsync(Guid.NewGuid(), request);

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateTransaction_AmountRoundedToTwoDecimalPlaces()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();

        var request = new CreateTransactionRequest
        {
            Description = "Precise amount",
            Amount = 9.999m,
            TransactionDate = DateTime.Today
        };

        var result = await svc.CreateTransactionAsync(card.Id, request);

        Assert.NotNull(result);
        Assert.Equal(10.00m, result.Amount);
    }

    // ── GetTransactionWithConversion ───────────────────────────────────────

    [Fact]
    public async Task GetTransaction_UnknownId_ReturnsNull()
    {
        var svc = CreateService(out _);

        var result = await svc.GetTransactionWithConversionAsync(Guid.NewGuid(), Guid.NewGuid(), "Australia-Dollar");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTransaction_WrongCardId_ReturnsNull()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var tx = await builder.SeedTransactionAsync(card.Id, 50m);

        var result = await svc.GetTransactionWithConversionAsync(Guid.NewGuid(), tx.Id, "Australia-Dollar");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTransaction_WithValidRate_ReturnsConvertedAmount()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var txDate = new DateTime(2024, 1, 10);
        var tx = await builder.SeedTransactionAsync(card.Id, 100m, "Dinner", txDate);

        _exchangeRateMock
            .Setup(x => x.GetRateForDateAsync("Australia-Dollar", txDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 1.53m, RateDate = new DateTime(2023, 12, 31) });

        var result = await svc.GetTransactionWithConversionAsync(card.Id, tx.Id, "Australia-Dollar");

        Assert.NotNull(result);
        Assert.Equal(tx.Id, result.Id);
        Assert.Equal(100m, result.OriginalAmountUsd);
        Assert.Equal(1.53m, result.ExchangeRate);
        Assert.Equal(153m, result.ConvertedAmount);
    }

    [Fact]
    public async Task GetTransaction_NoRateAvailable_ThrowsCurrencyConversionException()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var txDate = new DateTime(2020, 1, 1);
        var tx = await builder.SeedTransactionAsync(card.Id, 50m, "Old purchase", txDate);

        _exchangeRateMock
            .Setup(x => x.GetRateForDateAsync("Euro Zone-Euro", txDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExchangeRateResult?)null);

        await Assert.ThrowsAsync<CurrencyConversionException>(
            () => svc.GetTransactionWithConversionAsync(card.Id, tx.Id, "Euro Zone-Euro"));
    }

    [Fact]
    public async Task GetTransaction_UsdCurrency_ReturnsRateOfOneWithoutApiCall()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var tx = await builder.SeedTransactionAsync(card.Id, 75.50m, "Gas station");

        var result = await svc.GetTransactionWithConversionAsync(card.Id, tx.Id, "United States-Dollar");

        Assert.NotNull(result);
        Assert.Equal(1m, result.ExchangeRate);
        Assert.Equal(75.50m, result.ConvertedAmount);

        _exchangeRateMock.Verify(
            x => x.GetRateForDateAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetTransaction_ConvertedAmountRoundedToTwoDecimalPlaces()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var txDate = new DateTime(2024, 6, 1);
        var tx = await builder.SeedTransactionAsync(card.Id, 10m, "Books", txDate);

        _exchangeRateMock
            .Setup(x => x.GetRateForDateAsync("Canada-Dollar", txDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 1.3567m, RateDate = txDate });

        var result = await svc.GetTransactionWithConversionAsync(card.Id, tx.Id, "Canada-Dollar");

        Assert.NotNull(result);
        Assert.Equal(13.57m, result.ConvertedAmount); // 10 * 1.3567 = 13.567 → rounds up
    }

    [Fact]
    public async Task GetTransaction_IncludesCorrectFields()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync();
        var txDate = new DateTime(2024, 5, 20);
        var tx = await builder.SeedTransactionAsync(card.Id, 200m, "Hotel stay", txDate);

        _exchangeRateMock
            .Setup(x => x.GetRateForDateAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 0.92m, RateDate = new DateTime(2024, 3, 31) });

        var result = await svc.GetTransactionWithConversionAsync(card.Id, tx.Id, "Euro Zone-Euro");

        Assert.NotNull(result);
        Assert.Equal(tx.Id, result.Id);
        Assert.Equal("Hotel stay", result.Description);
        Assert.Equal(txDate, result.TransactionDate);
        Assert.Equal(200m, result.OriginalAmountUsd);
        Assert.Equal("Euro Zone-Euro", result.TargetCurrency);
        Assert.Equal(0.92m, result.ExchangeRate);
        Assert.Equal(184m, result.ConvertedAmount);
    }
}
