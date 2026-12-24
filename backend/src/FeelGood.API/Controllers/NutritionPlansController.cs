using System.ComponentModel.DataAnnotations;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/nutrition-plans")]
public sealed class NutritionPlansController(INutritionPlans nutritionPlans) : ControllerBase
{
    private const string Admin = "Admin";

    [HttpGet]
    public Task<Page<NutritionPlanDto>> List([StringLength(120)] string? search = null,
        DietType? dietType = null, FitnessGoal? goal = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default) =>
        nutritionPlans.List(new(search, dietType, goal), page, size, User.IsInRole(Admin), ct);

    [HttpGet("summary"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var total = await nutritionPlans.List(new(), 1, 1, true, ct);
        var published = await nutritionPlans.List(new(), 1, 1, false, ct);
        return Ok(new { total = total.Total, published = published.Total });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<NutritionPlanDto>> Get(int id, CancellationToken ct)
    {
        var plan = await nutritionPlans.Get(id, User.IsInRole(Admin), ct);
        return plan is null ? NotFound() : Ok(plan);
    }

    [HttpPost, Authorize(Roles = Admin)]
    public async Task<ActionResult<NutritionPlanDto>> Create(NutritionPlanInput input, CancellationToken ct)
    {
        var plan = await nutritionPlans.Create(input, ct);
        return CreatedAtAction(nameof(Get), new { id = plan.Id }, plan);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Update(int id, NutritionPlanInput input, CancellationToken ct) =>
        await nutritionPlans.Update(id, input, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}"), Authorize(Roles = Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await nutritionPlans.Delete(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id:int}/published"), Authorize(Roles = Admin)]
    public async Task<IActionResult> SetPublished(int id, PublishInput input, CancellationToken ct) =>
        await nutritionPlans.SetPublished(id, input.Published, ct) ? NoContent() : NotFound();
}
