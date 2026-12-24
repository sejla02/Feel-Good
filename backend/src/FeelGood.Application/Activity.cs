using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record EnrollInput([EnumDataType(typeof(CatalogKind))] CatalogKind Kind, [Range(1, int.MaxValue)] int ContentId);
public sealed record EnrollmentStatusInput(EnrollmentStatus Status) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Status is not (EnrollmentStatus.Completed or EnrollmentStatus.Cancelled))
            yield return new("Program se može završiti ili prekinuti.", [nameof(Status)]);
    }
}
public sealed record EnrollmentDto(int Id, CatalogKind Kind, int ContentId, string Name,
    EnrollmentStatus Status, DateTime StartedAt, DateTime? EndedAt);

/// <param name="WorkoutId">When set, the name and type are copied from that workout.</param>
public sealed record WorkoutLogInput(int? WorkoutId, [StringLength(120)] string? Name,
    [EnumDataType(typeof(WorkoutType))] WorkoutType? Type, DateOnly Day,
    [Range(1, 1440)] int DurationMinutes, [Range(1, 5000)] int? Calories) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Day < new DateOnly(1900, 1, 1) || Day > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
            yield return new("Unesite datum do današnjeg dana.", [nameof(Day)]);
        if (WorkoutId is null && string.IsNullOrWhiteSpace(Name))
            yield return new("Unesite naziv aktivnosti.", [nameof(Name)]);
    }
}
public sealed record WorkoutLogDto(int Id, int? WorkoutId, string Name, WorkoutType Type, DateOnly Day,
    int DurationMinutes, int? Calories);

public sealed record DayActivity(DateOnly Day, int Minutes, int Calories);
public sealed record ActivitySummary(int MonthWorkouts, int MonthMinutes, int MonthCalories, IReadOnlyList<DayActivity> Week);

public enum EnrollmentResult { Done, NotFound, Conflict, PremiumRequired }

public interface IActivity
{
    Task<ActivitySummary> Summary(string owner, DateOnly day, CancellationToken ct);
    Task<Page<EnrollmentDto>> Enrollments(string owner, bool? active, CatalogKind? kind, int? contentId, int page, int size, CancellationToken ct);
    Task<(EnrollmentResult Result, int Id)> Enroll(string owner, EnrollInput input, CancellationToken ct);
    Task<EnrollmentResult> End(string owner, int id, EnrollmentStatus status, CancellationToken ct);
    Task<Page<WorkoutLogDto>> Logs(string owner, int page, int size, CancellationToken ct);
    Task<WorkoutLogDto?> AddLog(string owner, WorkoutLogInput input, CancellationToken ct);
    Task<bool> DeleteLog(string owner, int id, CancellationToken ct);
}
