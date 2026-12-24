using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FeelGood.Domain;
using Microsoft.IdentityModel.Tokens;

namespace FeelGood.API;

public sealed record SessionResult(string Token, string Role, DateTime Expires);

public sealed class AccountSessions(SymmetricSecurityKey key)
{
    public const string Issuer = "FeelGood";
    private sealed record Session(string Account, DateTime Expires);
    private readonly ConcurrentDictionary<string, Session> sessions = new();

    public SessionResult Issue(Account account)
    {
        var now = DateTime.UtcNow;
        foreach (var pair in sessions)
            if (pair.Value.Expires <= now) sessions.TryRemove(pair.Key, out _);

        var expires = now.AddHours(1);
        var id = Guid.NewGuid().ToString("N");
        sessions[id] = new(account.Id, expires);
        var token = new JwtSecurityToken(Issuer, Issuer,
            [new(JwtRegisteredClaimNames.Jti, id), new(ClaimTypes.NameIdentifier, account.Id), new(ClaimTypes.Role, account.Role)],
            now, expires, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), account.Role, expires);
    }

    public bool IsActive(string? id, string? owner) =>
        id is not null && sessions.TryGetValue(id, out var session) &&
        session.Account == owner && session.Expires > DateTime.UtcNow;

    public void End(string id) => sessions.TryRemove(id, out _);

    public void EndAll(string owner)
    {
        foreach (var pair in sessions)
            if (pair.Value.Account == owner) sessions.TryRemove(pair.Key, out _);
    }
}
