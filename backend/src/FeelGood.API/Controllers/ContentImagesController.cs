using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/content-images/{kind}/{id:int}")]
public sealed class ContentImagesController(ImageStore store) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CatalogKind kind, int id, CancellationToken ct)
    {
        if (await store.Get(kind, id, User.IsInRole(AccountRoles.Admin), ct) is not { } image) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Content, image.ContentType);
    }

    [HttpPut, Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Save(CatalogKind kind, int id, CancellationToken ct)
    {
        var image = await UploadedImage.Read(Request, ct);
        return await store.Save(kind, id, image.ContentType, image.Content, ct) ? NoContent() : NotFound();
    }

    [HttpDelete, Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Delete(CatalogKind kind, int id, CancellationToken ct) =>
        await store.Delete(kind, id, ct) ? NoContent() : NotFound();
}
