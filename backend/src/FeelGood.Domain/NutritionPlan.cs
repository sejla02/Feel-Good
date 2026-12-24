namespace FeelGood.Domain;

public enum DietType { Balanced = 1, Mediterranean, Vegetarian, Vegan, Keto, HighProtein, Other }

public sealed class NutritionPlan
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public int DurationDays { get; set; }
    public int DailyCalories { get; set; }
    public required string MealSchedule { get; set; }
    public DietType DietType { get; set; }
    public FitnessGoal? Goal { get; set; }
    public bool Premium { get; set; }
    public bool Published { get; set; }
    public DateTime CreatedAt { get; init; }
    /// <summary>When members were told about it, so publishing again does not repeat the notice.</summary>
    public DateTime? AnnouncedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<NutritionMeal> Meals { get; } = [];
}

public sealed class NutritionMeal
{
    public int Id { get; set; }
    public int NutritionPlanId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public int Calories { get; set; }
    public decimal ProteinG { get; set; }
    public decimal CarbsG { get; set; }
    public decimal FatG { get; set; }
}
