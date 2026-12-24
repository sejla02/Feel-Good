using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record WorkoutDto(int Id, string Name, string Description, int DurationMinutes,
    WorkoutType Type, WorkoutDifficulty Difficulty, FitnessGoal? Goal, int? Calories,
    bool Premium, bool Published, DateTime CreatedAt, int Enrolled, double? Rating)
{
    /// <summary>Premium content shown to a member without a membership; the details are left out.</summary>
    public bool Locked { get; init; }
    public WorkoutDto Lock() => this with { Description = "", Calories = null, Locked = true };
}
public sealed record WorkoutInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(4000)] string Description,
    [Range(1, 1440)] int DurationMinutes,
    bool Published,
    [EnumDataType(typeof(WorkoutType))] WorkoutType Type = WorkoutType.Other,
    [EnumDataType(typeof(WorkoutDifficulty))] WorkoutDifficulty Difficulty = WorkoutDifficulty.Beginner,
    [EnumDataType(typeof(FitnessGoal))] FitnessGoal? Goal = null,
    [Range(1, 5000)] int? Calories = null,
    bool Premium = false);
public sealed record WorkoutFilter(string? Search = null, WorkoutType? Type = null,
    WorkoutDifficulty? Difficulty = null, FitnessGoal? Goal = null);
public sealed record PublishInput(bool Published);
public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int Number, int Size);

public interface IWorkouts
{
    Task<Page<WorkoutDto>> List(WorkoutFilter filter, int page, int size, bool includeDrafts, CancellationToken ct);
    Task<WorkoutDto?> Get(int id, bool includeDrafts, CancellationToken ct);
    Task<WorkoutDto> Create(WorkoutInput input, CancellationToken ct);
    Task<bool> Update(int id, WorkoutInput input, CancellationToken ct);
    Task<bool> SetPublished(int id, bool published, CancellationToken ct);
    Task<bool> Delete(int id, CancellationToken ct);
}
