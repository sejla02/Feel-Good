using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record MealDto(string Name, int Calories, decimal ProteinG, decimal CarbsG, decimal FatG);
public sealed record MealInput(
    [Required, StringLength(120)] string Name,
    [Range(0, 5000)] int Calories,
    [Range(0.0, 500.0)] decimal ProteinG,
    [Range(0.0, 500.0)] decimal CarbsG,
    [Range(0.0, 500.0)] decimal FatG);
public sealed record NutritionPlanDto(int Id, string Name, string Description, int DurationDays, int DailyCalories,
    string MealSchedule, DietType DietType, FitnessGoal? Goal, bool Premium, bool Published, DateTime CreatedAt,
    int Enrolled, double? Rating,
    IReadOnlyList<MealDto> Meals)
{
    /// <summary>Premium content shown to a member without a membership; the details are left out.</summary>
    public bool Locked { get; init; }
    public NutritionPlanDto Lock() => this with { Description = "", MealSchedule = "", Meals = [], Locked = true };
}
/// <param name="Meals">Replaces all meals of the plan; when omitted, existing meals stay unchanged.</param>
public sealed record NutritionPlanInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(4000)] string Description,
    [Range(1, 365)] int DurationDays,
    [Range(1, 10000)] int DailyCalories,
    [Required, StringLength(4000)] string MealSchedule,
    bool Published,
    [EnumDataType(typeof(DietType))] DietType DietType = DietType.Other,
    [EnumDataType(typeof(FitnessGoal))] FitnessGoal? Goal = null,
    bool Premium = false,
    [MaxLength(12)] IReadOnlyList<MealInput>? Meals = null);
public sealed record NutritionPlanFilter(string? Search = null, DietType? DietType = null, FitnessGoal? Goal = null);

public interface INutritionPlans
{
    Task<Page<NutritionPlanDto>> List(NutritionPlanFilter filter, int page, int size, bool includeDrafts, CancellationToken ct);
    Task<NutritionPlanDto?> Get(int id, bool includeDrafts, CancellationToken ct);
    Task<NutritionPlanDto> Create(NutritionPlanInput input, CancellationToken ct);
    Task<bool> Update(int id, NutritionPlanInput input, CancellationToken ct);
    Task<bool> SetPublished(int id, bool published, CancellationToken ct);
    Task<bool> Delete(int id, CancellationToken ct);
}
