namespace FeelGood.Domain;

public enum ProgressMetric { Calories = 1, Water = 2, Weight = 3, Waist = 4, Hips = 5, Chest = 6 }

public sealed class ProgressEntry
{
    public int Id { get; set; }
    public required string OwnerId { get; set; }
    public DateOnly Day { get; set; }
    public ProgressMetric Metric { get; set; }
    public decimal Value { get; set; }
    public decimal? HeightCm { get; set; }
}
