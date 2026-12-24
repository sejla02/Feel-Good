using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

/// <summary>The member's overview on the home screen.</summary>
public sealed class HomeStore(FeelGoodDb db, IProgress progress)
{
    public async Task<HomeDto> Get(string owner, DateOnly day, CancellationToken ct)
    {
        var today = await progress.Summary(owner, day, ct);
        var month = new DateOnly(day.Year, day.Month, 1);
        var weights = db.ProgressEntries.Where(x => x.OwnerId == owner && x.Metric == ProgressMetric.Weight && x.Day <= day);
        var before = await weights.Where(x => x.Day < month).OrderByDescending(x => x.Day).ThenByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Value }).FirstOrDefaultAsync(ct);
        var start = before ?? await weights.OrderBy(x => x.Day).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.Value }).FirstOrDefaultAsync(ct);

        var week = day.AddDays(-6);
        var water = await db.ProgressEntries
            .Where(x => x.OwnerId == owner && x.Metric == ProgressMetric.Water && x.Day >= week && x.Day <= day)
            .GroupBy(x => x.Day).Select(g => new { g.Key, Total = g.Sum(x => x.Value) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);

        var now = DateTime.UtcNow;
        var consultations = await db.ConsultationBookings.Where(x => x.MemberId == owner && x.Slot.StartsAt > now &&
                (x.Status == BookingStatus.Pending || x.Status == BookingStatus.Confirmed))
            .OrderBy(x => x.Slot.StartsAt).Take(3)
            .Select(x => new UpcomingConsultation(x.Id, x.Slot.Trainer.FirstName + " " + x.Slot.Trainer.LastName, x.Slot.StartsAt, x.Status))
            .ToListAsync(ct);

        return new(today.Calories, today.WaterMl, today.LatestWeight,
            today.LatestWeight is { } latest && start is not null && start.Id != latest.Id ? latest.Value - start.Value : null,
            Enumerable.Range(0, 7).Select(week.AddDays).Select(x => new DayValue(x, water.GetValueOrDefault(x))).ToList(), consultations);
    }
}
