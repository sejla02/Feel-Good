using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

/// <summary>Pictures of workouts and nutrition plans.</summary>
public sealed class ImageStore(FeelGoodDb db)
{
    private IQueryable<ContentImage> Image(CatalogKind kind, int id) =>
        db.ContentImages.Where(x => (kind == CatalogKind.Workout ? x.WorkoutId : x.NutritionPlanId) == id);

    private Task<bool> Exists(CatalogKind kind, int id, bool includeDrafts, CancellationToken ct) => kind == CatalogKind.Workout
        ? db.Workouts.AnyAsync(x => x.Id == id && x.DeletedAt == null && (includeDrafts || x.Published), ct)
        : db.NutritionPlans.AnyAsync(x => x.Id == id && x.DeletedAt == null && (includeDrafts || x.Published), ct);

    public async Task<ContentImage?> Get(CatalogKind kind, int id, bool includeDrafts, CancellationToken ct) =>
        await Exists(kind, id, includeDrafts, ct) ? await Image(kind, id).AsNoTracking().SingleOrDefaultAsync(ct) : null;

    public async Task<bool> Save(CatalogKind kind, int id, string contentType, byte[] content, CancellationToken ct)
    {
        if (!await Exists(kind, id, true, ct)) return false;
        var image = await Image(kind, id).SingleOrDefaultAsync(ct);
        if (image is null)
            db.ContentImages.Add(image = new ContentImage
            {
                WorkoutId = kind == CatalogKind.Workout ? id : null, NutritionPlanId = kind == CatalogKind.Nutrition ? id : null,
                ContentType = contentType, Content = content
            });
        (image.ContentType, image.Content, image.UpdatedAt) = (contentType, content, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Delete(CatalogKind kind, int id, CancellationToken ct) => await Image(kind, id).ExecuteDeleteAsync(ct) > 0;
}
