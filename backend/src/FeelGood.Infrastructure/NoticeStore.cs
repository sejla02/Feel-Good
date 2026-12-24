using FeelGood.Application;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed record NoticeDto(int Id, string Title, string Body, DateTime At, DateTime? ReadAt);

public sealed class NoticeStore(FeelGoodDb db)
{
    public async Task<Page<NoticeDto>> List(string owner, bool unreadOnly, int page, int size, CancellationToken ct)
    {
        var query = db.MemberNotices.AsNoTracking().Where(n => n.OwnerId == owner);
        if (unreadOnly) query = query.Where(n => n.ReadAt == null);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(n => n.At).ThenByDescending(n => n.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(n => new NoticeDto(n.Id, n.Title, n.Body, n.At, n.ReadAt)).ToListAsync(ct);
        return new(items, total, page, size);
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
