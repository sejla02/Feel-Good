using System.ComponentModel.DataAnnotations;

namespace FeelGood.Application;

public sealed record WorkoutDto(int Id, string Name, string Description, int DurationMinutes, bool Published);
public sealed record WorkoutInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(4000)] string Description,
    [Range(1, 1440)] int DurationMinutes,
    bool Published);
public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int Number, int Size);

public interface IWorkouts
{
    Task<Page<WorkoutDto>> List(string? search, int page, int size, bool includeDrafts, CancellationToken ct);
    Task<WorkoutDto?> Get(int id, bool includeDrafts, CancellationToken ct);
    Task<WorkoutDto> Create(WorkoutInput input, CancellationToken ct);
    Task<bool> Update(int id, WorkoutInput input, CancellationToken ct);
    Task<bool> Archive(int id, CancellationToken ct);
}
