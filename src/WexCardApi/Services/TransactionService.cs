using Microsoft.EntityFrameworkCore;
using WexCardApi.Data;
using WexCardApi.DTOs;
using WexCardApi.Models;

namespace WexCardApi.Services;

public interface ITransactionService
{
    Task<TransactionResponse?> CreateTransactionAsync(Guid cardId, CreateTransactionRequest request, CancellationToken ct = default);
    Task<TransactionWithConversionResponse?> GetTransactionWithConversionAsync(Guid cardId, Guid transactionId, string currency, CancellationToken ct = default);
}

public class TransactionService : ITransactionService
{
    private readonly AppDbContext _db;
    private readonly IExchangeRateService _exchangeRateService;
    private readonly ILogger<TransactionService> _logger;

    public TransactionService(AppDbContext db, IExchangeRateService exchangeRateService, ILogger<TransactionService> logger)
    {
        _db = db;
        _exchangeRateService = exchangeRateService;
        _logger = logger;
    }

    public async Task<TransactionResponse?> CreateTransactionAsync(Guid cardId, CreateTransactionRequest request, CancellationToken ct = default)
    {
        var cardExists = await _db.Cards.AnyAsync(c => c.Id == cardId, ct);
        if (!cardExists)
            return null;

        var transaction = new Transaction
        {
            CardId = cardId,
            Description = request.Description,
            TransactionDate = request.TransactionDate.Date, // normalise to date-only
            Amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero)
        };

        _db.Transactions.Add(transaction);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Stored transaction {TxId} for card {CardId}", transaction.Id, cardId);

        return MapToResponse(transaction);
    }

    public async Task<TransactionWithConversionResponse?> GetTransactionWithConversionAsync(
        Guid cardId, Guid transactionId, string currency, CancellationToken ct = default)
    {
        var transaction = await _db.Transactions
            .FirstOrDefaultAsync(t => t.Id == transactionId && t.CardId == cardId, ct);
        if (transaction is null)
            return null;

        // USD-to-USD passthrough
        if (string.Equals(currency, "United States-Dollar", StringComparison.OrdinalIgnoreCase))
        {
            return new TransactionWithConversionResponse
            {
                Id = transaction.Id,
                Description = transaction.Description,
                TransactionDate = transaction.TransactionDate,
                OriginalAmountUsd = transaction.Amount,
                TargetCurrency = currency,
                ExchangeRate = 1m,
                ExchangeRateDate = transaction.TransactionDate,
                ConvertedAmount = transaction.Amount
            };
        }

        var rateResult = await _exchangeRateService.GetRateForDateAsync(currency, transaction.TransactionDate, ct);

        if (rateResult is null)
            throw new CurrencyConversionException(
                $"Transaction cannot be converted to '{currency}': no exchange rate available within 6 months " +
                $"on or before {transaction.TransactionDate:yyyy-MM-dd}.");

        var converted = Math.Round(transaction.Amount * rateResult.Rate, 2, MidpointRounding.AwayFromZero);

        return new TransactionWithConversionResponse
        {
            Id = transaction.Id,
            Description = transaction.Description,
            TransactionDate = transaction.TransactionDate,
            OriginalAmountUsd = transaction.Amount,
            TargetCurrency = currency,
            ExchangeRate = rateResult.Rate,
            ExchangeRateDate = rateResult.RateDate,
            ConvertedAmount = converted
        };
    }

    private static TransactionResponse MapToResponse(Transaction t) => new()
    {
        Id = t.Id,
        CardId = t.CardId,
        Description = t.Description,
        TransactionDate = t.TransactionDate,
        Amount = t.Amount,
        CreatedAt = t.CreatedAt
    };
}
