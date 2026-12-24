using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/me/notices")]
public sealed class NoticesController(NoticeStore notices) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public Task<Page<NoticeDto>> List(bool unreadOnly = false, NoticeKind? kind = null, [Range(1, 1000000)] int page = 1,
        [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        notices.List(Owner, unreadOnly, kind, page, size, ct);

    [HttpPut("read")]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        await notices.ReadAll(Owner, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken ct) =>
        await notices.Read(Owner, id, ct) ? NoContent() : NotFound();
}
