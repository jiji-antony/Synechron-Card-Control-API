
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CardControl.Api.Models;
using CardControl.Api.Services;

namespace CardControl.Api.Controllers;

[ApiController]
[Route("api/cards")]
[Authorize(Roles = "CardControl.Write")]
public class CardsController : ControllerBase
{
    private readonly JwePanDecryptor _decryptor;
    private readonly CardPlatformService _cardService;
    private readonly string[] _allowedCorporates;

    public CardsController(
        JwePanDecryptor decryptor,
        CardPlatformService cardService,
        IConfiguration configuration)
    {
        _decryptor = decryptor;
        _cardService = cardService;
        _allowedCorporates =
            configuration.GetSection("AllowedCorporates").Get<string[]>()
            ?? Array.Empty<string>();
    }

    [HttpPost("lock")]
    public Task<IActionResult> LockCard(
        [FromBody] CardActionRequest request,
        [FromHeader(Name = "X-Initiating-User")] string initiatingUser,
        CancellationToken cancellationToken)
    {
        return ProcessCardAction(
            request, initiatingUser, "lock", cancellationToken);
    }

    [HttpPost("unlock")]
    public Task<IActionResult> UnlockCard(
        [FromBody] CardActionRequest request,
        [FromHeader(Name = "X-Initiating-User")] string initiatingUser,
        CancellationToken cancellationToken)
    {
        return ProcessCardAction(
            request, initiatingUser, "unlock", cancellationToken);
    }

    private async Task<IActionResult> ProcessCardAction(
        CardActionRequest request,
        string initiatingUser,
        string action,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(initiatingUser) ||
            initiatingUser.Length > 128)
        {
            return BadRequest(new { message = "Invalid initiating user." });
        }

        if (string.IsNullOrWhiteSpace(request.EncryptedPan) ||
            string.IsNullOrWhiteSpace(request.CorporateId))
        {
            return BadRequest(new { message = "Encrypted PAN and corporate ID are required." });
        }

        if (!_allowedCorporates.Contains(
            request.CorporateId, StringComparer.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        try
        {
            var pan = _decryptor.Decrypt(request.EncryptedPan);

            var cardToken = await _cardService.TokenisePanAsync(
                pan, cancellationToken);

            var card = await _cardService.GetCardAsync(
                cardToken, cancellationToken);

            if (string.IsNullOrWhiteSpace(card.CorporateId) ||
                !string.Equals(
                    card.CorporateId,
                    request.CorporateId,
                    StringComparison.OrdinalIgnoreCase) ||
                !_allowedCorporates.Contains(
                    card.CorporateId,
                    StringComparer.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            await _cardService.ChangeCardStatusAsync(
                cardToken, action, initiatingUser, cancellationToken);

            return Ok(new
            {
                message = $"Card successfully {action}ed."
            });
        }
        catch (CryptographicException)
        {
            return BadRequest(new { message = "Invalid encrypted PAN." });
        }
        catch (DownstreamApiException ex)
        {
            return ex.ErrorCode switch
            {
                "InvalidPan" => BadRequest(new { message = "Invalid card details." }),
                "CardNotFound" => NotFound(new { message = "Card not found." }),
                "CardAlreadyLocked" => Conflict(new { message = "Card is already locked." }),
                "CardNotLocked" => Conflict(new { message = "Card is not locked." }),
                "CardCancelled" => StatusCode(422, new { message = "Cancelled cards cannot be changed." }),
                "ServiceUnavailable" => StatusCode(503, new { message = "Card service temporarily unavailable." }),
                _ => StatusCode(502, new { message = "A downstream service error occurred." })
            };
        }
        catch (HttpRequestException)
        {
            return StatusCode(503, new { message = "A downstream service is unavailable." });
        }
    }
}
