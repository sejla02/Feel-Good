using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public static class ContentAnnouncements
{
    /// <summary>Saves the changes and, for newly published content, notifies all active members with them.</summary>
    public static async Task SaveAndAnnounce(this FeelGoodDb db, bool announce, string title, string body,
        Workout? workout, NutritionPlan? plan, CancellationToken ct)
    {
        if (!announce)
        {
            await db.SaveChangesAsync(ct);
            return;
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        if (await db.PlatformSettings.Select(x => x.ContentNotices).SingleAsync(ct))
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "MemberNotices" ("OwnerId","Kind","Title","Body","WorkoutId","NutritionPlanId","At")
                SELECT "Id",{(int)NoticeKind.Content},{title},{body},{workout?.Id}::int,{plan?.Id}::int,{DateTime.UtcNow} FROM "Accounts"
                WHERE "Role"={AccountRoles.Member} AND "Active" AND "DeletedAt" IS NULL
                """, ct);
        await tx.CommitAsync(ct);
    }
}
