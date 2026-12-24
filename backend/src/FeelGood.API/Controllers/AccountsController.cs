using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize]
public sealed class AccountsController(AccountStore accounts, IPasswordHasher<Account> passwordHasher,
    AccountSessions sessions, LoginLimiter limiter) : ControllerBase
{
    private const int MaxPhotoBytes = 2 * 1024 * 1024;
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost("api/auth/login"), AllowAnonymous]
    public async Task<ActionResult<SessionResult>> Login(LoginInput input, CancellationToken ct)
    {
        var account = await accounts.FindLogin(input.Username, ct);
        // The account id joins attempts made with the username and with the email.
        var client = $"{HttpContext.Connection.RemoteIpAddress}|{account?.Id ?? input.Username.Trim().ToLowerInvariant()}";
        if (limiter.Begin(client) is { } wait)
        {
            Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
            {
                Detail = $"Previše neuspjelih prijava. Pokušajte ponovo za {Math.Ceiling(wait.TotalMinutes)} min."
            });
        }
        if (account is null || !account.Active || string.IsNullOrEmpty(account.PasswordHash) || passwordHasher.VerifyHashedPassword(account, account.PasswordHash,
                input.Password) == PasswordVerificationResult.Failed)
            return Unauthorized();
        limiter.Succeeded(client);
        return Ok(await sessions.Issue(account, ct));
    }

    [HttpPost("api/auth/register"), AllowAnonymous]
    public async Task<ActionResult<AccountDto>> Register(RegisterInput input, CancellationToken ct)
    {
        if (!ValidBirthDate(input.BirthDate))
            return BadRequest(new ProblemDetails { Detail = "Unesite ispravan datum rođenja." });
        var account = new Account
        {
            Id = Guid.NewGuid().ToString("N"), Username = input.Username.ToLowerInvariant(),
            Email = input.Email.Trim().ToLowerInvariant(), FirstName = input.FirstName.Trim(),
            LastName = input.LastName.Trim(), BirthDate = input.BirthDate,
            Role = AccountRoles.Member, PasswordHash = "", CreatedAt = DateTime.UtcNow,
            Goal = input.Goal, Sex = input.Sex, HeightCm = input.HeightCm
        };
        account.PasswordHash = passwordHasher.HashPassword(account, input.Password);
        var firstWeight = input.WeightKg is { } weight ? new ProgressEntry
        {
            OwnerId = account.Id, Day = DateOnly.FromDateTime(DateTime.UtcNow), Metric = ProgressMetric.Weight,
            Value = weight, HeightCm = input.HeightCm
        } : null;
        if (!await accounts.Add(account, firstWeight, ct))
            return Taken();
        return StatusCode(StatusCodes.Status201Created, AccountDto.From(account));
    }

    [HttpPost("api/auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await sessions.End(User.FindFirstValue(JwtRegisteredClaimNames.Jti)!, ct);
        return NoContent();
    }

    [HttpGet("api/me/profile")]
    public async Task<ActionResult<AccountDto>> Profile(CancellationToken ct)
    {
        var account = await accounts.Find(Owner, ct);
        return account is null ? NotFound() : Ok(AccountDto.From(account));
    }

    [HttpPut("api/me/profile")]
    public async Task<IActionResult> UpdateProfile(ProfileInput input, CancellationToken ct)
    {
        if (input.BirthDate is { } birthDate && !ValidBirthDate(birthDate))
            return BadRequest(new ProblemDetails { Detail = "Unesite ispravan datum rođenja." });
        var account = await accounts.Find(Owner, ct);
        if (account is null) return NotFound();
        account.FirstName = input.FirstName.Trim();
        account.LastName = input.LastName.Trim();
        account.BirthDate = input.BirthDate;
        account.Goal = input.Goal;
        account.Sex = input.Sex;
        account.HeightCm = input.HeightCm;
        await accounts.Save(ct);
        return NoContent();
    }

    [HttpGet("api/me/photo")]
    public async Task<IActionResult> Photo(CancellationToken ct)
    {
        var photo = await accounts.Photo(Owner, ct);
        if (photo is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(photo.Content, photo.ContentType);
    }

    [HttpPut("api/me/photo")]
    public async Task<IActionResult> UpdatePhoto(CancellationToken ct)
    {
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = await Request.Body.ReadAsync(buffer, ct)) > 0;)
        {
            if (content.Length + read > MaxPhotoBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge,
                    new ProblemDetails { Detail = "Slika može imati najviše 2 MB." });
            content.Write(buffer, 0, read);
        }
        var bytes = content.ToArray();
        // Trust the file signature, not the declared content type.
        var type = bytes.AsSpan().StartsWith(JpegSignature) ? "image/jpeg"
            : bytes.AsSpan().StartsWith(PngSignature) ? "image/png" : null;
        if (type is null) return BadRequest(new ProblemDetails { Detail = "Odaberite sliku u JPG ili PNG formatu." });
        await accounts.SavePhoto(Owner, type, bytes, ct);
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
    public async Task<ActionResult<AccountDto>> AddAccount(NewAccountInput input, CancellationToken ct)
    {
        var account = new Account
        {
            Id = Guid.NewGuid().ToString("N"), Username = input.Username.ToLowerInvariant(),
            Email = input.Email.Trim().ToLowerInvariant(), FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim(),
            Role = input.Role, PasswordHash = "", CreatedAt = DateTime.UtcNow,
            Specialty = input.Role == AccountRoles.Trainer ? input.Specialty : null
        };
        account.PasswordHash = passwordHasher.HashPassword(account, input.Password);
        return await accounts.Add(account, null, ct) ? StatusCode(StatusCodes.Status201Created, AccountDto.From(account)) : Taken();
    }

    [HttpPut("api/admin/accounts/{id}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> EditAccount(string id, EditAccountInput input, CancellationToken ct)
    {
        var account = await accounts.Find(id, ct);
        if (account is null) return NotFound();
        if (account.Role == AccountRoles.Admin) return BadRequest(new ProblemDetails { Detail = "Administratorski račun je zaštićen." });
        account.Email = input.Email.Trim().ToLowerInvariant();
        account.FirstName = input.FirstName.Trim();
        account.LastName = input.LastName.Trim();
        if (account.Role == AccountRoles.Trainer) account.Specialty = input.Specialty;
        return await accounts.TrySave(ct) ? NoContent() : Taken();
    }

    private ConflictObjectResult Taken() => Conflict(new ProblemDetails { Detail = "Korisničko ime ili email već postoji." });

    [HttpPut("api/admin/accounts/{id}/active"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> SetActive(string id, ActivationInput input, CancellationToken ct)
    {
        var account = await accounts.Find(id, ct);
        if (account is null) return NotFound();
        if (account.Role == AccountRoles.Admin) return BadRequest(new ProblemDetails { Detail = "Administratorski račun je zaštićen." });
        account.Active = input.Active;
        await accounts.Save(ct);
        if (!input.Active) await sessions.EndAll(id, ct);
        return NoContent();
    }

    private static bool ValidBirthDate(DateOnly value) =>
        value >= new DateOnly(1900, 1, 1) && value <= DateOnly.FromDateTime(DateTime.UtcNow);
}
