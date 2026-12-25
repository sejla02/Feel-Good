using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class NutritionPlanStore(FeelGoodDb db) : INutritionPlans
{
    private Expression<Func<NutritionPlan, NutritionPlanDto>> Project =>
        x => new(x.Id, x.Name, x.Description, x.DurationDays, x.DailyCalories, x.MealSchedule,
            x.DietTypeId, x.DietType.Name, x.GoalId, x.Goal!.Name,
            x.Premium, x.Published, x.CreatedAt,
            db.Enrollments.Count(e => e.NutritionPlanId == x.Id && e.Status == EnrollmentStatus.Active),
            db.VisibleRatings.Where(r => r.NutritionPlanId == x.Id).Average(r => (double?)r.Score),
            db.ContentImages.Where(i => i.NutritionPlanId == x.Id).Select(i => (DateTime?)i.UpdatedAt).FirstOrDefault(),
            x.Meals.OrderBy(m => m.Position)
                .Select(m => new MealDto(m.Name, m.Calories, m.ProteinG, m.CarbsG, m.FatG)).ToList());

    private IQueryable<NutritionPlan> Visible(bool includeDrafts) =>
        db.NutritionPlans.AsNoTracking().Where(x => x.DeletedAt == null && (includeDrafts || x.Published));

    private Task<NutritionPlan?> Find(int id, CancellationToken ct) =>
        db.NutritionPlans.Include(x => x.Meals).SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, ct);

    public async Task<Page<NutritionPlanDto>> List(NutritionPlanFilter filter, int page, int size, bool includeDrafts, CancellationToken ct)
    {
        var query = Visible(includeDrafts);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(term));
        }
        if (filter.DietTypeId is { } diet) query = query.Where(x => x.DietTypeId == diet);
        if (filter.GoalId is { } goal) query = query.Where(x => x.GoalId == goal);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public Task<NutritionPlanDto?> Get(int id, bool includeDrafts, CancellationToken ct) =>
        Visible(includeDrafts).Where(x => x.Id == id).Select(Project).SingleOrDefaultAsync(ct);

    public async Task<NutritionPlanDto> Create(NutritionPlanInput input, CancellationToken ct)
    {
        var plan = new NutritionPlan { Name = "", Description = "", MealSchedule = "", CreatedAt = DateTime.UtcNow };
        await Apply(plan, input, ct);
        db.NutritionPlans.Add(plan);
        await Save(plan, ct);
        return (await Get(plan.Id, true, ct))!;
    }

    public async Task<bool> Update(int id, NutritionPlanInput input, CancellationToken ct)
    {
        var plan = await Find(id, ct);
        if (plan is null) return false;
        await Apply(plan, input, ct);
        await Save(plan, ct);
        return true;
    }

    public async Task<bool> SetPublished(int id, bool published, CancellationToken ct)
    {
        var plan = await Find(id, ct);
        if (plan is null) return false;
        plan.Published = published;
        await Save(plan, ct);
        return true;
    }

    public async Task<bool> Delete(int id, CancellationToken ct)
    {
        var plan = await Find(id, ct);
        if (plan is null) return false;
        plan.Published = false;
        plan.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private Task Save(NutritionPlan plan, CancellationToken ct)
    {
        var announce = plan.Published && plan.AnnouncedAt is null;
        if (announce) plan.AnnouncedAt = DateTime.UtcNow;
        return db.SaveAndAnnounce(announce, "Novi plan ishrane", plan.Name + (plan.Premium ? " (Premium)" : "") + " je dostupan u katalogu.",
            null, plan, ct);
    }

    private async Task Apply(NutritionPlan plan, NutritionPlanInput input, CancellationToken ct)
    {
        await db.RequireReference<DietType>(input.DietTypeId, ct);
        await db.RequireReference<FitnessGoal>(input.GoalId, ct);
        plan.Name = input.Name.Trim();
        plan.Description = input.Description.Trim();
        plan.DurationDays = input.DurationDays;
        plan.DailyCalories = input.DailyCalories;
        plan.MealSchedule = input.MealSchedule.Trim();
        plan.DietTypeId = input.DietTypeId;
        plan.GoalId = input.GoalId;
        plan.Premium = input.Premium;
        plan.Published = input.Published;
        if (input.Meals is null) return;
        plan.Meals.Clear();
        plan.Meals.AddRange(input.Meals.Select((meal, index) => new NutritionMeal
        {
            Position = index + 1, Name = meal.Name.Trim(), Calories = meal.Calories,
            ProteinG = meal.ProteinG, CarbsG = meal.CarbsG, FatG = meal.FatG
        }));
    }
}
