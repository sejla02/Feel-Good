using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public enum RatingResult { Done, NotFound, PremiumRequired }

public sealed class RecommendationStore(FeelGoodDb db, IMemberships memberships)
{
    public Task<string?> Interests(string owner, CancellationToken ct) =>
        db.RecommendationPreferences.Where(p => p.AccountId == owner).Select(p => p.Interests).SingleOrDefaultAsync(ct);

    public Task SaveInterests(string owner, string interests, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "RecommendationPreferences" ("AccountId", "Interests") VALUES ({owner}, {interests.Trim()})
            ON CONFLICT ("AccountId") DO UPDATE SET "Interests"=EXCLUDED."Interests"
            """, ct);

    public async Task<RatingResult> Rate(string owner, CatalogKind kind, int id, short score, CancellationToken ct)
    {
        if (!Enum.IsDefined(kind)) return RatingResult.NotFound;
        var content = kind == CatalogKind.Workout
            ? db.Workouts.Where(w => w.Id == id && w.Published).Select(w => (bool?)w.Premium)
            : db.NutritionPlans.Where(p => p.Id == id && p.Published).Select(p => (bool?)p.Premium);
        if (await content.SingleOrDefaultAsync(ct) is not { } premium) return RatingResult.NotFound;
        // A member cannot judge content whose details are locked.
        if (premium && !await memberships.HasPremium(owner, ct)) return RatingResult.PremiumRequired;

        if (kind == CatalogKind.Workout)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ContentRatings" ("AccountId","WorkoutId","Score","RatedAt") VALUES ({owner},{id},{score},{DateTime.UtcNow})
                ON CONFLICT ("AccountId","WorkoutId") DO UPDATE SET "Score"=EXCLUDED."Score", "RatedAt"=EXCLUDED."RatedAt"
                """, ct);
        else
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ContentRatings" ("AccountId","NutritionPlanId","Score","RatedAt") VALUES ({owner},{id},{score},{DateTime.UtcNow})
                ON CONFLICT ("AccountId","NutritionPlanId") DO UPDATE SET "Score"=EXCLUDED."Score", "RatedAt"=EXCLUDED."RatedAt"
                """, ct);
        return RatingResult.Done;
    }

    /// <returns>Null when an administrator switched recommendations off.</returns>
    public async Task<IReadOnlyList<RecommendationDto>?> Recommend(string owner, CancellationToken ct)
    {
        var settings = await db.PlatformSettings.AsNoTracking().SingleAsync(ct);
        if (!settings.RecommendationsEnabled) return null;
        var weights = new RecommendationWeights((double)settings.InterestWeight, (double)settings.GoalWeight,
            (double)settings.ActivityWeight, (double)settings.RatingWeight, (double)settings.BmiWeight,
            (double)settings.LevelWeight, (double)settings.PopularityWeight);
        var member = await Signals(owner, ct);
        var premium = await memberships.HasPremium(owner, ct);
        var workouts = await db.Workouts.AsNoTracking().Where(w => w.Published)
            .OrderByDescending(w => db.VisibleRatings.Count(r => r.WorkoutId == w.Id)).ThenBy(w => w.Id).Take(500)
            .Select(w => new RecommendationContent(w.Id, CatalogKind.Workout, w.Name,
                // The reason must not reveal words from a description that is locked.
                w.Premium && !premium ? w.Name : w.Name + " " + w.Description, w.Premium,
                db.Enrollments.Any(e => e.WorkoutId == w.Id && e.AccountId == owner && e.Status == EnrollmentStatus.Active),
                w.Goal == null ? null : new Choice(w.Goal.Id, w.Goal.Name, w.Goal.BmiEffect),
                new Choice(w.Type.Id, w.Type.Name, w.Type.BmiEffect), w.Difficulty, null, null,
                db.VisibleRatings.Count(r => r.WorkoutId == w.Id),
                db.VisibleRatings.Where(r => r.WorkoutId == w.Id).Average(r => (double?)r.Score),
                db.ContentRatings.Where(r => r.WorkoutId == w.Id && r.AccountId == owner).Select(r => (short?)r.Score).FirstOrDefault(),
                db.Enrollments.Count(e => e.WorkoutId == w.Id && e.Status == EnrollmentStatus.Active),
                db.ContentImages.Where(i => i.WorkoutId == w.Id).Select(i => (DateTime?)i.UpdatedAt).FirstOrDefault()))
            .ToListAsync(ct);
        var plans = await db.NutritionPlans.AsNoTracking().Where(w => w.Published)
            .OrderByDescending(w => db.VisibleRatings.Count(r => r.NutritionPlanId == w.Id)).ThenBy(w => w.Id).Take(500)
            .Select(w => new RecommendationContent(w.Id, CatalogKind.Nutrition, w.Name,
                w.Premium && !premium ? w.Name : w.Name + " " + w.Description + " " + w.MealSchedule, w.Premium,
                db.Enrollments.Any(e => e.NutritionPlanId == w.Id && e.AccountId == owner && e.Status == EnrollmentStatus.Active),
                w.Goal == null ? null : new Choice(w.Goal.Id, w.Goal.Name, w.Goal.BmiEffect), null, null,
                new Choice(w.DietType.Id, w.DietType.Name, BmiEffect.None), w.DailyCalories,
                db.VisibleRatings.Count(r => r.NutritionPlanId == w.Id),
                db.VisibleRatings.Where(r => r.NutritionPlanId == w.Id).Average(r => (double?)r.Score),
                db.ContentRatings.Where(r => r.NutritionPlanId == w.Id && r.AccountId == owner).Select(r => (short?)r.Score).FirstOrDefault(),
                db.Enrollments.Count(e => e.NutritionPlanId == w.Id && e.Status == EnrollmentStatus.Active),
                db.ContentImages.Where(i => i.NutritionPlanId == w.Id).Select(i => (DateTime?)i.UpdatedAt).FirstOrDefault()))
            .ToListAsync(ct);
        return
        [
            .. Recommender.Rank(member, workouts, settings.RecommendationsPerKind, weights),
            .. Recommender.Rank(member, plans, settings.RecommendationsPerKind, weights)
        ];
    }

    private async Task<MemberSignals> Signals(string owner, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var recent = today.AddDays(-90);
        var account = await db.Accounts.Where(a => a.Id == owner).Select(a => new { a.GoalId, a.BirthDate }).SingleAsync(ct);
        var weight = await db.ProgressEntries.Where(e => e.OwnerId == owner && e.Metric == ProgressMetric.Weight)
            .OrderByDescending(e => e.Day).ThenByDescending(e => e.Id)
            .Select(e => new ProgressDto(e.Id, e.Day, e.Metric, e.Value, e.HeightCm)).FirstOrDefaultAsync(ct);

        var types = await db.WorkoutLogs.Where(l => l.AccountId == owner && l.Day >= recent).GroupBy(l => l.TypeId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        foreach (var type in await db.Enrollments.Where(e => e.AccountId == owner && e.WorkoutId != null &&
                     e.Status != EnrollmentStatus.Cancelled).Select(e => e.Workout!.TypeId).ToListAsync(ct))
            types[type] = types.GetValueOrDefault(type) + 1;
        var diets = await db.Enrollments.Where(e => e.AccountId == owner && e.NutritionPlanId != null && e.Status != EnrollmentStatus.Cancelled)
            .GroupBy(e => e.NutritionPlan!.DietTypeId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return new(await Interests(owner, ct) ?? "", account.GoalId,
            account.BirthDate <= today.AddYears(-18) ? weight?.Bmi : null,
            await db.WorkoutLogs.CountAsync(l => l.AccountId == owner, ct), types, diets);
    }
}
