using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

public sealed record InterestsInput([StringLength(400)] string? Interests);
public sealed record ScoreInput([Range(1,5)] short Score);

[ApiController, Authorize(Roles = AccountRoles.Member), Route("api/me/recommendations")]
public sealed class RecommendationsController(RecommendationStore store) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var items = await store.Recommend(Owner, ct);
        return Ok(new { interests = await store.Interests(Owner, ct), enabled = items is not null, items = items ?? [] });
    }

    [HttpPut("interests")]
    public async Task<IActionResult> SetInterests(InterestsInput input, CancellationToken ct)
    {
        await store.SaveInterests(Owner, input.Interests ?? "", ct);
        return NoContent();
    }

    [HttpPut("ratings/{kind}/{id:int}")]
    public async Task<IActionResult> Rate(CatalogKind kind, int id, ScoreInput input, CancellationToken ct) =>
        await store.Rate(Owner, kind, id, input.Score, ct) switch
        {
            RatingResult.Done => NoContent(),
            RatingResult.PremiumRequired => StatusCode(StatusCodes.Status403Forbidden,
                new ProblemDetails { Detail = "Za ovaj sadržaj je potrebna Premium članarina." }),
            _ => NotFound()
        };
}
