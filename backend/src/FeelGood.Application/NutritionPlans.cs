using System.ComponentModel.DataAnnotations;

namespace FeelGood.Application;

public sealed record NutritionPlanDto(int Id, string Name, string Description, int DurationDays, int DailyCalories, string MealSchedule, bool Published);
public sealed record NutritionPlanInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(4000)] string Description,
    [Range(1, 365)] int DurationDays,
    [Range(1, 10000)] int DailyCalories,
    [Required, StringLength(4000)] string MealSchedule,
    bool Published);

public interface INutritionPlans
{
    Task<Page<NutritionPlanDto>> List(string? search, int page, int size, bool includeDrafts, CancellationToken ct);
    Task<NutritionPlanDto?> Get(int id, bool includeDrafts, CancellationToken ct);
    Task<NutritionPlanDto> Create(NutritionPlanInput input, CancellationToken ct);
    Task<bool> Update(int id, NutritionPlanInput input, CancellationToken ct);
    Task<bool> Archive(int id, CancellationToken ct);
}
