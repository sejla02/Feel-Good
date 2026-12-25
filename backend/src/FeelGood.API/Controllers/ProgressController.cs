using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize(Roles = AccountRoles.Member), Route("api/me/progress")]
public sealed class ProgressController(IProgress progress) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("summary")]
    public Task<DailyProgress> Summary([FromQuery] DateOnly? day, CancellationToken ct) =>
        progress.Summary(Owner, day ?? DateOnly.FromDateTime(DateTime.UtcNow), ct);

    [HttpGet]
    public Task<Page<ProgressDto>> History(ProgressMetric? metric,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        progress.History(Owner, metric, page, size, ct);

    [HttpPost]
    public async Task<ActionResult<ProgressDto>> Add(ProgressInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await progress.Add(Owner, input, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await progress.Delete(Owner, id, ct) ? NoContent() : NotFound();
}
