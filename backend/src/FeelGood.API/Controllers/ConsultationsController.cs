using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api/consultations")]
public sealed class ConsultationsController(ConsultationStore store) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpGet("trainers"), Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Trainer)]
    public async Task<IActionResult> Trainers(CancellationToken ct) => Ok(new { items = await store.Trainers(Role == AccountRoles.Trainer ? Owner : null, ct) });

    [HttpGet("slots")]
    public Task<Page<SlotDto>> Slots([StringLength(120)] string? search,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.Slots(Owner, Role, search, page, size, ct);

    [HttpPost("slots"), Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Trainer)]
    public Task<IActionResult> AddSlot(SlotInput input, CancellationToken ct) =>
        Role == AccountRoles.Trainer && input.TrainerId != Owner
            ? Task.FromResult<IActionResult>(Forbid())
            : Handle(async () => StatusCode(201, await store.AddSlot(input, ct)));

    [HttpPut("slots/{id:int}"), Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Trainer)]
    public Task<IActionResult> MoveSlot(int id, SlotTimeInput input, CancellationToken ct) =>
        Handle(async () => await store.MoveSlot(Owner, Role, id, input, ct) ? NoContent() : NotFound());

    [HttpDelete("slots/{id:int}"), Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Trainer)]
    public Task<IActionResult> DeleteSlot(int id, CancellationToken ct) =>
        Handle(async () => await store.DeleteSlot(Owner, Role, id, ct) ? NoContent() : NotFound());

    [HttpPost("bookings"), Authorize(Roles = AccountRoles.Member)]
    public Task<IActionResult> Book(BookingInput input, CancellationToken ct) =>
        Handle(async () => StatusCode(201, new { id = await store.Book(Owner, input.SlotId, ct) }));

    [HttpGet("bookings")]
    public Task<Page<BookingDto>> Bookings(BookingStatus? status, DateOnly? day, [StringLength(120)] string? search,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.Bookings(Owner, Role, status, day, search, page, size, ct);

    [HttpPut("bookings/{id:int}/status")]
    public Task<IActionResult> Transition(int id, TransitionInput input, CancellationToken ct) =>
        Handle(async () => await store.Transition(Owner, Role, id, input, ct) ? NoContent() : NotFound());

    private async Task<IActionResult> Handle(Func<Task<IActionResult>> operation)
    {
        try { return await operation(); }
        catch (ConsultationConflict ex) { return Conflict(new ProblemDetails { Detail = ex.Message }); }
    }
}
