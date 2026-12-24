namespace FeelGood.Domain;

public enum BookingStatus { Pending = 1, Confirmed, Rejected, Cancelled, Completed }

public sealed class ConsultationSlot
{
    public int Id { get; set; }
    public required string TrainerId { get; init; }
    public Account Trainer { get; init; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class ConsultationBooking
{
    public int Id { get; set; }
    public int SlotId { get; init; }
    public ConsultationSlot Slot { get; init; } = null!;
    public required string MemberId { get; init; }
    public Account Member { get; init; } = null!;
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public List<BookingChange> Changes { get; init; } = [];
}

public sealed class BookingChange
{
    public int Id { get; set; }
    public int ConsultationBookingId { get; set; }
    public required string ActorId { get; init; }
    public BookingStatus Status { get; init; }
    public DateTime At { get; init; }
    public string? Reason { get; init; }
}
