using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize]
public sealed class AccountsController(AccountService service, AccountStore accounts, AccountSessions sessions) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost("api/auth/login"), AllowAnonymous]
    public async Task<ActionResult<SessionResult>> Login(LoginInput input, CancellationToken ct) =>
        await service.Login(input, HttpContext.Connection.RemoteIpAddress?.ToString(), ct) is { } session ? Ok(session) : Unauthorized();

    [HttpPost("api/auth/register"), AllowAnonymous]
    public async Task<ActionResult<AccountDto>> Register(RegisterInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.Register(input, ct));

    [HttpPost("api/auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await sessions.End(User.FindFirstValue(JwtRegisteredClaimNames.Jti)!, ct);
        return NoContent();
    }

    [HttpGet("api/me/profile")]
    public async Task<ActionResult<AccountDto>> Profile(CancellationToken ct) =>
        await accounts.Find(Owner, ct) is { } account ? Ok(AccountDto.From(account)) : NotFound();

    [HttpPut("api/me/profile")]
    public async Task<IActionResult> UpdateProfile(ProfileInput input, CancellationToken ct)
    {
        await service.UpdateProfile(Owner, input, ct);
        return NoContent();
    }

    [HttpGet("api/me/photo")]
    public async Task<IActionResult> Photo(CancellationToken ct)
    {
        if (await accounts.Photo(Owner, ct) is not { } photo) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(photo.Content, photo.ContentType);
    }

    [HttpPut("api/me/photo")]
    public async Task<IActionResult> UpdatePhoto(CancellationToken ct)
    {
        var photo = await UploadedImage.Read(Request, ct);
        await accounts.SavePhoto(Owner, photo.ContentType, photo.Content, ct);
        return NoContent();
    }

    [HttpDelete("api/me/photo")]
    public async Task<IActionResult> DeletePhoto(CancellationToken ct) =>
        await accounts.DeletePhoto(Owner, ct) ? NoContent() : NotFound();

    [HttpGet("api/admin/accounts"), Authorize(Roles = AccountRoles.Admin)]
    public Task<Page<AccountDto>> Accounts([StringLength(120)] string? search,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        accounts.List(search, page, size, ct);

    [HttpPost("api/admin/accounts"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<ActionResult<AccountDto>> AddAccount(NewAccountInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.Add(input, ct));

    [HttpPut("api/admin/accounts/{id}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> EditAccount(string id, EditAccountInput input, CancellationToken ct)
    {
        await service.Edit(id, input, ct);
        return NoContent();
    }

    [HttpPut("api/admin/accounts/{id}/active"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> SetActive(string id, ActivationInput input, CancellationToken ct)
    {
        await service.SetActive(id, input.Active, ct);
        return NoContent();
    }
}
