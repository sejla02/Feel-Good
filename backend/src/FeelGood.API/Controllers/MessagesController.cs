using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

public sealed record MessageInput([Required, StringLength(2000)] string Body);

[ApiController, Authorize(Roles = AccountRoles.Member + "," + AccountRoles.Trainer),
 Route("api/consultations/bookings/{bookingId:int}/messages")]
public sealed class MessagesController(MessageStore messages) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> List(int bookingId, [Range(1, 1000000)] int page = 1,
        [Range(1, 100)] int size = 30, CancellationToken ct = default)
    {
        var result = await messages.List(Owner, bookingId, page, size, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Send(int bookingId, MessageInput input, CancellationToken ct)
    {
        try
        {
            var result = await messages.Send(Owner, bookingId, input.Body, ct);
            return result is null ? NotFound() : StatusCode(201, result);
        }
        catch (ConsultationConflict ex) { return Conflict(new ProblemDetails { Detail = ex.Message }); }
    }
}
