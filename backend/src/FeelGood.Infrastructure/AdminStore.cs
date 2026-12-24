using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class AdminStore(FeelGoodDb db, ConsultationStore consultations)
{
    // Settings

    private static readonly Expression<Func<PlatformSettings, PlatformSettingsDto>> ProjectSettings =
        x => new(x.PremiumSales, x.ConsultationNotices, x.PaymentNotices, x.ContentNotices, x.RecommendationsEnabled, x.RecommendationsPerKind,
            x.InterestWeight, x.GoalWeight, x.ActivityWeight, x.RatingWeight, x.BmiWeight, x.LevelWeight, x.PopularityWeight);

    public Task<PlatformSettingsDto> Settings(CancellationToken ct) => db.PlatformSettings.Select(ProjectSettings).SingleAsync(ct);

    public async Task SaveSettings(PlatformSettingsDto input, CancellationToken ct)
    {
        var settings = await db.PlatformSettings.SingleAsync(ct);
        settings.PremiumSales = input.PremiumSales;
        settings.ConsultationNotices = input.ConsultationNotices;
        settings.PaymentNotices = input.PaymentNotices;
        settings.ContentNotices = input.ContentNotices;
        settings.RecommendationsEnabled = input.RecommendationsEnabled;
        settings.RecommendationsPerKind = input.RecommendationsPerKind;
        settings.InterestWeight = decimal.Round(input.InterestWeight, 1);
        settings.GoalWeight = decimal.Round(input.GoalWeight, 1);
        settings.ActivityWeight = decimal.Round(input.ActivityWeight, 1);
        settings.RatingWeight = decimal.Round(input.RatingWeight, 1);
        settings.BmiWeight = decimal.Round(input.BmiWeight, 1);
        settings.LevelWeight = decimal.Round(input.LevelWeight, 1);
        settings.PopularityWeight = decimal.Round(input.PopularityWeight, 1);
        settings.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    // Dashboard

    public async Task<DashboardDto> Dashboard(int months, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - months);
        var recently = now.AddDays(-30);

        var joined = await db.Accounts.Where(x => x.Role == AccountRoles.Member && x.CreatedAt >= start)
            .GroupBy(x => new { x.CreatedAt.Year, x.CreatedAt.Month }).Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToDictionaryAsync(x => (x.Year, x.Month), x => x.Count, ct);
        // Every booking starts with exactly one "pending" change.
        var booked = await db.BookingChanges.Where(x => x.Status == BookingStatus.Pending && x.At >= start)
            .GroupBy(x => new { x.At.Year, x.At.Month }).Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToDictionaryAsync(x => (x.Year, x.Month), x => x.Count, ct);
        var sold = await db.Payments.Where(x => x.PaidAt >= start)
            .GroupBy(x => new { x.PaidAt!.Value.Year, x.PaidAt!.Value.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count(), Revenue = g.Sum(x => x.Status == PaymentStatus.Paid ? x.Amount : 0) })
            .ToDictionaryAsync(x => (x.Year, x.Month), ct);
        var series = Enumerable.Range(0, months).Select(offset => start.AddMonths(offset)).Select(month =>
        {
            var key = (month.Year, month.Month);
            var sales = sold.GetValueOrDefault(key);
            return new MonthStats(month.Year, month.Month, joined.GetValueOrDefault(key), booked.GetValueOrDefault(key),
                sales?.Count ?? 0, sales?.Revenue ?? 0);
        }).ToList();

        var members = db.Accounts.Where(x => x.Role == AccountRoles.Member && x.DeletedAt == null);
        return new(await members.CountAsync(ct), await members.CountAsync(x => x.LastActiveAt >= recently, ct),
            await db.Memberships.Where(x => x.RevokedAt == null && x.StartsAt <= now && x.EndsAt > now)
                .Select(x => x.AccountId).Distinct().CountAsync(ct),
            await db.ConsultationBookings.CountAsync(x => x.Status == BookingStatus.Pending, ct),
            await db.ConsultationBookings.CountAsync(x => x.Status == BookingStatus.Confirmed && x.Slot.StartsAt > now, ct),
            await db.ConsultationBookings.CountAsync(x => x.Status == BookingStatus.Completed, ct),
            await db.Payments.Where(x => x.Status == PaymentStatus.Paid).SumAsync(x => x.Amount, ct),
            await db.Payments.Where(x => x.Status == PaymentStatus.Refunded).SumAsync(x => x.Amount, ct),
            await db.RefundRequests.CountAsync(PaymentStore.OpenRefund, ct), series);
    }

    // Ratings

    public async Task<Page<RatingDto>> Ratings(bool? hidden, CatalogKind? kind, int? score, string? search, int page, int size,
        CancellationToken ct)
    {
        var ratings = db.ContentRatings.AsNoTracking();
        if (hidden is { } state) ratings = ratings.Where(x => (x.HiddenAt != null) == state);
        if (kind is { } type) ratings = ratings.Where(x => (type == CatalogKind.Workout) == (x.WorkoutId != null));
        if (score is { } value) ratings = ratings.Where(x => x.Score == value);
        var query = ratings.Join(db.Accounts, x => x.AccountId, x => x.Id, (rating, member) => new
        {
            Rating = rating, Member = member,
            Content = rating.WorkoutId != null
                ? db.Workouts.Where(w => w.Id == rating.WorkoutId).Select(w => w.Name).First()
                : db.NutritionPlans.Where(p => p.Id == rating.NutritionPlanId).Select(p => p.Name).First()
        });
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Content.ToLower().Contains(term) || x.Member.Username.Contains(term) ||
                (x.Member.FirstName + " " + x.Member.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.Rating.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new RatingDto(x.Rating.Id, x.Rating.WorkoutId != null ? CatalogKind.Workout : CatalogKind.Nutrition,
                x.Content, x.Member.FirstName + " " + x.Member.LastName, x.Member.Username, x.Rating.Score, x.Rating.RatedAt,
                x.Rating.HiddenAt != null)).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<bool> SetHidden(int id, bool hidden, CancellationToken ct)
    {
        DateTime? at = hidden ? DateTime.UtcNow : null;
        return await db.ContentRatings.Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(r => r.HiddenAt, at), ct) > 0;
    }

    // Accounts

    public async Task<AccountHistory?> History(string id, CancellationToken ct)
    {
        var account = await db.Accounts.Where(x => x.Id == id && x.DeletedAt == null)
            .Select(x => new { x.CreatedAt, x.LastActiveAt }).SingleOrDefaultAsync(ct);
        if (account is null) return null;

        const int recent = 20;
        var now = DateTime.UtcNow;
        var logs = db.WorkoutLogs.Where(x => x.AccountId == id);
        var programs = db.Enrollments.Where(x => x.AccountId == id);
        var bookings = db.ConsultationBookings.Where(x => x.MemberId == id || x.Slot.TrainerId == id);
        var payments = db.Payments.Where(x => x.AccountId == id && x.PaidAt != null);
        var ratings = db.ContentRatings.Where(x => x.AccountId == id);

        var items = new List<HistoryItem>();
        items.AddRange(await logs.OrderByDescending(x => x.CreatedAt).Take(recent)
            .Select(x => new HistoryItem(HistoryKind.Workout, x.Name, x.CreatedAt)).ToListAsync(ct));
        items.AddRange(await programs.OrderByDescending(x => x.StartedAt).Take(recent)
            .Select(x => new HistoryItem(HistoryKind.Program, x.WorkoutId != null ? x.Workout!.Name : x.NutritionPlan!.Name, x.StartedAt))
            .ToListAsync(ct));
        items.AddRange(await bookings.OrderByDescending(x => x.Id).Take(recent)
            .Select(x => new HistoryItem(HistoryKind.Consultation, x.MemberId == id
                ? x.Slot.Trainer.FirstName + " " + x.Slot.Trainer.LastName : x.Member.FirstName + " " + x.Member.LastName,
                x.Changes.Min(c => c.At))).ToListAsync(ct));
        items.AddRange(await payments.OrderByDescending(x => x.PaidAt).Take(recent)
            .Select(x => new HistoryItem(HistoryKind.Payment, x.PlanName, x.PaidAt!.Value)).ToListAsync(ct));
        items.AddRange(await ratings.Where(x => x.RatedAt != null).OrderByDescending(x => x.RatedAt).Take(recent)
            .Select(x => new HistoryItem(HistoryKind.Rating, (x.WorkoutId != null
                ? db.Workouts.Where(w => w.Id == x.WorkoutId).Select(w => w.Name).First()
                : db.NutritionPlans.Where(p => p.Id == x.NutritionPlanId).Select(p => p.Name).First()) + " · " + x.Score + "/5",
                x.RatedAt!.Value)).ToListAsync(ct));

        return new(account.CreatedAt, account.LastActiveAt,
            await db.Memberships.Where(x => x.AccountId == id && x.RevokedAt == null && x.EndsAt > now).MaxAsync(x => (DateTime?)x.EndsAt, ct),
            await logs.CountAsync(ct), await programs.CountAsync(ct), await bookings.CountAsync(ct), await payments.CountAsync(ct),
            await ratings.CountAsync(ct), items.OrderByDescending(x => x.At).Take(recent).ToList());
    }

    /// <summary>
    /// Removes personal data and closes the account. Payments, bookings, messages and ratings stay without the person's name.
    /// </summary>
    public async Task<bool> DeleteAccount(string admin, string id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Accounts\" WHERE \"Id\" = {id} FOR UPDATE", ct);
        db.ChangeTracker.Clear();
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, ct);
        if (account is null) return false;
        if (account.Role == AccountRoles.Admin) throw new AdministrationProblem("Administratorski račun je zaštićen.");
        if (await db.RefundRequests.Where(PaymentStore.OpenRefund).AnyAsync(x => db.Payments.Any(p => p.Id == x.PaymentId && p.AccountId == id), ct))
            throw new AdministrationProblem("Korisnik ima otvoren zahtjev za povrat novca. Prvo ga riješite.");

        var now = DateTime.UtcNow;
        await consultations.CloseAll(id, admin, ct);
        account.Username = "obrisan-" + Guid.NewGuid().ToString("N")[..16];
        account.Email = account.Username + "@deleted.invalid";
        (account.FirstName, account.LastName) = ("Obrisan", "korisnik");
        (account.BirthDate, account.Goal, account.Sex, account.HeightCm, account.Specialty) = (null, null, null, null, null);
        (account.PasswordHash, account.Active, account.DeletedAt) = ("", false, now);
        await db.SaveChangesAsync(ct);

        await db.AccountSessions.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.OutboxMessages.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.PasswordResets.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.AccountPhotos.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.RecommendationPreferences.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.ProgressEntries.Where(x => x.OwnerId == id).ExecuteDeleteAsync(ct);
        await db.WorkoutLogs.Where(x => x.AccountId == id).ExecuteDeleteAsync(ct);
        await db.MemberNotices.Where(x => x.OwnerId == id).ExecuteDeleteAsync(ct);
        await db.Enrollments.Where(x => x.AccountId == id && x.Status == EnrollmentStatus.Active)
            .ExecuteUpdateAsync(x => x.SetProperty(e => e.Status, EnrollmentStatus.Cancelled).SetProperty(e => e.EndedAt, now), ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
