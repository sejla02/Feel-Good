namespace FeelGood.Domain;

public enum WorkoutType { Strength = 1, Cardio, Hiit, Mobility, Yoga, Other }

public enum WorkoutDifficulty { Beginner = 1, Intermediate, Advanced }

public sealed class Workout
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public int DurationMinutes { get; set; }
    public WorkoutType Type { get; set; }
    public WorkoutDifficulty Difficulty { get; set; }
    public FitnessGoal? Goal { get; set; }
    public int? Calories { get; set; }
    public bool Premium { get; set; }
    public bool Published { get; set; }
    public DateTime CreatedAt { get; init; }
    /// <summary>When members were told about it, so publishing again does not repeat the notice.</summary>
    public DateTime? AnnouncedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}
