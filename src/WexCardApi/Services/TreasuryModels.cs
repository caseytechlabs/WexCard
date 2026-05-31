using System.Text.Json.Serialization;

namespace WexCardApi.Services;

public record TreasuryApiResponse
{
    [JsonPropertyName("data")]
    public List<TreasuryRateRecord> Data { get; init; } = new();
}

public record TreasuryRateRecord
{
    [JsonPropertyName("exchange_rate")]
    public string ExchangeRate { get; init; } = string.Empty;

    [JsonPropertyName("record_date")]
    public string RecordDate { get; init; } = string.Empty;
}

public record ExchangeRateResult
{
    public decimal Rate { get; init; }
    public DateTime RateDate { get; init; }
}
