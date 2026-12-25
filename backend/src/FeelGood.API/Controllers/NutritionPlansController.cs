using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/nutrition-plans")]
public sealed class NutritionPlansController(INutritionPlans nutritionPlans, IMemberships memberships) : ControllerBase
{
    private async Task<bool> SeesPremium(CancellationToken ct) => !User.IsInRole(AccountRoles.Member) ||
        await memberships.HasPremium(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);

    [HttpGet]
    public async Task<Page<NutritionPlanDto>> List([StringLength(120)] string? search = null,
        int? dietTypeId = null, int? goalId = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default)
    {
        var result = await nutritionPlans.List(new(search, dietTypeId, goalId), page, size, User.IsInRole(AccountRoles.Admin), ct);
        return result.Items.Any(x => x.Premium) && !await SeesPremium(ct)
            ? result with { Items = result.Items.Select(x => x.Premium ? x.Lock() : x).ToList() } : result;
    }

    [HttpGet("summary"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var total = await nutritionPlans.List(new(), 1, 1, true, ct);
        var published = await nutritionPlans.List(new(), 1, 1, false, ct);
        return Ok(new { total = total.Total, published = published.Total });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<NutritionPlanDto>> Get(int id, CancellationToken ct)
    {
        var plan = await nutritionPlans.Get(id, User.IsInRole(AccountRoles.Admin), ct);
        if (plan is null) return NotFound();
        return Ok(plan.Premium && !await SeesPremium(ct) ? plan.Lock() : plan);
    }

    [HttpPost, Authorize(Roles = AccountRoles.Admin)]
    public async Task<ActionResult<NutritionPlanDto>> Create(NutritionPlanInput input, CancellationToken ct)
    {
        var plan = await nutritionPlans.Create(input, ct);
        return CreatedAtAction(nameof(Get), new { id = plan.Id }, plan);
    }

    [HttpPut("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Update(int id, NutritionPlanInput input, CancellationToken ct) =>
        await nutritionPlans.Update(id, input, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await nutritionPlans.Delete(id, ct) ? NoContent() : NotFound();

    [HttpPut("{id:int}/published"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> SetPublished(int id, PublishInput input, CancellationToken ct) =>
        await nutritionPlans.SetPublished(id, input.Published, ct) ? NoContent() : NotFound();
}
