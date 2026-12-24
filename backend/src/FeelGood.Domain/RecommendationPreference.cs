namespace FeelGood.Domain;

public sealed class RecommendationPreference
{
    public required string AccountId { get; init; }
    public required string Interests { get; set; }
}

public enum CatalogKind { Workout = 1, Nutrition = 2 }

public sealed class ContentRating
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    public int? WorkoutId { get; init; }
    public int? NutritionPlanId { get; init; }
    public short Score { get; set; }
}
