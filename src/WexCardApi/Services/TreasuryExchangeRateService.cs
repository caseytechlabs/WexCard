using System.Globalization;
using System.Text.Json;

namespace WexCardApi.Services;

public interface IExchangeRateService
{
    Task<ExchangeRateResult?> GetRateForDateAsync(string currency, DateTime onOrBefore, CancellationToken ct = default);
    Task<ExchangeRateResult?> GetLatestRateAsync(string currency, CancellationToken ct = default);
}

public class TreasuryExchangeRateService : IExchangeRateService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<TreasuryExchangeRateService> _logger;

    private const string ApiBase =
        "https://api.fiscaldata.treasury.gov/services/api/fiscal_service/v1/accounting/od/rates_of_exchange";

    public TreasuryExchangeRateService(HttpClient httpClient, ILogger<TreasuryExchangeRateService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ExchangeRateResult?> GetRateForDateAsync(string currency, DateTime onOrBefore, CancellationToken ct = default)
    {
        var sixMonthsBack = onOrBefore.Date.AddMonths(-6);
        var url = $"{ApiBase}?fields=country_currency_desc,exchange_rate,record_date" +
                  $"&filter=country_currency_desc:eq:{Uri.EscapeDataString(currency.Trim())}" +
                  $",record_date:lte:{onOrBefore:yyyy-MM-dd}" +
                  $",record_date:gte:{sixMonthsBack:yyyy-MM-dd}" +
                  $"&sort=-record_date&page[size]=1";

        return await FetchRateAsync(url, ct);
    }

    public async Task<ExchangeRateResult?> GetLatestRateAsync(string currency, CancellationToken ct = default)
    {
        var url = $"{ApiBase}?fields=country_currency_desc,exchange_rate,record_date" +
                  $"&filter=country_currency_desc:eq:{Uri.EscapeDataString(currency.Trim())}" +
                  $"&sort=-record_date&page[size]=1";

        return await FetchRateAsync(url, ct);
    }

    private async Task<ExchangeRateResult?> FetchRateAsync(string url, CancellationToken ct)
    {
        _logger.LogDebug("Calling Treasury API: {Url}", url);

        using var response = await _httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var result = await JsonSerializer.DeserializeAsync<TreasuryApiResponse>(stream, cancellationToken: ct);

        var record = result?.Data?.FirstOrDefault();
        if (record is null) return null;

        if (!decimal.TryParse(record.ExchangeRate, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate))
            return null;

        if (!DateTime.TryParse(record.RecordDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var rateDate))
            return null;

        return new ExchangeRateResult { Rate = rate, RateDate = rateDate.Date };
    }
}
