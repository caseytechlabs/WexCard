using System.ComponentModel.DataAnnotations;

namespace WexCardApi.DTOs;

// ── Card DTOs ──────────────────────────────────────────────────────────────

public record CreateCardRequest
{
    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Credit limit must be greater than zero.")]
    public decimal CreditLimit { get; init; }
}

public record CardResponse
{
    public Guid Id { get; init; }
    public decimal CreditLimit { get; init; }
    public DateTime CreatedAt { get; init; }
}

// ── Transaction DTOs ───────────────────────────────────────────────────────

public record CreateTransactionRequest
{
    [Required]
    [MaxLength(500)]
    public string Description { get; init; } = string.Empty;

    [Required]
    public DateTime TransactionDate { get; init; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; init; }
}

public record TransactionResponse
{
    public Guid Id { get; init; }
    public Guid CardId { get; init; }
    public string Description { get; init; } = string.Empty;
    public DateTime TransactionDate { get; init; }
    public decimal Amount { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record TransactionWithConversionResponse
{
    public Guid Id { get; init; }
    public string Description { get; init; } = string.Empty;
    public DateTime TransactionDate { get; init; }
    public decimal OriginalAmountUsd { get; init; }
    public string TargetCurrency { get; init; } = string.Empty;
    public decimal ExchangeRate { get; init; }
    public DateTime ExchangeRateDate { get; init; }
    public decimal ConvertedAmount { get; init; }
}

// ── Balance DTOs ───────────────────────────────────────────────────────────

public record CardBalanceResponse
{
    public Guid CardId { get; init; }
    public decimal AvailableBalanceUsd { get; init; }
    public string TargetCurrency { get; init; } = string.Empty;
    public decimal ExchangeRate { get; init; }
    public DateTime ExchangeRateDate { get; init; }
    public decimal AvailableBalanceConverted { get; init; }
}

// ── Error DTOs ─────────────────────────────────────────────────────────────

public record ErrorResponse
{
    public string Error { get; init; } = string.Empty;
}
