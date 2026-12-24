using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed record MessageDto(int Id, string Body, DateTime SentAt, bool Mine);

public sealed class MessageStore(FeelGoodDb db)
{
    private IQueryable<ConsultationBooking> Threads(string owner) => db.ConsultationBookings
        .Where(b => b.MemberId == owner || b.Slot.TrainerId == owner);

    public async Task<Page<MessageDto>?> List(string owner, int bookingId, int page, int size, CancellationToken ct)
    {
        if (!await Threads(owner).AnyAsync(b => b.Id == bookingId, ct)) return null;
        var query = db.ConsultationMessages.AsNoTracking().Where(m => m.BookingId == bookingId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.SentAt).ThenByDescending(m => m.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(m => new MessageDto(m.Id, m.Body, m.SentAt, m.SenderId == owner)).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<MessageDto?> Send(string owner, int bookingId, string body, CancellationToken ct)
    {
        var status = await Threads(owner).Where(b => b.Id == bookingId)
            .Select(b => (BookingStatus?)b.Status).SingleOrDefaultAsync(ct);
        if (status is null) return null;
        if (status is BookingStatus.Rejected or BookingStatus.Cancelled)
            throw new ConsultationConflict("Rezervacija je odbijena ili otkazana, pa slanje poruka više nije moguće.");
        var message = new ConsultationMessage { BookingId = bookingId, SenderId = owner, Body = body.Trim(), SentAt = DateTime.UtcNow };
        db.ConsultationMessages.Add(message);
        await db.SaveChangesAsync(ct);
        return new(message.Id, message.Body, message.SentAt, true);
    }
}
