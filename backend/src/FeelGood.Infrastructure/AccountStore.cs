using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Infrastructure;

public sealed class AccountStore(FeelGoodDb db)
{
    public Task<Account?> Find(string id, CancellationToken ct) =>
        db.Accounts.SingleOrDefaultAsync(a => a.Id == id && a.DeletedAt == null, ct);

    public Task<Account?> FindLogin(string login, CancellationToken ct)
    {
        var normalized = login.Trim().ToLowerInvariant();
        return db.Accounts.SingleOrDefaultAsync(a => a.Username == normalized || a.Email == normalized, ct);
    }

    public async Task<bool> Add(Account account, ProgressEntry? firstWeight, CancellationToken ct)
    {
        db.Accounts.Add(account);
        if (firstWeight is not null) db.ProgressEntries.Add(firstWeight);
        return await TrySave(ct);
    }

    /// <returns>False when the username or email belongs to another account.</returns>
    public async Task<bool> TrySave(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task Save(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<AccountPhoto?> Photo(string owner, CancellationToken ct) =>
        db.AccountPhotos.AsNoTracking().SingleOrDefaultAsync(p => p.AccountId == owner, ct);

    public Task SavePhoto(string owner, string contentType, byte[] content, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AccountPhotos" ("AccountId", "ContentType", "Content", "UpdatedAt")
            VALUES ({owner}, {contentType}, {content}, {DateTime.UtcNow})
            ON CONFLICT ("AccountId") DO UPDATE SET "ContentType"=EXCLUDED."ContentType",
                "Content"=EXCLUDED."Content", "UpdatedAt"=EXCLUDED."UpdatedAt"
            """, ct);

    public async Task<bool> DeletePhoto(string owner, CancellationToken ct) =>
        await db.AccountPhotos.Where(p => p.AccountId == owner).ExecuteDeleteAsync(ct) > 0;

    public async Task<Page<AccountDto>> List(string? search, int page, int size, CancellationToken ct)
    {
        var query = db.Accounts.AsNoTracking().Where(a => a.DeletedAt == null);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(a => a.Username.Contains(term) || a.Email.Contains(term) ||
                (a.FirstName + " " + a.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(a => a.Username).Skip((page - 1) * size).Take(size)
            .Select(a => new AccountDto(a.Id, a.Username, a.Email, a.FirstName, a.LastName, a.BirthDate, a.Role, a.Active,
                a.Goal, a.Sex, a.HeightCm, a.Specialty, a.CreatedAt, a.LastActiveAt))
            .ToListAsync(ct);
        return new(items, total, page, size);
    }
}
