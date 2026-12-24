using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record MembershipPlanDto(int Id, string Name, string Description, decimal Price, string Currency,
    int DurationDays, bool Active);
public sealed record MembershipPlanInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(1000)] string Description,
    decimal Price,
    [Range(1, 365)] int DurationDays,
    bool Active) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Price is < 1 or > 10000 || decimal.Round(Price, 2) != Price)
            yield return new("Unesite cijenu od 1 do 10000 KM s najviše dvije decimale.", [nameof(Price)]);
    }
}

public sealed record MyMembership(bool Premium, DateTime? Until, bool PaymentsEnabled);
public sealed record CheckoutInput([Range(1, int.MaxValue)] int PlanId);
public sealed record RefundInput([Required, StringLength(500)] string Reason);
public sealed record RefundDecision(bool Approve, [StringLength(500)] string? Note) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!Approve && string.IsNullOrWhiteSpace(Note))
            yield return new("Navedite razlog odbijanja.", [nameof(Note)]);
    }
}
/// <param name="Unfinished">Approved, but Stripe has not confirmed it; approving again is safe.</param>
public sealed record RefundDto(RefundStatus Status, string Reason, string? Note, DateTime CreatedAt, DateTime? ResolvedAt, bool Unfinished);
public sealed record PaymentDto(int Id, string PlanName, decimal Amount, string Currency, int DurationDays,
    PaymentStatus Status, DateTime CreatedAt, DateTime? PaidAt, string Username, string MemberName, RefundDto? Refund);

public sealed class PaymentProblem(string message, bool unavailable = false) : Exception(message)
{
    /// <summary>The payment service failed, rather than the request being wrong.</summary>
    public bool Unavailable { get; } = unavailable;
}

public interface IMemberships
{
    Task<bool> HasPremium(string owner, CancellationToken ct);
}

public enum CheckoutState { Open, Paid, Expired }
public sealed record CheckoutRequest(int PaymentId, string Name, decimal Amount, string Currency, string ReturnUrl);
public sealed record Checkout(string SessionId, string? Url, CheckoutState State, string? PaymentIntentId);
/// <param name="SessionId">Set for checkout events.</param>
/// <param name="Refunded">True when the payment intent was refunded in full.</param>
public sealed record PaymentEvent(string Id, string Type, string? SessionId, CheckoutState? State, string? PaymentIntentId, bool Refunded);

/// <summary>The payment service. <see cref="GatewayError"/> reports every failure.</summary>
public interface IPaymentGateway
{
    bool Enabled { get; }
    Task<Checkout> Create(CheckoutRequest request, CancellationToken ct);
    Task<Checkout> Get(string sessionId, CancellationToken ct);
    /// <returns>The id of the refund.</returns>
    Task<string> Refund(string paymentIntentId, string idempotencyKey, CancellationToken ct);
    /// <returns>Null when the signature is not valid.</returns>
    PaymentEvent? ReadEvent(string body, string? signature);
}

public sealed class GatewayError(bool declined, Exception? inner = null) : Exception("Payment service error.", inner)
{
    /// <summary>The service answered and refused, so nothing was done. Otherwise the outcome is unknown.</summary>
    public bool Declined { get; } = declined;
}
