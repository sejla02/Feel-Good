using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record DayValue(DateOnly Day, decimal Value);
public sealed record UpcomingConsultation(int Id, string Trainer, DateTime StartsAt, BookingStatus Status);

/// <param name="WeightChange">Kilograms since the last weight before this month, or the first one in it. Null with fewer than two weights.</param>
/// <param name="Water">The last seven days, including days without a record.</param>
public sealed record HomeDto(decimal Calories, decimal WaterMl, ProgressDto? LatestWeight, decimal? WeightChange,
    IReadOnlyList<DayValue> Water, IReadOnlyList<UpcomingConsultation> Consultations);
