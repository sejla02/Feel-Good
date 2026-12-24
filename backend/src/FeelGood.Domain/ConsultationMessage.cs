namespace FeelGood.Domain;

public sealed class ConsultationMessage
{
    public int Id { get; set; }
    public int BookingId { get; init; }
    public ConsultationBooking Booking { get; init; } = null!;
    public required string SenderId { get; init; }
    public required string Body { get; init; }
    public DateTime SentAt { get; init; }
}
