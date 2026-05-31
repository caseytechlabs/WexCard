using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WexCardApi.DTOs;
using WexCardApi.Services;
using Xunit;

namespace WexCardApi.Tests.Services;

public class CardServiceTests
{
    private readonly Mock<IExchangeRateService> _exchangeRateMock = new();

    private CardService CreateService(out TestDataBuilder builder)
    {
        var db = TestDbContextFactory.Create();
        builder = new TestDataBuilder(db);
        return new CardService(db, _exchangeRateMock.Object, NullLogger<CardService>.Instance);
    }

    // ── CreateCard ─────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateCard_WithValidLimit_ReturnsCardWithNewId()
    {
        var svc = CreateService(out _);
        var request = new CreateCardRequest { CreditLimit = 500m };

        var result = await svc.CreateCardAsync(request);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(500m, result.CreditLimit);
    }

    [Fact]
    public async Task CreateCard_AssignsUniqueIdPerCard()
    {
        var svc = CreateService(out _);
        var r1 = await svc.CreateCardAsync(new CreateCardRequest { CreditLimit = 100m });
        var r2 = await svc.CreateCardAsync(new CreateCardRequest { CreditLimit = 200m });

        Assert.NotEqual(r1.Id, r2.Id);
    }

    // ── GetCard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetCard_ExistingId_ReturnsCard()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync(750m);

        var result = await svc.GetCardAsync(card.Id);

        Assert.NotNull(result);
        Assert.Equal(card.Id, result.Id);
        Assert.Equal(750m, result.CreditLimit);
    }

    [Fact]
    public async Task GetCard_UnknownId_ReturnsNull()
    {
        var svc = CreateService(out _);

        var result = await svc.GetCardAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    // ── GetBalance ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalance_UnknownCard_ReturnsNull()
    {
        var svc = CreateService(out _);

        var result = await svc.GetBalanceAsync(Guid.NewGuid(), "Australia-Dollar");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetBalance_NoTransactions_BalanceEqualsCreditLimit()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync(1000m);

        _exchangeRateMock
            .Setup(x => x.GetLatestRateAsync("Australia-Dollar", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 1.5m, RateDate = DateTime.Today });

        var result = await svc.GetBalanceAsync(card.Id, "Australia-Dollar");

        Assert.NotNull(result);
        Assert.Equal(1000m, result.AvailableBalanceUsd);
        Assert.Equal(1500m, result.AvailableBalanceConverted);
        Assert.Equal(1.5m, result.ExchangeRate);
    }

    [Fact]
    public async Task GetBalance_WithTransactions_DeductsTransactionsFromLimit()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync(1000m);
        await builder.SeedTransactionAsync(card.Id, 200m);
        await builder.SeedTransactionAsync(card.Id, 150m);

        _exchangeRateMock
            .Setup(x => x.GetLatestRateAsync("Japan-Yen", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 150m, RateDate = DateTime.Today });

        var result = await svc.GetBalanceAsync(card.Id, "Japan-Yen");

        Assert.NotNull(result);
        Assert.Equal(650m, result.AvailableBalanceUsd);          // 1000 - 350
        Assert.Equal(97500m, result.AvailableBalanceConverted);  // 650 * 150
    }

    [Fact]
    public async Task GetBalance_UsdCurrency_ReturnsRateOfOneWithoutApiCall()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync(500m);
        await builder.SeedTransactionAsync(card.Id, 100m);

        var result = await svc.GetBalanceAsync(card.Id, "United States-Dollar");

        Assert.NotNull(result);
        Assert.Equal(1m, result.ExchangeRate);
        Assert.Equal(400m, result.AvailableBalanceConverted);

        _exchangeRateMock.Verify(
            x => x.GetLatestRateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetBalance_RateUnavailable_ThrowsCurrencyConversionException()
    {
        var svc = CreateService(out var builder);
        var card = await builder.SeedCardAsync(1000m);

        _exchangeRateMock
            .Setup(x => x.GetLatestRateAsync("Unknown-Currency", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExchangeRateResult?)null);

        await Assert.ThrowsAsync<CurrencyConversionException>(
            () => svc.GetBalanceAsync(card.Id, "Unknown-Currency"));
    }
}
