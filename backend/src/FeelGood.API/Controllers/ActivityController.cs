using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize(Roles = AccountRoles.Member), Route("api/me/activity")]
public sealed class ActivityController(IActivity activity) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("summary")]
    public Task<ActivitySummary> Summary([FromQuery] DateOnly? day, CancellationToken ct) =>
        activity.Summary(Owner, day ?? DateOnly.FromDateTime(DateTime.UtcNow), ct);

    [HttpGet("enrollments")]
    public Task<Page<EnrollmentDto>> Enrollments(bool? active, CatalogKind? kind, int? contentId,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        activity.Enrollments(Owner, active, kind, contentId, page, size, ct);

    [HttpPost("enrollments")]
    public async Task<IActionResult> Enroll(EnrollInput input, CancellationToken ct)
    {
        var (result, id) = await activity.Enroll(Owner, input, ct);
        return result == EnrollmentResult.Done ? StatusCode(StatusCodes.Status201Created, new { id })
            : Problem(result, "Već pratite ovaj program.");
    }

    [HttpPut("enrollments/{id:int}/status")]
    public async Task<IActionResult> End(int id, EnrollmentStatusInput input, CancellationToken ct)
    {
        var result = await activity.End(Owner, id, input.Status, ct);
        return result == EnrollmentResult.Done ? NoContent() : Problem(result, "Program je već završen ili prekinut.");
    }

    [HttpGet("logs")]
    public Task<Page<WorkoutLogDto>> Logs([Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default) => activity.Logs(Owner, page, size, ct);

    [HttpPost("logs")]
    public async Task<IActionResult> AddLog(WorkoutLogInput input, CancellationToken ct) =>
        await activity.AddLog(Owner, input, ct) is { } log ? StatusCode(StatusCodes.Status201Created, log)
            : Problem(EnrollmentResult.NotFound, "");

    [HttpDelete("logs/{id:int}")]
    public async Task<IActionResult> DeleteLog(int id, CancellationToken ct) =>
        await activity.DeleteLog(Owner, id, ct) ? NoContent() : NotFound();

    private ObjectResult Problem(EnrollmentResult result, string conflict) => result switch
    {
        EnrollmentResult.Conflict => Conflict(new ProblemDetails { Detail = conflict }),
        EnrollmentResult.PremiumRequired => StatusCode(StatusCodes.Status403Forbidden,
            new ProblemDetails { Detail = "Za ovaj sadržaj je potrebna Premium članarina." }),
        _ => NotFound(new ProblemDetails { Detail = "Sadržaj više nije dostupan." })
    };
}
