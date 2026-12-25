using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API.Controllers;

[ApiController, Authorize, Route("api")]
public sealed class MembershipsController(PaymentStore store, IPaymentGateway gateway) : ControllerBase
{
    /// <summary>Opens the mobile app; its Android manifest registers this address.</summary>
    private const string AppLink = "feelgood://payment";

    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("membership-plans")]
    public Task<Page<MembershipPlanDto>> Plans([Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.Plans(User.IsInRole(AccountRoles.Admin), page, size, ct);

    [HttpPost("membership-plans"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> AddPlan(MembershipPlanInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new { id = await store.AddPlan(input, ct) });

    [HttpPut("membership-plans/{id:int}"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> UpdatePlan(int id, MembershipPlanInput input, CancellationToken ct) =>
        await store.UpdatePlan(id, input, ct) ? NoContent() : NotFound();

    [HttpGet("me/membership"), Authorize(Roles = AccountRoles.Member)]
    public Task<MyMembership> Mine(CancellationToken ct) => store.Mine(Owner, ct);

    [HttpGet("me/payments"), Authorize(Roles = AccountRoles.Member)]
    public Task<Page<PaymentDto>> MyPayments([Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20,
        CancellationToken ct = default) => store.Payments(Owner, null, false, null, null, null, page, size, ct);

    [HttpPost("me/payments"), Authorize(Roles = AccountRoles.Member)]
    public async Task<IActionResult> Checkout(CheckoutInput input, CancellationToken ct) =>
        await store.Checkout(Owner, input.PlanId, $"{Request.Scheme}://{Request.Host}/api/stripe/return", ct) is { } checkout
            ? StatusCode(StatusCodes.Status201Created, new { id = checkout.PaymentId, url = checkout.Url })
            : NotFound(new ProblemDetails { Detail = "Ova članarina više nije u ponudi." });

    [HttpPost("me/payments/{id:int}/check"), Authorize(Roles = AccountRoles.Member)]
    public async Task<IActionResult> Check(int id, CancellationToken ct) =>
        await store.Check(Owner, id, ct) is { } status ? Ok(new { status }) : NotFound();

    [HttpPost("me/payments/{id:int}/refund"), Authorize(Roles = AccountRoles.Member)]
    public async Task<IActionResult> RequestRefund(int id, RefundInput input, CancellationToken ct) =>
        await store.RequestRefund(Owner, id, input.Reason, ct) ? StatusCode(StatusCodes.Status201Created) : NotFound();

    /// <summary>The app sends the period as times in UTC, from the user's own midnight. The end is not included.</summary>
    [HttpGet("payments"), Authorize(Roles = AccountRoles.Admin)]
    public Task<Page<PaymentDto>> Payments(PaymentStatus? status, bool openRefund = false, [StringLength(120)] string? search = null,
        DateTimeOffset? from = null, DateTimeOffset? to = null,
        [Range(1, 1000000)] int page = 1, [Range(1, 100)] int size = 20, CancellationToken ct = default) =>
        store.Payments(null, status, openRefund, search, from, to, page, size, ct);

    [HttpPut("payments/{id:int}/refund"), Authorize(Roles = AccountRoles.Admin)]
    public async Task<IActionResult> Decide(int id, RefundDecision input, CancellationToken ct) =>
        await store.Decide(Owner, id, input, ct) ? NoContent() : NotFound();

    [HttpPost("stripe/webhook"), AllowAnonymous, RequestSizeLimit(512 * 1024)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(ct);
        if (gateway.ReadEvent(body, Request.Headers["Stripe-Signature"]) is not { } received) return BadRequest();
        await store.Handle(received, ct);
        return Ok();
    }

    /// <summary>
    /// Stripe opens this page in the browser, and the page returns the member to the app. It does not confirm a payment;
    /// the app asks the API, and the API asks Stripe.
    /// </summary>
    [HttpGet("stripe/return"), AllowAnonymous]
    public ContentResult Return(bool paid) => Content($$"""
        <!doctype html><html lang="bs"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
        <title>Feel Good</title><body style="font-family:sans-serif;text-align:center;padding:3rem 1rem">
        <h1>{{(paid ? "Hvala!" : "Plaćanje je prekinuto")}}</h1>
        <p><a href="{{AppLink}}" style="display:inline-block;padding:.8rem 1.4rem;border-radius:2rem;background:#8724e8;color:#fff;text-decoration:none">Vrati se u aplikaciju</a></p>
        <p>{{(paid ? "Vratite se u aplikaciju Feel Good da provjerite članarinu." : "Ništa nije naplaćeno. Možete se vratiti u aplikaciju.")}}</p>
        <script>location.href = "{{AppLink}}";</script></body></html>
        """, "text/html; charset=utf-8");
}
