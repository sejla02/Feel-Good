using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Infrastructure;

/// <summary>The lists that administrators maintain.</summary>
public sealed class ReferenceStore(FeelGoodDb db)
{
    public Task<Page<ReferenceDto>> List(ReferenceKind kind, string? search, int page, int size, CancellationToken ct) => kind switch
    {
        ReferenceKind.WorkoutTypes => List(db.WorkoutTypes, WorkoutTypes, search, page, size, ct),
        ReferenceKind.DietTypes => List(db.DietTypes, DietTypes, search, page, size, ct),
        ReferenceKind.Goals => List(db.FitnessGoals, Goals, search, page, size, ct),
        _ => List(db.TrainerSpecialties, Specialties, search, page, size, ct)
    };

    public async Task<int> Add(ReferenceKind kind, ReferenceInput input, CancellationToken ct)
    {
        ReferenceItem item = kind switch
        {
            ReferenceKind.WorkoutTypes => new WorkoutType(),
            ReferenceKind.DietTypes => new DietType(),
            ReferenceKind.Goals => new FitnessGoal(),
            _ => new TrainerSpecialty()
        };
        db.Add(item);
        await Save(kind, item, input, ct);
        return item.Id;
    }

    public async Task<bool> Update(ReferenceKind kind, int id, ReferenceInput input, CancellationToken ct)
    {
        if (await Find(kind, id, ct) is not { } item) return false;
        await Save(kind, item, input, ct);
        return true;
    }

    public async Task<bool> Delete(ReferenceKind kind, int id, CancellationToken ct)
    {
        if (await Find(kind, id, ct) is not { } item) return false;
        if (item is WorkoutType { Id: WorkoutType.Other } or DietType { Id: DietType.Other })
            throw new BusinessException($"„{item.Name}“ je zadana vrijednost i ne može se obrisati.");
        db.Remove(item);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new BusinessException($"„{item.Name}“ se koristi u drugim zapisima i ne može se obrisati.");
        }
        return true;
    }

    private Expression<Func<WorkoutType, ReferenceDto>> WorkoutTypes => x => new(x.Id, x.Name, x.BmiEffect,
        x.Id != WorkoutType.Other && !db.Workouts.Any(w => w.TypeId == x.Id) && !db.WorkoutLogs.Any(l => l.TypeId == x.Id));

    private Expression<Func<DietType, ReferenceDto>> DietTypes => x => new(x.Id, x.Name, null,
        x.Id != DietType.Other && !db.NutritionPlans.Any(p => p.DietTypeId == x.Id));

    private Expression<Func<FitnessGoal, ReferenceDto>> Goals => x => new(x.Id, x.Name, x.BmiEffect,
        !db.Accounts.Any(a => a.GoalId == x.Id) && !db.Workouts.Any(w => w.GoalId == x.Id) && !db.NutritionPlans.Any(p => p.GoalId == x.Id));

    private Expression<Func<TrainerSpecialty, ReferenceDto>> Specialties => x => new(x.Id, x.Name, null,
        !db.Accounts.Any(a => a.SpecialtyId == x.Id));

    private static async Task<Page<ReferenceDto>> List<T>(IQueryable<T> items, Expression<Func<T, ReferenceDto>> project,
        string? search, int page, int size, CancellationToken ct) where T : ReferenceItem
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            items = items.Where(x => x.Name.ToLower().Contains(term));
        }
        var total = await items.CountAsync(ct);
        return new(await items.AsNoTracking().OrderBy(x => x.Id).Skip((page - 1) * size).Take(size).Select(project).ToListAsync(ct),
            total, page, size);
    }

    private async Task<ReferenceItem?> Find(ReferenceKind kind, int id, CancellationToken ct) => kind switch
    {
        ReferenceKind.WorkoutTypes => await db.WorkoutTypes.FindAsync([id], ct),
        ReferenceKind.DietTypes => await db.DietTypes.FindAsync([id], ct),
        ReferenceKind.Goals => await db.FitnessGoals.FindAsync([id], ct),
        _ => await db.TrainerSpecialties.FindAsync([id], ct)
    };

    private async Task Save(ReferenceKind kind, ReferenceItem item, ReferenceInput input, CancellationToken ct)
    {
        item.Name = input.Name.Trim();
        if (item is IBmiRelevant relevant) relevant.BmiEffect = input.BmiEffect ?? BmiEffect.None;
        var taken = kind switch
        {
            ReferenceKind.WorkoutTypes => Taken(db.WorkoutTypes, item, ct),
            ReferenceKind.DietTypes => Taken(db.DietTypes, item, ct),
            ReferenceKind.Goals => Taken(db.FitnessGoals, item, ct),
            _ => Taken(db.TrainerSpecialties, item, ct)
        };
        var exists = new BusinessException($"„{item.Name}“ već postoji.");
        if (await taken) throw exists;
        // The unique index decides when two requests arrive at once.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { throw exists; }
    }

    private static Task<bool> Taken<T>(IQueryable<T> items, ReferenceItem item, CancellationToken ct) where T : ReferenceItem
    {
        var name = item.Name.ToLowerInvariant();
        return items.AnyAsync(x => x.Id != item.Id && x.Name.ToLower() == name, ct);
    }
}

public static class ReferenceChecks
{
    /// <summary>Loads the chosen entry, or refuses an id that does not exist. No choice is allowed.</summary>
    public static async Task RequireReference<T>(this FeelGoodDb db, int? id, CancellationToken ct) where T : ReferenceItem
    {
        if (id is { } value && await db.Set<T>().FindAsync([value], ct) is null)
            throw new InvalidInputException("Odabrana stavka više ne postoji. Osvježite podatke i odaberite drugu.");
    }
}
