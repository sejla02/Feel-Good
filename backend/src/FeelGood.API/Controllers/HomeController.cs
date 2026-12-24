using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize(Roles = AccountRoles.Member), Route("api/me/home")]
public sealed class HomeController(HomeStore home) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HomeDto>> Get([FromQuery] DateOnly? day, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // The member's own date can differ from UTC by one day.
        if (day < today.AddDays(-1) || day > today.AddDays(1))
            return BadRequest(new ProblemDetails { Detail = "Datum na uređaju nije ispravan." });
        return await home.Get(User.FindFirstValue(ClaimTypes.NameIdentifier)!, day ?? today, ct);
    }
}
