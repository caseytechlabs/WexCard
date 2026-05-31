using Microsoft.AspNetCore.Mvc;
using WexCardApi.DTOs;
using WexCardApi.Services;

namespace WexCardApi.Controllers;

[ApiController]
[Route("api/cards/{cardId:guid}/transactions")]
[Produces("application/json")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactionService;

    public TransactionsController(ITransactionService transactionService) => _transactionService = transactionService;

    [HttpPost]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateTransaction(Guid cardId, [FromBody] CreateTransactionRequest request, CancellationToken ct)
    {
        var transaction = await _transactionService.CreateTransactionAsync(cardId, request, ct);
        if (transaction is null)
            return NotFound(new ErrorResponse { Error = $"Card {cardId} not found." });

        return CreatedAtAction(
            nameof(GetTransaction),
            new { cardId, transactionId = transaction.Id },
            transaction);
    }

    [HttpGet("{transactionId:guid}")]
    [ProducesResponseType(typeof(TransactionWithConversionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetTransaction(
        Guid cardId,
        Guid transactionId,
        [FromQuery] string currency,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(currency))
            return BadRequest(new ErrorResponse { Error = "The 'currency' query parameter is required." });

        var result = await _transactionService.GetTransactionWithConversionAsync(cardId, transactionId, currency, ct);
        return result is null
            ? NotFound(new ErrorResponse { Error = $"Transaction {transactionId} not found." })
            : Ok(result);
    }
}
