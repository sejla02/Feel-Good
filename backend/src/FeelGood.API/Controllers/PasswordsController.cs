using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController]
public sealed class PasswordsController(AccountStore accounts, PasswordResets resets, LoginLimiter limiter, IEmailBus bus) : ControllerBase
{
    /// <summary>Gives the same answer whether or not the account exists.</summary>
    [HttpPost("api/auth/forgot-password")]
    public async Task<IActionResult> Forgot(ForgotPasswordInput input, CancellationToken ct)
    {
        if (!bus.Enabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails { Detail = "Slanje emaila još nije podešeno." });
        if (Limit("forgot", input.Login) is { } limited) return limited;
        if (await accounts.FindLogin(input.Login, ct) is { Active: true } account) await resets.Request(account, ct);
        return Accepted();
    }

    [HttpPost("api/auth/reset-password")]
    public async Task<IActionResult> Reset(ResetPasswordInput input, CancellationToken ct)
    {
        if (Limit("reset", input.Login) is { } limited) return limited;
        if (await accounts.FindLogin(input.Login, ct) is not { Active: true } account ||
            !await resets.Complete(account, input.Code, input.NewPassword, ct))
            return BadRequest(new ProblemDetails { Detail = "Kod nije ispravan ili je istekao. Zatražite novi kod." });
        limiter.Succeeded(Key("reset", input.Login));
        // Earlier wrong passwords no longer keep the member from signing in.
        limiter.Succeeded($"{HttpContext.Connection.RemoteIpAddress}|{account.Id}");
        return NoContent();
    }

    [HttpPut("api/me/password"), Authorize]
    public async Task<IActionResult> Change(ChangePasswordInput input, CancellationToken ct)
    {
        var owner = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (Limit("change", owner) is { } limited) return limited;
        var account = await accounts.Find(owner, ct);
        if (account is null) return NotFound();
        if (!await resets.Change(account, input.CurrentPassword, input.NewPassword, User.FindFirstValue(JwtRegisteredClaimNames.Jti)!, ct))
            return BadRequest(new ProblemDetails { Detail = "Trenutna lozinka nije ispravna." });
        limiter.Succeeded(Key("change", owner));
        return NoContent();
    }

    private string Key(string action, string login) =>
        $"{action}|{HttpContext.Connection.RemoteIpAddress}|{login.Trim().ToLowerInvariant()}";

    private ObjectResult? Limit(string action, string login)
    {
        if (limiter.Begin(Key(action, login)) is not { } wait) return null;
        Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
        return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
        {
            Detail = $"Previše pokušaja. Pokušajte ponovo za {Math.Ceiling(wait.TotalMinutes)} min."
        });
    }
}
