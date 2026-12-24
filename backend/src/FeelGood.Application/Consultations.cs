using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record SlotInput([Required, StringLength(128)] string TrainerId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt);
public sealed record SlotTimeInput(DateTimeOffset StartsAt, DateTimeOffset EndsAt);
public sealed record BookingInput([Range(1, int.MaxValue)] int SlotId);
public sealed record TransitionInput(BookingStatus Status, [StringLength(500)] string? Reason);
public sealed record TrainerOption(string Id, string Name);
/// <param name="Editable">The signed-in user may change or delete this slot.</param>
public sealed record SlotDto(int Id, string Trainer, DateTime StartsAt, DateTime EndsAt, bool Editable);
public sealed record BookingEvent(BookingStatus Status, DateTime At, string Actor, string? Reason);
public sealed record BookingDto(int Id, string Member, SlotDto Slot, BookingStatus Status, string? Reason);
public sealed class ConsultationConflict(string message) : Exception(message);
