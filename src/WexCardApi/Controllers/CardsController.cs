using Microsoft.AspNetCore.Mvc;
using WexCardApi.DTOs;
using WexCardApi.Services;

namespace WexCardApi.Controllers;

[ApiController]
[Route("api/cards")]
[Produces("application/json")]
public class CardsController : ControllerBase
{
    private readonly ICardService _cardService;

    public CardsController(ICardService cardService) => _cardService = cardService;

    [HttpPost]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateCard([FromBody] CreateCardRequest request, CancellationToken ct)
    {
        var card = await _cardService.CreateCardAsync(request, ct);
        return CreatedAtAction(nameof(GetCard), new { cardId = card.Id }, card);
    }

    [HttpGet("{cardId:guid}")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCard(Guid cardId, CancellationToken ct)
    {
        var card = await _cardService.GetCardAsync(cardId, ct);
        return card is null ? NotFound() : Ok(card);
    }

    [HttpGet("{cardId:guid}/balance")]
    [ProducesResponseType(typeof(CardBalanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetBalance(Guid cardId, [FromQuery] string currency, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(currency))
            return BadRequest(new ErrorResponse { Error = "The 'currency' query parameter is required." });

        var balance = await _cardService.GetBalanceAsync(cardId, currency, ct);
        return balance is null ? NotFound(new ErrorResponse { Error = $"Card {cardId} not found." }) : Ok(balance);
    }
}
