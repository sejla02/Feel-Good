namespace FeelGood.Domain;

public enum PaymentStatus { Pending = 1, Paid, Expired, Refunded }
public enum RefundStatus { Pending = 1, Approved, Rejected }

/// <summary>A one-off purchase of Premium access for a number of days.</summary>
public sealed class MembershipPlan
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public decimal Price { get; set; }
    public int DurationDays { get; set; }
    public bool Active { get; set; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Keeps its own name, price and duration, so later changes of the plan do not alter it.</summary>
public sealed class Payment
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    public Account Account { get; init; } = null!;
    public int MembershipPlanId { get; init; }
    public required string PlanName { get; init; }
    public decimal Amount { get; init; }
    public required string Currency { get; init; }
    public int DurationDays { get; init; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public DateTime CreatedAt { get; init; }
    public DateTime? PaidAt { get; set; }
    public string? StripeSessionId { get; set; }
    public string? StripePaymentIntentId { get; set; }
    public List<RefundRequest> Refunds { get; } = [];
}

public sealed class Membership
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    public int PaymentId { get; init; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed class RefundRequest
{
    public int Id { get; set; }
    public int PaymentId { get; init; }
    public required string Reason { get; init; }
    /// <summary>Approved without a <see cref="StripeRefundId"/> means Stripe has not confirmed the refund yet.</summary>
    public RefundStatus Status { get; set; } = RefundStatus.Pending;
    /// <summary>Changes the idempotency key after Stripe definitely declined, so a new try is possible.</summary>
    public int Attempt { get; set; }
    public string? StripeRefundId { get; set; }
    public string? AdminNote { get; set; }
    public string? ResolvedById { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>A processed webhook event; Stripe may deliver the same one more than once.</summary>
public sealed class StripeEvent
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public DateTime ReceivedAt { get; init; }
}
