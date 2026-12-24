using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class ProgressStore(FeelGoodDb db) : IProgress
{
    private static readonly Expression<Func<ProgressEntry, ProgressDto>> Project =
        entry => new(entry.Id, entry.Day, entry.Metric, entry.Value, entry.HeightCm);

    private IQueryable<ProgressEntry> Entries(string owner) =>
        db.ProgressEntries.AsNoTracking().Where(entry => entry.OwnerId == owner);

    public async Task<DailyProgress> Summary(string owner, DateOnly day, CancellationToken ct)
    {
        var entries = Entries(owner);
        var totals = await entries.Where(entry => entry.Day == day &&
                (entry.Metric == ProgressMetric.Calories || entry.Metric == ProgressMetric.Water))
            .GroupBy(entry => entry.Metric)
            .Select(group => new { Metric = group.Key, Total = group.Sum(entry => entry.Value) })
            .ToDictionaryAsync(item => item.Metric, item => item.Total, ct);
        var weight = await entries.Where(entry => entry.Day <= day && entry.Metric == ProgressMetric.Weight)
            .OrderByDescending(entry => entry.Day).ThenByDescending(entry => entry.Id)
            .Select(Project).FirstOrDefaultAsync(ct);
        return new(totals.GetValueOrDefault(ProgressMetric.Calories), totals.GetValueOrDefault(ProgressMetric.Water), weight);
    }

    public async Task<Page<ProgressDto>> History(string owner, ProgressMetric? metric, int page, int size, CancellationToken ct)
    {
        var entries = Entries(owner);
        if (metric is not null) entries = entries.Where(entry => entry.Metric == metric);
        var total = await entries.CountAsync(ct);
        var items = await entries.OrderByDescending(entry => entry.Day).ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<ProgressDto> Add(string owner, ProgressInput input, CancellationToken ct)
    {
        var entry = new ProgressEntry
        {
            OwnerId = owner, Day = input.Day, Metric = input.Metric,
            Value = input.Value, HeightCm = input.HeightCm
        };
        db.ProgressEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        return new(entry.Id, entry.Day, entry.Metric, entry.Value, entry.HeightCm);
    }

    public async Task<bool> Delete(string owner, int id, CancellationToken ct) =>
        await Entries(owner).Where(entry => entry.Id == id).ExecuteDeleteAsync(ct) > 0;
}
