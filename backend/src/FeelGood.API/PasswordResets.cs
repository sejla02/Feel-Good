using System.Security.Cryptography;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.API;

public sealed class PasswordResets(FeelGoodDb db, IPasswordHasher<Account> hasher, AccountSessions sessions)
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Validity = TimeSpan.FromMinutes(30);
    // Without 0/O and 1/I, which are easily confused.
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string NewCode() => RandomNumberGenerator.GetString(Letters, 8);
    private static string Normalize(string code) => code.Replace("-", "").Replace(" ", "").ToUpperInvariant();

    public async Task Request(Account account, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        db.OutboxMessages.Add(new OutboxMessage
        {
            Kind = OutboxKind.PasswordReset, AccountId = account.Id, CreatedAt = now,
            PasswordReset = new PasswordReset { AccountId = account.Id, CreatedAt = now, ExpiresAt = now + Validity }
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Only the newest code works, once, and only for a few attempts.</summary>
    public async Task<bool> Complete(Account account, string code, string newPassword, CancellationToken ct)
    {
        var reset = await db.PasswordResets.AsNoTracking().Where(x => x.AccountId == account.Id)
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        if (reset is not { CodeHash: { } hash, UsedAt: null } || reset.ExpiresAt <= DateTime.UtcNow) return false;
        // Counted before the check, so parallel guesses cannot pass the limit.
        var open = db.PasswordResets.Where(x => x.Id == reset.Id && x.UsedAt == null);
        if (await open.Where(x => x.Attempts < MaxAttempts).ExecuteUpdateAsync(x => x.SetProperty(r => r.Attempts, r => r.Attempts + 1), ct) == 0 ||
            hasher.VerifyHashedPassword(account, hash, Normalize(code)) == PasswordVerificationResult.Failed) return false;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        if (await open.ExecuteUpdateAsync(x => x.SetProperty(r => r.UsedAt, now), ct) == 0) return false;
        await Save(account, newPassword, ct);
        await sessions.EndAll(account.Id, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Changes the password and signs out every other session.</summary>
    public async Task<bool> Change(Account account, string current, string newPassword, string session, CancellationToken ct)
    {
        if (hasher.VerifyHashedPassword(account, account.PasswordHash, current) == PasswordVerificationResult.Failed) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Save(account, newPassword, ct);
        await sessions.EndOthers(account.Id, session, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task Save(Account account, string password, CancellationToken ct)
    {
        account.PasswordHash = hasher.HashPassword(account, password);
        db.OutboxMessages.Add(new OutboxMessage { Kind = OutboxKind.PasswordChanged, AccountId = account.Id, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
}
