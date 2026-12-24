namespace FeelGood.Domain;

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
}
