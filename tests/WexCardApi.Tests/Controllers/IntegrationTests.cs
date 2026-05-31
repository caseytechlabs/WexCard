using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;
using System.Net.Http.Json;
using WexCardApi.Data;
using WexCardApi.DTOs;
using WexCardApi.Services;
using Xunit;

namespace WexCardApi.Tests.Controllers;

/// <summary>
/// Custom factory that replaces the SQLite file database with an in-memory SQLite
/// connection (same provider — no EF Core dual-provider conflict) and swaps the
/// real Treasury API service for a mock.
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;
    public Mock<IExchangeRateService> ExchangeRateMock { get; } = new();

    public TestWebApplicationFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor != null) services.Remove(descriptor);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));

            var erDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IExchangeRateService));
            if (erDescriptor != null) services.Remove(erDescriptor);

            services.AddSingleton(ExchangeRateMock.Object);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _connection.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Integration tests that spin up the full ASP.NET Core pipeline with an in-memory SQLite
/// database. The Treasury API is mocked to keep tests fast and deterministic.
/// </summary>
public class CardsControllerIntegrationTests : IClassFixture<TestWebApplicationFactory>
{
    private readonly TestWebApplicationFactory _factory;

    public CardsControllerIntegrationTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.ExchangeRateMock.Reset();
    }

    private HttpClient CreateClient() => _factory.CreateClient();

    // ── POST /api/cards ────────────────────────────────────────────────────

    [Fact]
    public async Task PostCard_ValidRequest_Returns201WithId()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/cards", new { creditLimit = 500.00m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var card = await response.Content.ReadFromJsonAsync<CardResponse>();
        Assert.NotNull(card);
        Assert.NotEqual(Guid.Empty, card.Id);
        Assert.Equal(500.00m, card.CreditLimit);
    }

    [Fact]
    public async Task PostCard_ZeroLimit_Returns400()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/cards", new { creditLimit = 0m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostCard_NegativeLimit_Returns400()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/cards", new { creditLimit = -100m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ── GET /api/cards/{id} ────────────────────────────────────────────────

    [Fact]
    public async Task GetCard_ExistingId_Returns200()
    {
        var client = CreateClient();
        var createResp = await client.PostAsJsonAsync("/api/cards", new { creditLimit = 1000m });
        var created = await createResp.Content.ReadFromJsonAsync<CardResponse>();

        var getResp = await client.GetAsync($"/api/cards/{created!.Id}");

        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
        var card = await getResp.Content.ReadFromJsonAsync<CardResponse>();
        Assert.Equal(created.Id, card!.Id);
    }

    [Fact]
    public async Task GetCard_UnknownId_Returns404()
    {
        var client = CreateClient();
        var response = await client.GetAsync($"/api/cards/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ── GET /api/cards/{id}/balance ────────────────────────────────────────

    [Fact]
    public async Task GetBalance_NoTransactions_ReturnsFullCreditLimitConverted()
    {
        var client = CreateClient();
        var createResp = await client.PostAsJsonAsync("/api/cards", new { creditLimit = 1000m });
        var card = await createResp.Content.ReadFromJsonAsync<CardResponse>();

        _factory.ExchangeRateMock
            .Setup(x => x.GetLatestRateAsync("Australia-Dollar", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 1.5m, RateDate = DateTime.Today });

        var resp = await client.GetAsync($"/api/cards/{card!.Id}/balance?currency=Australia-Dollar");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var balance = await resp.Content.ReadFromJsonAsync<CardBalanceResponse>();
        Assert.NotNull(balance);
        Assert.Equal(1000m, balance.AvailableBalanceUsd);
        Assert.Equal(1500m, balance.AvailableBalanceConverted);
    }

    [Fact]
    public async Task GetBalance_MissingCurrencyParam_Returns400()
    {
        var client = CreateClient();
        var createResp = await client.PostAsJsonAsync("/api/cards", new { creditLimit = 500m });
        var card = await createResp.Content.ReadFromJsonAsync<CardResponse>();

        var resp = await client.GetAsync($"/api/cards/{card!.Id}/balance");
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}

public class TransactionsControllerIntegrationTests : IClassFixture<TestWebApplicationFactory>
{
    private readonly TestWebApplicationFactory _factory;

    public TransactionsControllerIntegrationTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.ExchangeRateMock.Reset();
    }

    private HttpClient CreateClient() => _factory.CreateClient();

    private async Task<CardResponse> CreateCardAsync(HttpClient client, decimal limit = 1000m)
    {
        var resp = await client.PostAsJsonAsync("/api/cards", new { creditLimit = limit });
        return (await resp.Content.ReadFromJsonAsync<CardResponse>())!;
    }

    // ── POST /api/cards/{id}/transactions ──────────────────────────────────

    [Fact]
    public async Task PostTransaction_ValidData_Returns201()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var payload = new
        {
            description = "Grocery store",
            transactionDate = "2024-03-01",
            amount = 78.45m
        };

        var resp = await client.PostAsJsonAsync($"/api/cards/{card.Id}/transactions", payload);

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var tx = await resp.Content.ReadFromJsonAsync<TransactionResponse>();
        Assert.NotNull(tx);
        Assert.NotEqual(Guid.Empty, tx.Id);
        Assert.Equal("Grocery store", tx.Description);
        Assert.Equal(78.45m, tx.Amount);
    }

    [Fact]
    public async Task PostTransaction_UnknownCard_Returns404()
    {
        var client = CreateClient();

        var payload = new
        {
            description = "Test",
            transactionDate = "2024-01-01",
            amount = 10m
        };

        var resp = await client.PostAsJsonAsync($"/api/cards/{Guid.NewGuid()}/transactions", payload);
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task PostTransaction_NegativeAmount_Returns400()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var payload = new
        {
            description = "Refund",
            transactionDate = "2024-01-01",
            amount = -10m
        };

        var resp = await client.PostAsJsonAsync($"/api/cards/{card.Id}/transactions", payload);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    // ── GET /api/cards/{cardId}/transactions/{txId} ────────────────────────

    [Fact]
    public async Task GetTransaction_WithConversion_ReturnsConvertedValues()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var txPayload = new
        {
            description = "Hotel",
            transactionDate = "2024-02-15",
            amount = 200m
        };
        var createResp = await client.PostAsJsonAsync($"/api/cards/{card.Id}/transactions", txPayload);
        var tx = await createResp.Content.ReadFromJsonAsync<TransactionResponse>();

        _factory.ExchangeRateMock
            .Setup(x => x.GetRateForDateAsync(
                "Euro Zone-Euro",
                new DateTime(2024, 2, 15),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExchangeRateResult { Rate = 0.92m, RateDate = new DateTime(2023, 12, 31) });

        var resp = await client.GetAsync(
            $"/api/cards/{card.Id}/transactions/{tx!.Id}?currency=Euro Zone-Euro");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var result = await resp.Content.ReadFromJsonAsync<TransactionWithConversionResponse>();
        Assert.NotNull(result);
        Assert.Equal(0.92m, result.ExchangeRate);
        Assert.Equal(184m, result.ConvertedAmount);
    }

    [Fact]
    public async Task GetTransaction_NoRateAvailable_Returns422()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var txPayload = new
        {
            description = "Test purchase",
            transactionDate = "2024-01-01",
            amount = 50m
        };
        var createResp = await client.PostAsJsonAsync($"/api/cards/{card.Id}/transactions", txPayload);
        var tx = await createResp.Content.ReadFromJsonAsync<TransactionResponse>();

        _factory.ExchangeRateMock
            .Setup(x => x.GetRateForDateAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExchangeRateResult?)null);

        var resp = await client.GetAsync(
            $"/api/cards/{card.Id}/transactions/{tx!.Id}?currency=Unknown-Currency");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Fact]
    public async Task GetTransaction_UnknownTransaction_Returns404()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var resp = await client.GetAsync(
            $"/api/cards/{card.Id}/transactions/{Guid.NewGuid()}?currency=Australia-Dollar");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task GetTransaction_MissingCurrencyParam_Returns400()
    {
        var client = CreateClient();
        var card = await CreateCardAsync(client);

        var txPayload = new
        {
            description = "Test",
            transactionDate = "2024-01-01",
            amount = 10m
        };
        var createResp = await client.PostAsJsonAsync($"/api/cards/{card.Id}/transactions", txPayload);
        var tx = await createResp.Content.ReadFromJsonAsync<TransactionResponse>();

        var resp = await client.GetAsync($"/api/cards/{card.Id}/transactions/{tx!.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
