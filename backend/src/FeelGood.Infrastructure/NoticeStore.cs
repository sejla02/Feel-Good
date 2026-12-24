using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed record NoticeDto(int Id, NoticeKind Kind, string Title, string Body, DateTime At, DateTime? ReadAt);

public sealed class NoticeStore(FeelGoodDb db)
{
    public async Task<Page<NoticeDto>> List(string owner, bool unreadOnly, NoticeKind? kind, int page, int size, CancellationToken ct)
    {
        var query = db.MemberNotices.AsNoTracking().Where(n => n.OwnerId == owner);
        if (unreadOnly) query = query.Where(n => n.ReadAt == null);
        if (kind is { } value) query = query.Where(n => n.Kind == value);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(n => n.At).ThenByDescending(n => n.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(n => new NoticeDto(n.Id, n.Kind, n.Title, n.Body, n.At, n.ReadAt)).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public Task ReadAll(string owner, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.MemberNotices.Where(n => n.OwnerId == owner && n.ReadAt == null)
            .ExecuteUpdateAsync(n => n.SetProperty(x => x.ReadAt, now), ct);
    }

    public async Task<bool> Read(string owner, int id, CancellationToken ct)
    {
        var notice = await db.MemberNotices.FirstOrDefaultAsync(n => n.Id == id && n.OwnerId == owner, ct);
        if (notice is null) return false;
        if (notice.ReadAt is null)
        {
            notice.ReadAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return true;
    }
}
