using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Infrastructure;

public sealed class AccountStore(FeelGoodDb db)
{
    public Task<Account?> Find(string id, CancellationToken ct) =>
        db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct);

    public Task<Account?> FindLogin(string login, CancellationToken ct)
    {
        var normalized = login.Trim().ToLowerInvariant();
        return db.Accounts.SingleOrDefaultAsync(a => a.Username == normalized || a.Email == normalized, ct);
    }

    public async Task<bool> Add(Account account, CancellationToken ct)
    {
        db.Accounts.Add(account);
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(account).State = EntityState.Detached;
            return false;
        }
    }

    public Task Save(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<Page<AccountDto>> List(string? search, int page, int size, CancellationToken ct)
    {
        var query = db.Accounts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(a => a.Username.Contains(term) || a.Email.Contains(term) ||
                (a.FirstName + " " + a.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(a => a.Username).Skip((page - 1) * size).Take(size)
            .Select(a => new AccountDto(a.Id, a.Username, a.Email, a.FirstName, a.LastName, a.BirthDate, a.Role, a.Active))
            .ToListAsync(ct);
        return new(items, total, page, size);
    }
}
