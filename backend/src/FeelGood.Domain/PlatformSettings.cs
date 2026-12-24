namespace FeelGood.Domain;

/// <summary>The single row of settings that administrators can change.</summary>
public sealed class PlatformSettings
{
    public const int OnlyId = 1;

    public int Id { get; init; } = OnlyId;
    public bool PremiumSales { get; set; }
    public bool ConsultationNotices { get; set; }
    public bool PaymentNotices { get; set; }
    public bool ContentNotices { get; set; }
    public bool RecommendationsEnabled { get; set; }
    /// <summary>How many workouts, and how many nutrition plans, a member gets.</summary>
    public int RecommendationsPerKind { get; set; }
    public decimal InterestWeight { get; set; }
    public decimal GoalWeight { get; set; }
    public decimal ActivityWeight { get; set; }
    public decimal RatingWeight { get; set; }
    public decimal BmiWeight { get; set; }
    public decimal LevelWeight { get; set; }
    public decimal PopularityWeight { get; set; }
    public DateTime UpdatedAt { get; set; }
}
