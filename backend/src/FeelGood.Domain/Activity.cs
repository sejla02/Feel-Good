namespace FeelGood.Domain;

public enum EnrollmentStatus { Active = 1, Completed, Cancelled }

/// <summary>A member following one workout or one nutrition plan.</summary>
public sealed class Enrollment
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    public int? WorkoutId { get; init; }
    public Workout? Workout { get; init; }
    public int? NutritionPlanId { get; init; }
    public NutritionPlan? NutritionPlan { get; init; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public DateTime StartedAt { get; init; }
    public DateTime? EndedAt { get; set; }
}

/// <summary>A finished workout. Keeps its own values, so later changes of the workout do not alter history.</summary>
public sealed class WorkoutLog
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    public int? WorkoutId { get; init; }
    public required string Name { get; init; }
    public int TypeId { get; init; }
    public WorkoutType Type { get; init; } = null!;
    public DateOnly Day { get; init; }
    public int DurationMinutes { get; init; }
    public int? Calories { get; init; }
    public DateTime CreatedAt { get; init; }
}
