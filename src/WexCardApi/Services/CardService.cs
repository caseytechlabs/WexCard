using Microsoft.EntityFrameworkCore;
using WexCardApi.Data;
using WexCardApi.DTOs;
using WexCardApi.Models;

namespace WexCardApi.Services;

public interface ICardService
{
    Task<CardResponse> CreateCardAsync(CreateCardRequest request, CancellationToken ct = default);
    Task<CardResponse?> GetCardAsync(Guid cardId, CancellationToken ct = default);
    Task<CardBalanceResponse?> GetBalanceAsync(Guid cardId, string currency, CancellationToken ct = default);
}

public class CardService : ICardService
{
    private readonly AppDbContext _db;
    private readonly IExchangeRateService _exchangeRateService;
    private readonly ILogger<CardService> _logger;

    public CardService(AppDbContext db, IExchangeRateService exchangeRateService, ILogger<CardService> logger)
    {
        _db = db;
        _exchangeRateService = exchangeRateService;
        _logger = logger;
    }

    public async Task<CardResponse> CreateCardAsync(CreateCardRequest request, CancellationToken ct = default)
    {
        var card = new Card
        {
            CreditLimit = request.CreditLimit
        };

        _db.Cards.Add(card);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created card {CardId} with limit {Limit}", card.Id, card.CreditLimit);

        return MapToResponse(card);
    }

    public async Task<CardResponse?> GetCardAsync(Guid cardId, CancellationToken ct = default)
    {
        var card = await _db.Cards.FindAsync(new object[] { cardId }, ct);
        return card is null ? null : MapToResponse(card);
    }

    public async Task<CardBalanceResponse?> GetBalanceAsync(Guid cardId, string currency, CancellationToken ct = default)
    {
        var card = await _db.Cards
            .Include(c => c.Transactions)
            .FirstOrDefaultAsync(c => c.Id == cardId, ct);

        if (card is null)
            return null;

        var totalSpend = card.Transactions.Sum(t => t.Amount);
        var availableUsd = card.CreditLimit - totalSpend;

        // USD is base; if requesting USD, no conversion needed
        if (string.Equals(currency, "United States-Dollar", StringComparison.OrdinalIgnoreCase))
        {
            return new CardBalanceResponse
            {
                CardId = card.Id,
                AvailableBalanceUsd = availableUsd,
                TargetCurrency = currency,
                ExchangeRate = 1m,
                ExchangeRateDate = DateTime.UtcNow.Date,
                AvailableBalanceConverted = availableUsd
            };
        }

        var rateResult = await _exchangeRateService.GetLatestRateAsync(currency, ct);
        if (rateResult is null)
            throw new CurrencyConversionException($"No exchange rate available for currency '{currency}'.");

        var converted = Math.Round(availableUsd * rateResult.Rate, 2, MidpointRounding.AwayFromZero);

        return new CardBalanceResponse
        {
            CardId = card.Id,
            AvailableBalanceUsd = availableUsd,
            TargetCurrency = currency,
            ExchangeRate = rateResult.Rate,
            ExchangeRateDate = rateResult.RateDate,
            AvailableBalanceConverted = converted
        };
    }

    private static CardResponse MapToResponse(Card card) => new()
    {
        Id = card.Id,
        CreditLimit = card.CreditLimit,
        CreatedAt = card.CreatedAt
    };
}
