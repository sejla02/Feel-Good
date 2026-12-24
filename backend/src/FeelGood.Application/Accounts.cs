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
    DateOnly BirthDate);

public sealed record ProfileInput([Required, StringLength(80)] string FirstName,
    [Required, StringLength(80)] string LastName, DateOnly? BirthDate);

public sealed record ActivationInput(bool Active);

public sealed record AccountDto(string Id, string Username, string Email,
    string FirstName, string LastName, DateOnly? BirthDate, string Role, bool Active)
{
    public static AccountDto From(Account x) =>
        new(x.Id, x.Username, x.Email, x.FirstName, x.LastName, x.BirthDate, x.Role, x.Active);
}
