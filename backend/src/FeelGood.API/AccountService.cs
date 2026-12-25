using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace FeelGood.API;

/// <summary>Signing in, registration and the rules for changing accounts.</summary>
public sealed class AccountService(AccountStore accounts, IPasswordHasher<Account> hasher, AccountSessions sessions, LoginLimiter limiter)
{
    /// <returns>Null when the username or password is wrong.</returns>
    public async Task<SessionResult?> Login(LoginInput input, string? address, CancellationToken ct)
    {
        var account = await accounts.FindLogin(input.Username, ct);
        // The account id joins attempts made with the username and with the email.
        var client = $"{address}|{account?.Id ?? input.Username.Trim().ToLowerInvariant()}";
        limiter.Enter(client, "Previše neuspjelih prijava.");
        if (account is null || !account.Active || string.IsNullOrEmpty(account.PasswordHash) ||
            hasher.VerifyHashedPassword(account, account.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
            return null;
        limiter.Succeeded(client);
        return await sessions.Issue(account, ct);
    }

    public async Task<AccountDto> Register(RegisterInput input, CancellationToken ct)
    {
        CheckBirthDate(input.BirthDate);
        await accounts.RequireChoices(input.GoalId, null, ct);
        var account = NewAccount(input.Username, input.Email, input.FirstName, input.LastName, AccountRoles.Member, input.Password);
        (account.BirthDate, account.GoalId, account.Sex, account.HeightCm) = (input.BirthDate, input.GoalId, input.Sex, input.HeightCm);
        var firstWeight = input.WeightKg is { } weight ? new ProgressEntry
        {
            OwnerId = account.Id, Day = DateOnly.FromDateTime(DateTime.UtcNow), Metric = ProgressMetric.Weight,
            Value = weight, HeightCm = input.HeightCm
        } : null;
        await accounts.Add(account, firstWeight, ct);
        return AccountDto.From(account);
    }

    public async Task UpdateProfile(string id, ProfileInput input, CancellationToken ct)
    {
        if (input.BirthDate is { } birthDate) CheckBirthDate(birthDate);
        var account = await Find(id, ct);
        await accounts.RequireChoices(input.GoalId, null, ct);
        (account.FirstName, account.LastName) = (input.FirstName.Trim(), input.LastName.Trim());
        (account.BirthDate, account.GoalId, account.Sex, account.HeightCm) = (input.BirthDate, input.GoalId, input.Sex, input.HeightCm);
        await accounts.Save(ct);
    }

    public async Task<AccountDto> Add(NewAccountInput input, CancellationToken ct)
    {
        await accounts.RequireChoices(null, input.SpecialtyId, ct);
        var account = NewAccount(input.Username, input.Email, input.FirstName, input.LastName, input.Role, input.Password);
        if (input.Role == AccountRoles.Trainer) account.SpecialtyId = input.SpecialtyId;
        await accounts.Add(account, null, ct);
        return AccountDto.From(account);
    }

    public async Task Edit(string id, EditAccountInput input, CancellationToken ct)
    {
        var account = await FindEditable(id, ct);
        await accounts.RequireChoices(null, input.SpecialtyId, ct);
        account.Email = input.Email.Trim().ToLowerInvariant();
        (account.FirstName, account.LastName) = (input.FirstName.Trim(), input.LastName.Trim());
        if (account.Role == AccountRoles.Trainer) account.SpecialtyId = input.SpecialtyId;
        await accounts.Save(ct);
    }

    public async Task SetActive(string id, bool active, CancellationToken ct)
    {
        var account = await FindEditable(id, ct);
        account.Active = active;
        await accounts.Save(ct);
        if (!active) await sessions.EndAll(id, ct);
    }

    private async Task<Account> Find(string id, CancellationToken ct) =>
        await accounts.Find(id, ct) ?? throw new NotFoundException("Korisnik više ne postoji.");

    private async Task<Account> FindEditable(string id, CancellationToken ct)
    {
        var account = await Find(id, ct);
        return account.Role == AccountRoles.Admin ? throw new InvalidInputException("Administratorski račun je zaštićen.") : account;
    }

    private Account NewAccount(string username, string email, string firstName, string lastName, string role, string password)
    {
        var account = new Account
        {
            Id = Guid.NewGuid().ToString("N"), Username = username.ToLowerInvariant(), Email = email.Trim().ToLowerInvariant(),
            FirstName = firstName.Trim(), LastName = lastName.Trim(), Role = role, PasswordHash = "", CreatedAt = DateTime.UtcNow
        };
        account.PasswordHash = hasher.HashPassword(account, password);
        return account;
    }

    private static void CheckBirthDate(DateOnly value)
    {
        if (value < new DateOnly(1900, 1, 1) || value > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new InvalidInputException("Unesite ispravan datum rođenja.");
    }
}
