using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/workouts")]
public sealed class WorkoutsController(IWorkouts workouts, IMemberships memberships) : ControllerBase
{
    private async Task<bool> SeesPremium(CancellationToken ct) => !User.IsInRole(AccountRoles.Member) ||
        await memberships.HasPremium(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);

    [HttpGet]
    public async Task<Page<WorkoutDto>> List([StringLength(120)] string? search = null,
        int? typeId = null, WorkoutDifficulty? difficulty = null, int? goalId = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default)
    {
        var result = await workouts.List(new(search, typeId, difficulty, goalId), page, size, User.IsInRole(AccountRoles.Admin), ct);
        return result.Items.Any(x => x.Premium) && !await SeesPremium(ct)
            ? result with { Items = result.Items.Select(x => x.Premium ? x.Lock() : x).ToList() } : result;
    }

    [HttpGet("summary"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var total = await workouts.List(new(), 1, 1, true, ct);
        var published = await workouts.List(new(), 1, 1, false, ct);
        return Ok(new { total = total.Total, published = published.Total });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WorkoutDto>> Get(int id, CancellationToken ct)
    {
        var workout = await workouts.Get(id, User.IsInRole(AccountRoles.Admin), ct);
        if (workout is null) return NotFound();
        return Ok(workout.Premium && !await SeesPremium(ct) ? workout.Lock() : workout);
    }

    [HttpPost, Authorize(Roles = AccountRoles.Admin)]
    public async Task<ActionResult<WorkoutDto>> Create(WorkoutInput input, CancellationToken ct)
    {
        var workout = await workouts.Create(input, ct);
        return CreatedAtAction(nameof(Get), new { id = workout.Id }, workout);
    }

    [HttpPut("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Update(int id, WorkoutInput input, CancellationToken ct) =>
        await workouts.Update(id, input, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await workouts.Delete(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id:int}/published"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> SetPublished(int id, PublishInput input, CancellationToken ct) =>
        await workouts.SetPublished(id, input.Published, ct) ? NoContent() : NotFound();
}
