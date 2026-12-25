namespace FeelGood.Domain;

/// <summary>The picture of one workout or one nutrition plan.</summary>
public sealed class ContentImage
{
    public int Id { get; set; }
    public int? WorkoutId { get; init; }
    public int? NutritionPlanId { get; init; }
    public required string ContentType { get; set; }
    public required byte[] Content { get; set; }
    public DateTime UpdatedAt { get; set; }
}
