using System.ComponentModel.DataAnnotations;
using FeelGood.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/workouts")]
public sealed class WorkoutsController(IWorkouts workouts) : ControllerBase
{
    private const string Admin = "Admin";

    [HttpGet]
    public Task<Page<WorkoutDto>> List([StringLength(120)] string? search = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default) => workouts.List(search, page, size, User.IsInRole(Admin), ct);

    [HttpGet("summary"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var total = await workouts.List(null, 1, 1, true, ct);
        var published = await workouts.List(null, 1, 1, false, ct);
        return Ok(new { total = total.Total, published = published.Total });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WorkoutDto>> Get(int id, CancellationToken ct)
    {
        var workout = await workouts.Get(id, User.IsInRole(Admin), ct);
        return workout is null ? NotFound() : Ok(workout);
    }

    [HttpPost, Authorize(Roles = Admin)]
    public async Task<ActionResult<WorkoutDto>> Create(WorkoutInput input, CancellationToken ct)
    {
        var workout = await workouts.Create(input, ct);
        return CreatedAtAction(nameof(Get), new { id = workout.Id }, workout);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Update(int id, WorkoutInput input, CancellationToken ct) =>
        await workouts.Update(id, input, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Archive(int id, CancellationToken ct) =>
        await workouts.Archive(id, ct) ? NoContent() : NotFound();
}
