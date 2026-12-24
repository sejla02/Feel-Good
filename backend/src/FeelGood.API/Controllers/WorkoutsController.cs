using System.ComponentModel.DataAnnotations;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/workouts")]
public sealed class WorkoutsController(IWorkouts workouts) : ControllerBase
{
    private const string Admin = "Admin";

    [HttpGet]
    public Task<Page<WorkoutDto>> List([StringLength(120)] string? search = null,
        WorkoutType? type = null, WorkoutDifficulty? difficulty = null, FitnessGoal? goal = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default) =>
        workouts.List(new(search, type, difficulty, goal), page, size, User.IsInRole(Admin), ct);

    [HttpGet("summary"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var total = await workouts.List(new(), 1, 1, true, ct);
        var published = await workouts.List(new(), 1, 1, false, ct);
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
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await workouts.Delete(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id:int}/published"), Authorize(Roles = Admin)]
    public async Task<IActionResult> SetPublished(int id, PublishInput input, CancellationToken ct) =>
        await workouts.SetPublished(id, input.Published, ct) ? NoContent() : NotFound();
}
