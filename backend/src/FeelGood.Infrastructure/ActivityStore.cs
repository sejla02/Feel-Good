using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Infrastructure;

public sealed class ActivityStore(FeelGoodDb db, IMemberships memberships) : IActivity
{
    private static readonly Expression<Func<WorkoutLog, WorkoutLogDto>> ProjectLog =
        x => new(x.Id, x.WorkoutId, x.Name, x.TypeId, x.Type.Name, x.Day, x.DurationMinutes, x.Calories);

    private IQueryable<WorkoutLog> OwnLogs(string owner) => db.WorkoutLogs.AsNoTracking().Where(x => x.AccountId == owner);

    public async Task<ActivitySummary> Summary(string owner, DateOnly day, CancellationToken ct)
    {
        var month = new DateOnly(day.Year, day.Month, 1);
        var nextMonth = month.AddMonths(1);
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var nextMonday = monday.AddDays(7);

        var totals = await OwnLogs(owner).Where(x => x.Day >= month && x.Day < nextMonth).GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Minutes = g.Sum(x => x.DurationMinutes), Calories = g.Sum(x => x.Calories ?? 0) })
            .SingleOrDefaultAsync(ct);
        var days = await OwnLogs(owner).Where(x => x.Day >= monday && x.Day < nextMonday).GroupBy(x => x.Day)
            .Select(g => new { g.Key, Minutes = g.Sum(x => x.DurationMinutes), Calories = g.Sum(x => x.Calories ?? 0) })
            .ToDictionaryAsync(x => x.Key, ct);
        var week = Enumerable.Range(0, 7).Select(monday.AddDays).Select(date => days.TryGetValue(date, out var found)
            ? new DayActivity(date, found.Minutes, found.Calories) : new DayActivity(date, 0, 0)).ToList();
        return new(totals?.Count ?? 0, totals?.Minutes ?? 0, totals?.Calories ?? 0, week);
    }

    public async Task<Page<EnrollmentDto>> Enrollments(string owner, bool? active, CatalogKind? kind, int? contentId,
        int page, int size, CancellationToken ct)
    {
        var query = db.Enrollments.AsNoTracking().Where(x => x.AccountId == owner);
        if (active is { } open) query = query.Where(x => (x.Status == EnrollmentStatus.Active) == open);
        if (kind is { } value) query = query.Where(x => (value == CatalogKind.Workout) == (x.WorkoutId != null));
        if (contentId is { } id) query = query.Where(x => (x.WorkoutId ?? x.NutritionPlanId) == id);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.EndedAt ?? x.StartedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new EnrollmentDto(x.Id, x.WorkoutId != null ? CatalogKind.Workout : CatalogKind.Nutrition,
                (x.WorkoutId ?? x.NutritionPlanId)!.Value, x.WorkoutId != null ? x.Workout!.Name : x.NutritionPlan!.Name,
                x.Status, x.StartedAt, x.EndedAt,
                db.ContentImages.Where(i => i.WorkoutId == x.WorkoutId && i.NutritionPlanId == x.NutritionPlanId)
                    .Select(i => (DateTime?)i.UpdatedAt).FirstOrDefault())).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<(EnrollmentResult Result, int Id)> Enroll(string owner, EnrollInput input, CancellationToken ct)
    {
        var workout = input.Kind == CatalogKind.Workout;
        var content = workout
            ? db.Workouts.Where(x => x.Id == input.ContentId && x.Published && x.DeletedAt == null).Select(x => (bool?)x.Premium)
            : db.NutritionPlans.Where(x => x.Id == input.ContentId && x.Published && x.DeletedAt == null).Select(x => (bool?)x.Premium);
        var premium = await content.SingleOrDefaultAsync(ct);
        if (premium is null) return (EnrollmentResult.NotFound, 0);
        if (premium.Value && !await memberships.HasPremium(owner, ct)) return (EnrollmentResult.PremiumRequired, 0);

        var enrollment = new Enrollment
        {
            AccountId = owner, WorkoutId = workout ? input.ContentId : null,
            NutritionPlanId = workout ? null : input.ContentId, StartedAt = DateTime.UtcNow
        };
        db.Enrollments.Add(enrollment);
        // The unique index decides, so two simultaneous requests cannot both succeed.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return (EnrollmentResult.Conflict, 0);
        }
        return (EnrollmentResult.Done, enrollment.Id);
    }

    public async Task<EnrollmentResult> End(string owner, int id, EnrollmentStatus status, CancellationToken ct)
    {
        var own = db.Enrollments.Where(x => x.Id == id && x.AccountId == owner);
        var now = DateTime.UtcNow;
        var changed = await own.Where(x => x.Status == EnrollmentStatus.Active)
            .ExecuteUpdateAsync(x => x.SetProperty(e => e.Status, status).SetProperty(e => e.EndedAt, now), ct);
        if (changed > 0) return EnrollmentResult.Done;
        return await own.AnyAsync(ct) ? EnrollmentResult.Conflict : EnrollmentResult.NotFound;
    }

    public async Task<Page<WorkoutLogDto>> Logs(string owner, int page, int size, CancellationToken ct)
    {
        var query = OwnLogs(owner);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.Day).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(ProjectLog).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<WorkoutLogDto?> AddLog(string owner, WorkoutLogInput input, CancellationToken ct)
    {
        var name = input.Name?.Trim() ?? "";
        var type = input.TypeId ?? WorkoutType.Other;
        if (input.WorkoutId is { } workoutId)
        {
            var premium = await memberships.HasPremium(owner, ct);
            // Members may finish a workout they follow even after it was unpublished or their membership ended.
            var workout = await db.Workouts.Where(x => x.Id == workoutId && x.DeletedAt == null && (x.Published && (premium || !x.Premium) ||
                    db.Enrollments.Any(e => e.WorkoutId == x.Id && e.AccountId == owner && e.Status == EnrollmentStatus.Active)))
                .Select(x => new { x.Name, x.TypeId }).SingleOrDefaultAsync(ct);
            if (workout is null) return null;
            (name, type) = (workout.Name, workout.TypeId);
        }
        await db.RequireReference<WorkoutType>(type, ct);
        var log = new WorkoutLog
        {
            AccountId = owner, WorkoutId = input.WorkoutId, Name = name, TypeId = type, Day = input.Day,
            DurationMinutes = input.DurationMinutes, Calories = input.Calories, CreatedAt = DateTime.UtcNow
        };
        db.WorkoutLogs.Add(log);
        await db.SaveChangesAsync(ct);
        return new(log.Id, log.WorkoutId, log.Name, log.TypeId, log.Type.Name, log.Day, log.DurationMinutes, log.Calories);
    }

    public async Task<bool> DeleteLog(string owner, int id, CancellationToken ct) =>
        await db.WorkoutLogs.Where(x => x.Id == id && x.AccountId == owner).ExecuteDeleteAsync(ct) > 0;
}
