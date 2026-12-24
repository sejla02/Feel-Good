using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public static class AccountRoles
{
    public const string Admin = "Admin";
    public const string Member = "Member";
    public const string Trainer = "Trainer";
}

public sealed record LoginInput([Required, StringLength(254)] string Username,
    [Required, StringLength(128)] string Password);

public sealed record RegisterInput(
    [Required, RegularExpression("^[a-zA-Z0-9_.-]{3,32}$")] string Username,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80)] string FirstName,
    [Required, StringLength(80)] string LastName,
    [Required, StringLength(128, MinimumLength = 12)] string Password,
    DateOnly BirthDate,
    [EnumDataType(typeof(FitnessGoal))] FitnessGoal? Goal = null,
    [EnumDataType(typeof(Sex))] Sex? Sex = null,
    [Range(50.0, 250.0)] decimal? HeightCm = null,
    [Range(10.0, 500.0)] decimal? WeightKg = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (WeightKg is not null && HeightCm is null)
            yield return new("Unesite visinu uz težinu.", [nameof(HeightCm)]);
    }
}

public sealed record ProfileInput([Required, StringLength(80)] string FirstName,
    [Required, StringLength(80)] string LastName, DateOnly? BirthDate,
    [EnumDataType(typeof(FitnessGoal))] FitnessGoal? Goal = null,
    [EnumDataType(typeof(Sex))] Sex? Sex = null,
    [Range(50.0, 250.0)] decimal? HeightCm = null);

public sealed record ActivationInput(bool Active);

public sealed record AccountDto(string Id, string Username, string Email,
    string FirstName, string LastName, DateOnly? BirthDate, string Role, bool Active,
    FitnessGoal? Goal, Sex? Sex, decimal? HeightCm, TrainerSpecialty? Specialty,
    DateTime CreatedAt, DateTime? LastActiveAt)
{
    public static AccountDto From(Account x) =>
        new(x.Id, x.Username, x.Email, x.FirstName, x.LastName, x.BirthDate, x.Role, x.Active,
            x.Goal, x.Sex, x.HeightCm, x.Specialty, x.CreatedAt, x.LastActiveAt);
}
