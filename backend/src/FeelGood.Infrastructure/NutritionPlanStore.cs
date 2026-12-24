using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class NutritionPlanStore(FeelGoodDb db) : INutritionPlans
{
    private static readonly Expression<Func<NutritionPlan, NutritionPlanDto>> Project =
        x => new(x.Id, x.Name, x.Description, x.DurationDays, x.DailyCalories, x.MealSchedule, x.Published);

    private IQueryable<NutritionPlan> Visible(bool includeDrafts) =>
        db.NutritionPlans.AsNoTracking().Where(x => includeDrafts || x.Published);

    public async Task<Page<NutritionPlanDto>> List(string? search, int page, int size, bool includeDrafts, CancellationToken ct)
    {
        var query = Visible(includeDrafts);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public Task<NutritionPlanDto?> Get(int id, bool includeDrafts, CancellationToken ct) =>
        Visible(includeDrafts).Where(x => x.Id == id).Select(Project).SingleOrDefaultAsync(ct);

    public async Task<NutritionPlanDto> Create(NutritionPlanInput input, CancellationToken ct)
    {
        var plan = new NutritionPlan { Name = input.Name.Trim(), Description = input.Description.Trim(),
            DurationDays = input.DurationDays, DailyCalories = input.DailyCalories,
            MealSchedule = input.MealSchedule.Trim(), Published = input.Published };
        db.NutritionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        return new(plan.Id, plan.Name, plan.Description, plan.DurationDays, plan.DailyCalories, plan.MealSchedule, plan.Published);
    }

    public async Task<bool> Update(int id, NutritionPlanInput input, CancellationToken ct)
    {
        var plan = await db.NutritionPlans.FindAsync([id], ct);
        if (plan is null) return false;
        plan.Name = input.Name.Trim();
        plan.Description = input.Description.Trim();
        plan.DurationDays = input.DurationDays;
        plan.DailyCalories = input.DailyCalories;
        plan.MealSchedule = input.MealSchedule.Trim();
        plan.Published = input.Published;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Archive(int id, CancellationToken ct)
    {
        var plan = await db.NutritionPlans.FindAsync([id], ct);
        if (plan is null) return false;
        plan.Published = false;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
