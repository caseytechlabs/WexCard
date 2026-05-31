using System.Net;
using System.Text.Json;
using WexCardApi.DTOs;
using WexCardApi.Services;

namespace WexCardApi.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (CurrencyConversionException ex)
        {
            _logger.LogWarning(ex, "Currency conversion error");
            await WriteErrorAsync(context, HttpStatusCode.UnprocessableEntity, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Error calling external Treasury API");
            await WriteErrorAsync(context, HttpStatusCode.BadGateway,
                "Unable to reach the Treasury exchange rate service. Please try again later.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await WriteErrorAsync(context, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        }
    }

    private static Task WriteErrorAsync(HttpContext context, HttpStatusCode status, string message)
    {
        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/json";

        var body = JsonSerializer.Serialize(new ErrorResponse { Error = message });
        return context.Response.WriteAsync(body);
    }
}
