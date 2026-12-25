namespace FeelGood.Domain;

public enum NoticeKind { Consultation = 1, Payment, Content }

public sealed class MemberNotice
{
    public int Id { get; set; }
    public required string OwnerId { get; init; }
    public NoticeKind Kind { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    /// <summary>The published content that the notice is about.</summary>
    public int? WorkoutId { get; init; }
    public int? NutritionPlanId { get; init; }
    public DateTime At { get; init; }
    public DateTime? ReadAt { get; set; }
}
