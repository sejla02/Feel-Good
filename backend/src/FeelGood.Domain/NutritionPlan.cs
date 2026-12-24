namespace FeelGood.Domain;

public sealed class NutritionPlan
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public int DurationDays { get; set; }
    public int DailyCalories { get; set; }
    public required string MealSchedule { get; set; }
    public bool Published { get; set; }
}
