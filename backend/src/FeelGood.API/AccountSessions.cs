using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FeelGood.API;

public sealed record SessionResult(string Token, string Role, DateTime Expires);

public sealed class AccountSessions(SymmetricSecurityKey key, FeelGoodDb db)
{
    public const string Issuer = "FeelGood";
    private static readonly TimeSpan ActivityInterval = TimeSpan.FromMinutes(5);

    public async Task<SessionResult> Issue(Account account, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await db.AccountSessions.Where(s => s.AccountId == account.Id && s.ExpiresAt <= now).ExecuteDeleteAsync(ct);

        var expires = now.AddHours(1);
        var id = Guid.NewGuid().ToString("N");
        db.AccountSessions.Add(new AccountSession { Id = id, AccountId = account.Id, CreatedAt = now, ExpiresAt = expires });
        account.LastActiveAt = now;
        await db.SaveChangesAsync(ct);

        var token = new JwtSecurityToken(Issuer, Issuer,
            [new(JwtRegisteredClaimNames.Jti, id), new(ClaimTypes.NameIdentifier, account.Id), new(ClaimTypes.Role, account.Role)],
            now, expires, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), account.Role, expires);
    }

    public async Task<bool> IsActive(string? id, string? owner, CancellationToken ct)
    {
        if (id is null || owner is null) return false;
        var now = DateTime.UtcNow;
        var session = await db.AccountSessions
            .Where(s => s.Id == id && s.AccountId == owner && s.EndedAt == null && s.ExpiresAt > now && s.Account.Active)
            .Select(s => new { s.Account.LastActiveAt }).SingleOrDefaultAsync(ct);
        if (session is null) return false;

        // Avoid a write on every request.
        if (session.LastActiveAt is null || session.LastActiveAt < now - ActivityInterval)
            await db.Accounts.Where(a => a.Id == owner)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.LastActiveAt, now), ct);
        return true;
    }

    public Task End(string id, CancellationToken ct) => End(db.AccountSessions.Where(s => s.Id == id), ct);

    public Task EndAll(string owner, CancellationToken ct) => End(db.AccountSessions.Where(s => s.AccountId == owner), ct);

    public Task EndOthers(string owner, string current, CancellationToken ct) =>
        End(db.AccountSessions.Where(s => s.AccountId == owner && s.Id != current), ct);

    private static Task End(IQueryable<AccountSession> sessions, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return sessions.Where(s => s.EndedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, now), ct);
    }
}
