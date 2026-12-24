using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/me/notices")]
public sealed class NoticesController(NoticeStore notices) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public Task<Page<NoticeDto>> List(bool unreadOnly = false, [Range(1, 1000000)] int page = 1,
        [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        notices.List(Owner, unreadOnly, page, size, ct);

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken ct) =>
        await notices.Read(Owner, id, ct) ? NoContent() : NotFound();
}
