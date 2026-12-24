using System.Data;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Infrastructure;

public sealed class ConsultationStore(FeelGoodDb db)
{
    public async Task<IReadOnlyList<TrainerOption>> Trainers(string? owner, CancellationToken ct) => await db.Accounts
        .Where(a => a.Active && a.Role == AccountRoles.Trainer && (owner == null || a.Id == owner)).OrderBy(a => a.FirstName)
        .Take(100).Select(a => new TrainerOption(a.Id, a.FirstName + " " + a.LastName)).ToListAsync(ct);

    public async Task<Page<SlotDto>> Slots(string owner, string role, string? search, int page, int size, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var admin = role == AccountRoles.Admin;
        var query = db.ConsultationSlots.AsNoTracking()
            .Where(s => s.DeletedAt == null && s.StartsAt > now && s.Trainer.Active && !db.ConsultationBookings.Any(b =>
                b.SlotId == s.Id && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(s => (s.Trainer.FirstName + " " + s.Trainer.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(s => s.StartsAt).ThenBy(s => s.Id).Skip((page - 1) * size).Take(size)
            .Select(s => new SlotDto(s.Id, s.Trainer.FirstName + " " + s.Trainer.LastName, s.StartsAt, s.EndsAt,
                admin || s.TrainerId == owner))
            .ToListAsync(ct);
        return new(items, total, page, size);
    }

    public async Task<SlotDto> AddSlot(SlotInput input, CancellationToken ct) => await Atomic(async () =>
    {
        var (start, end) = Period(input.StartsAt, input.EndsAt);
        var trainer = await db.Accounts.FirstOrDefaultAsync(a =>
            a.Id == input.TrainerId && a.Role == AccountRoles.Trainer && a.Active, ct)
            ?? throw new ConsultationConflict("Odaberite aktivnog trenera.");
        await RequireFree(trainer.Id, null, start, end, ct);
        var slot = new ConsultationSlot { TrainerId = trainer.Id, StartsAt = start, EndsAt = end };
        db.Add(slot);
        await db.SaveChangesAsync(ct);
        return new SlotDto(slot.Id, trainer.FirstName + " " + trainer.LastName, start, end, true);
    }, ct);

    /// <summary>Moves a slot that nobody has booked.</summary>
    public Task<bool> MoveSlot(string owner, string role, int id, SlotTimeInput input, CancellationToken ct) => Atomic(async () =>
    {
        var (start, end) = Period(input.StartsAt, input.EndsAt);
        if (await OwnSlot(owner, role, id, ct) is not { } slot) return false;
        if (await db.ConsultationBookings.AnyAsync(b => b.SlotId == id, ct))
            throw new ConsultationConflict("Termin već ima rezervacije, pa se vrijeme ne može mijenjati. Dodajte novi termin.");
        await RequireFree(slot.TrainerId, id, start, end, ct);
        (slot.StartsAt, slot.EndsAt) = (start, end);
        await db.SaveChangesAsync(ct);
        return true;
    }, ct);

    public Task<bool> DeleteSlot(string owner, string role, int id, CancellationToken ct) => Atomic(async () =>
    {
        if (await OwnSlot(owner, role, id, ct) is not { } slot) return false;
        if (await db.ConsultationBookings.AnyAsync(b => b.SlotId == id &&
                (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed), ct))
            throw new ConsultationConflict("Termin je rezervisan. Prvo otkažite rezervaciju.");
        slot.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }, ct);

    private Task<ConsultationSlot?> OwnSlot(string owner, string role, int id, CancellationToken ct) =>
        db.ConsultationSlots.SingleOrDefaultAsync(s => s.Id == id && s.DeletedAt == null &&
            (role == AccountRoles.Admin || s.TrainerId == owner), ct);

    private static (DateTime Start, DateTime End) Period(DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        var (start, end) = (startsAt.UtcDateTime, endsAt.UtcDateTime);
        if (start <= DateTime.UtcNow || end <= start || end - start > TimeSpan.FromHours(4))
            throw new ConsultationConflict("Odaberite budući termin koji traje najviše četiri sata.");
        return (start, end);
    }

    private async Task RequireFree(string trainer, int? except, DateTime start, DateTime end, CancellationToken ct)
    {
        if (await db.ConsultationSlots.AnyAsync(s => s.TrainerId == trainer && s.DeletedAt == null && s.Id != except &&
                s.StartsAt < end && start < s.EndsAt, ct))
            throw new ConsultationConflict("Termin se preklapa s postojećim terminom trenera.");
    }

    /// <summary>
    /// Cancels the future bookings of an account that is being deleted and removes its free slots.
    /// Runs in the caller's transaction and leaves saving to it.
    /// </summary>
    public async Task CloseAll(string account, string actor, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var open = await db.ConsultationBookings.Include(b => b.Slot).Where(b => b.Slot.StartsAt > now &&
            (b.MemberId == account || b.Slot.TrainerId == account) &&
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)).ToListAsync(ct);
        foreach (var booking in open)
        {
            booking.Status = BookingStatus.Cancelled;
            booking.Changes.Add(new BookingChange { ActorId = actor, Status = BookingStatus.Cancelled, At = now, Reason = "Račun je obrisan." });
            if (booking.MemberId != account)
                await AddNotice(booking.MemberId, "Status konsultacije", "Rezervacija je otkazana jer trener više nije dostupan.", booking.Slot.StartsAt, ct);
            else
                await AddNotice(booking.Slot.TrainerId, "Status konsultacije", "Rezervacija je otkazana jer član više nema račun.", booking.Slot.StartsAt, ct);
        }
        foreach (var slot in await db.ConsultationSlots.Where(s => s.TrainerId == account && s.DeletedAt == null && s.StartsAt > now).ToListAsync(ct))
            slot.DeletedAt = now;
    }

    public async Task<int> Book(string owner, int slotId, CancellationToken ct) => await Atomic(async () =>
    {
        var slot = await db.ConsultationSlots.Include(s => s.Trainer).SingleOrDefaultAsync(s => s.Id == slotId, ct);
        if (slot is null || slot.DeletedAt is not null || !slot.Trainer.Active || slot.StartsAt <= DateTime.UtcNow)
            throw new ConsultationConflict("Termin više nije dostupan.");
        if (await db.ConsultationBookings.AnyAsync(b =>
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed) &&
            (b.SlotId == slotId || (b.MemberId == owner && b.Slot.StartsAt < slot.EndsAt && slot.StartsAt < b.Slot.EndsAt)), ct))
            throw new ConsultationConflict("Termin je zauzet ili se preklapa s vašom rezervacijom.");

        var booking = new ConsultationBooking { SlotId = slotId, MemberId = owner };
        booking.Changes.Add(new BookingChange { ActorId = owner, Status = BookingStatus.Pending, At = DateTime.UtcNow });
        db.Add(booking);
        await AddNotice(owner, "Zahtjev za konsultaciju", "Rezervacija je na čekanju.", slot.StartsAt, ct);
        await AddNotice(slot.TrainerId, "Novi zahtjev za konsultaciju", "Član čeka vašu potvrdu.", slot.StartsAt, ct);
        await db.SaveChangesAsync(ct);
        return booking.Id;
    }, ct);

    private IQueryable<ConsultationBooking> Visible(string owner, string role) => role switch
    {
        AccountRoles.Admin => db.ConsultationBookings,
        AccountRoles.Trainer => db.ConsultationBookings.Where(b => b.Slot.TrainerId == owner),
        _ => db.ConsultationBookings.Where(b => b.MemberId == owner)
    };

    public async Task<Page<BookingDto>> Bookings(string owner, string role, BookingStatus? status,
        DateOnly? day, string? search, int page, int size, CancellationToken ct)
    {
        var query = Visible(owner, role).AsNoTracking();
        if (status is not null) query = query.Where(b => b.Status == status);
        if (day is { } date)
        {
            var start = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var end = start.AddDays(1);
            query = query.Where(b => b.Slot.StartsAt >= start && b.Slot.StartsAt < end);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(b => (b.Slot.Trainer.FirstName + " " + b.Slot.Trainer.LastName).ToLower().Contains(term)
                || (b.Member.FirstName + " " + b.Member.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var result = await query.OrderByDescending(b => b.Slot.StartsAt).ThenByDescending(b => b.Id)
            .Skip((page - 1) * size).Take(size).Select(b => new BookingDto(b.Id, b.Member.FirstName + " " + b.Member.LastName,
                new SlotDto(b.SlotId, b.Slot.Trainer.FirstName + " " + b.Slot.Trainer.LastName, b.Slot.StartsAt, b.Slot.EndsAt, false),
                b.Status, b.Changes.OrderByDescending(c => c.Id).Select(c => c.Reason).FirstOrDefault())).ToListAsync(ct);
        return new(result, total, page, size);
    }

    public async Task<bool> Transition(string owner, string role, int id, TransitionInput input, CancellationToken ct) =>
        await Atomic(async () =>
        {
            var booking = await Visible(owner, role).Include(b => b.Slot).SingleOrDefaultAsync(b => b.Id == id, ct);
            if (booking is null) return false;
            var staff = role is AccountRoles.Admin or AccountRoles.Trainer;
            var now = DateTime.UtcNow;
            var permitted = (booking.Status, input.Status) switch
            {
                (BookingStatus.Pending, BookingStatus.Confirmed) => staff && booking.Slot.StartsAt > now,
                (BookingStatus.Pending, BookingStatus.Rejected) => staff && !string.IsNullOrWhiteSpace(input.Reason),
                (BookingStatus.Pending or BookingStatus.Confirmed, BookingStatus.Cancelled) => staff || booking.Slot.StartsAt > now,
                (BookingStatus.Confirmed, BookingStatus.Completed) => staff && booking.Slot.EndsAt <= now,
                _ => false
            };
            if (!permitted) throw new ConsultationConflict("Promjena statusa nije dozvoljena. Za odbijanje unesite razlog.");
            booking.Status = input.Status;
            var message = input.Status switch
            {
                BookingStatus.Confirmed => "Rezervacija je potvrđena.",
                BookingStatus.Rejected => "Rezervacija je odbijena. Razlog: " + input.Reason!.Trim(),
                BookingStatus.Cancelled => "Rezervacija je otkazana.",
                BookingStatus.Completed => "Konsultacija je završena.",
                _ => throw new InvalidOperationException("Unexpected consultation status.")
            };
            await AddNotice(booking.MemberId, "Status konsultacije", message, booking.Slot.StartsAt, ct);
            if (role == AccountRoles.Member)
                await AddNotice(booking.Slot.TrainerId, "Status konsultacije", "Član je otkazao rezervaciju.", booking.Slot.StartsAt, ct);
            booking.Changes.Add(new BookingChange { ActorId = owner, Status = input.Status, At = now, Reason = input.Reason?.Trim() });
            await db.SaveChangesAsync(ct);
            return true;
        }, ct);

    private async Task AddNotice(string owner, string title, string message, DateTime slot, CancellationToken ct)
    {
        if (!await db.PlatformSettings.Select(x => x.ConsultationNotices).SingleAsync(ct)) return;
        db.MemberNotices.Add(new MemberNotice
        {
            OwnerId = owner, Kind = NoticeKind.Consultation, Title = title, Body = $"{message} Termin: {slot:yyyy-MM-dd HH:mm} UTC.",
            At = DateTime.UtcNow
        });
    }

    private async Task<T> Atomic<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await operation();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (Exception ex) when (IsReservationConflict(ex))
        {
            throw new ConsultationConflict("Podaci o terminu su se promijenili. Osvježite listu i pokušajte ponovo.");
        }
    }
    private static bool IsReservationConflict(Exception error)
    {
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
            if (cause is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation })
                return true;
        return false;
    }
}
