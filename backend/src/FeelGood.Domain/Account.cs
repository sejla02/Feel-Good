namespace FeelGood.Domain;

public enum FitnessGoal { LoseWeight = 1, BuildMuscle, KeepFit, ImproveHealth }

public enum Sex { Female = 1, Male }

public enum TrainerSpecialty { Fitness = 1, Nutrition, Medical }

public sealed class Account
{
    public required string Id { get; init; }
    public required string Username { get; init; }
    public required string Email { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public required string Role { get; init; }
    public required string PasswordHash { get; set; }
    public bool Active { get; set; } = true;
    public FitnessGoal? Goal { get; set; }
    public Sex? Sex { get; set; }
    public decimal? HeightCm { get; set; }
    public TrainerSpecialty? Specialty { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime? LastActiveAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class AccountPhoto
{
    public required string AccountId { get; init; }
    public required string ContentType { get; set; }
    public required byte[] Content { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class AccountSession
{
    public required string Id { get; init; }
    public required string AccountId { get; init; }
    public Account Account { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public DateTime? EndedAt { get; set; }
}
