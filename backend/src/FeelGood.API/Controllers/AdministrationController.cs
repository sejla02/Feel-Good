using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize(Roles = AccountRoles.Admin), Route("api/admin")]
public sealed class AdministrationController(AdminStore store) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard([Range(1, 24)] int months = 6, CancellationToken ct = default) => store.Dashboard(months, ct);

    [HttpGet("settings")]
    public Task<PlatformSettingsDto> Settings(CancellationToken ct) => store.Settings(ct);

    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings(PlatformSettingsDto input, CancellationToken ct)
    {
        await store.SaveSettings(input, ct);
        return NoContent();
    }

    [HttpGet("ratings")]
    public Task<Page<RatingDto>> Ratings(bool? hidden, CatalogKind? kind, [Range(1, 5)] int? score, [StringLength(120)] string? search,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.Ratings(hidden, kind, score, search, page, size, ct);

    [HttpPut("ratings/{id:int}/hidden")]
    public async Task<IActionResult> SetHidden(int id, HiddenInput input, CancellationToken ct) =>
        await store.SetHidden(id, input.Hidden, ct) ? NoContent() : NotFound();

    [HttpGet("accounts/{id}/history")]
    public async Task<ActionResult<AccountHistory>> History(string id, CancellationToken ct) =>
        await store.History(id, ct) is { } history ? Ok(history) : NotFound();

    [HttpDelete("accounts/{id}")]
    public async Task<IActionResult> DeleteAccount(string id, CancellationToken ct)
    {
        try { return await store.DeleteAccount(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct) ? NoContent() : NotFound(); }
        catch (AdministrationProblem ex) { return Conflict(new ProblemDetails { Detail = ex.Message }); }
    }
}
