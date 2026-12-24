using System.Text.RegularExpressions;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed record RecommendationDto(int Id, CatalogKind Kind, string Name, string Reason, double? Rating);

public sealed class RecommendationStore(FeelGoodDb db)
{
    public Task<string?> Interests(string owner, CancellationToken ct) =>
        db.RecommendationPreferences.Where(p => p.AccountId == owner).Select(p => p.Interests).SingleOrDefaultAsync(ct);

    public Task SaveInterests(string owner, string interests, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "RecommendationPreferences" ("AccountId", "Interests") VALUES ({owner}, {interests.Trim()})
            ON CONFLICT ("AccountId") DO UPDATE SET "Interests"=EXCLUDED."Interests"
            """, ct);

    public async Task<bool> Rate(string owner, CatalogKind kind, int id, short score, CancellationToken ct)
    {
        if (kind == CatalogKind.Workout && await db.Workouts.AnyAsync(w => w.Id == id && w.Published, ct))
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ContentRatings" ("AccountId","WorkoutId","Score") VALUES ({owner},{id},{score})
                ON CONFLICT ("AccountId","WorkoutId") DO UPDATE SET "Score"=EXCLUDED."Score"
                """, ct);
            return true;
        }
        if (kind != CatalogKind.Nutrition || !await db.NutritionPlans.AnyAsync(w => w.Id == id && w.Published, ct))
            return false;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ContentRatings" ("AccountId","NutritionPlanId","Score") VALUES ({owner},{id},{score})
            ON CONFLICT ("AccountId","NutritionPlanId") DO UPDATE SET "Score"=EXCLUDED."Score"
            """, ct);
        return true;
    }

    private sealed record Content(int Id, string Name, string Description, int Votes, double? Average, short? MyScore);
    private static HashSet<string> Words(string input) => Regex.Matches(input.ToLowerInvariant(), @"[\p{L}\p{N}]{3,}")
        .Select(m => m.Value).ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlyList<RecommendationDto>> Recommend(string owner, CancellationToken ct)
    {
        var interests = Words(await Interests(owner, ct) ?? "");
        var workouts = await db.Workouts.AsNoTracking().Where(w => w.Published)
            .OrderByDescending(w => db.ContentRatings.Count(r => r.WorkoutId == w.Id)).ThenBy(w => w.Id).Take(500)
            .Select(w => new Content(w.Id, w.Name, w.Description,
                db.ContentRatings.Count(r => r.WorkoutId == w.Id),
                db.ContentRatings.Where(r => r.WorkoutId == w.Id).Average(r => (double?)r.Score),
                db.ContentRatings.Where(r => r.WorkoutId == w.Id && r.AccountId == owner).Select(r => (short?)r.Score).FirstOrDefault()))
            .ToListAsync(ct);
        var plans = await db.NutritionPlans.AsNoTracking().Where(w => w.Published)
            .OrderByDescending(w => db.ContentRatings.Count(r => r.NutritionPlanId == w.Id)).ThenBy(w => w.Id).Take(500)
            .Select(w => new Content(w.Id, w.Name, w.Description + " " + w.MealSchedule,
                db.ContentRatings.Count(r => r.NutritionPlanId == w.Id),
                db.ContentRatings.Where(r => r.NutritionPlanId == w.Id).Average(r => (double?)r.Score),
                db.ContentRatings.Where(r => r.NutritionPlanId == w.Id && r.AccountId == owner).Select(r => (short?)r.Score).FirstOrDefault()))
            .ToListAsync(ct);

        return Rank(workouts, interests, CatalogKind.Workout).Concat(Rank(plans, interests, CatalogKind.Nutrition)).ToList();
    }

    private static IEnumerable<RecommendationDto> Rank(IReadOnlyList<Content> content, HashSet<string> interests, CatalogKind kind)
    {
        var liked = content.Where(c => c.MyScore >= 4)
            .SelectMany(c => Words(c.Name + " " + c.Description)).ToHashSet(StringComparer.Ordinal);
        return content.Where(c => c.MyScore is null or >= 3).Select(c =>
        {
            var words = Words(c.Name + " " + c.Description);
            var explicitMatches = words.Intersect(interests).OrderBy(word => word).Take(8).ToArray();
            var feedbackMatches = words.Intersect(liked).Take(8).Count();
            var relevance = 3 * explicitMatches.Length + feedbackMatches;
            var reason = explicitMatches.Length > 0 ? "Podudara se s interesima: " + string.Join(", ", explicitMatches)
                : feedbackMatches > 0 ? "Slično sadržaju koji ste visoko ocijenili."
                : c.Votes > 0 ? $"Prosječna ocjena {c.Average:0.0}/5 iz {c.Votes} ocjena."
                : "Dostupno u katalogu; još nema ocjena.";
            return (c, relevance, reason);
        }).OrderByDescending(x => x.relevance).ThenByDescending(x => x.c.Average)
          .ThenByDescending(x => x.c.Votes).ThenBy(x => x.c.Id).Take(3)
          .Select(x => new RecommendationDto(x.c.Id, kind, x.c.Name, x.reason, x.c.Average));
    }
}
