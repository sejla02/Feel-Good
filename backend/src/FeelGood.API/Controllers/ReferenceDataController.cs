using System.ComponentModel.DataAnnotations;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/reference-data/{kind}")]
public sealed class ReferenceDataController(ReferenceStore store) : ControllerBase
{
    [HttpGet]
    public Task<Page<ReferenceDto>> List(ReferenceKind kind, [StringLength(80)] string? search = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.List(kind, search, page, size, ct);

    /// <summary>Registration offers goals before the member has an account.</summary>
    [HttpGet("/api/auth/register/goals"), AllowAnonymous]
    public Task<Page<ReferenceDto>> RegistrationGoals(CancellationToken ct) => store.List(ReferenceKind.Goals, null, 1, 100, ct);

    [HttpPost, Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Add(ReferenceKind kind, ReferenceInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new { id = await store.Add(kind, input, ct) });

    [HttpPut("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Update(ReferenceKind kind, int id, ReferenceInput input, CancellationToken ct) =>
        await store.Update(kind, id, input, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Delete(ReferenceKind kind, int id, CancellationToken ct) =>
        await store.Delete(kind, id, ct) ? NoContent() : NotFound();
}
