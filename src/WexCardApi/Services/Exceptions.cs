namespace WexCardApi.Services;

/// <summary>
/// Thrown when a currency conversion cannot be performed due to missing rate data.
/// </summary>
public class CurrencyConversionException : Exception
{
    public CurrencyConversionException(string message) : base(message) { }
}
