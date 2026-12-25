using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FeelGood.Infrastructure;

public sealed class PaymentStore(FeelGoodDb db, IPaymentGateway gateway, ILogger<PaymentStore> log) : IMemberships
{
    public const string Currency = "BAM";
    private const string Unavailable = "Servis za plaćanje trenutno nije dostupan. Pokušajte ponovo.";

    private static readonly Expression<Func<MembershipPlan, MembershipPlanDto>> ProjectPlan =
        x => new(x.Id, x.Name, x.Description, x.Price, Currency, x.DurationDays, x.Active);

    private static readonly Expression<Func<Payment, PaymentDto>> Project = x => new(x.Id, x.PlanName, x.Amount, x.Currency,
        x.DurationDays, x.Status, x.CreatedAt, x.PaidAt, x.Account.Username, x.Account.FirstName + " " + x.Account.LastName,
        x.Refunds.OrderByDescending(r => r.Id).Select(r => new RefundDto(r.Status, r.Reason, r.AdminNote, r.CreatedAt,
            r.ResolvedAt, r.Status == RefundStatus.Approved && r.StripeRefundId == null)).FirstOrDefault());

    /// <summary>Waits for a decision, or for Stripe to confirm an approved refund.</summary>
    public static readonly Expression<Func<RefundRequest, bool>> OpenRefund =
        x => x.Status == RefundStatus.Pending || x.Status == RefundStatus.Approved && x.StripeRefundId == null;

    // Plans

    public async Task<Page<MembershipPlanDto>> Plans(bool includeInactive, int page, int size, CancellationToken ct)
    {
        var query = db.MembershipPlans.AsNoTracking().Where(x => includeInactive || x.Active);
        var total = await query.CountAsync(ct);
        return new(await query.OrderBy(x => x.Price).ThenBy(x => x.Id).Skip((page - 1) * size).Take(size).Select(ProjectPlan).ToListAsync(ct),
            total, page, size);
    }

    public async Task<int> AddPlan(MembershipPlanInput input, CancellationToken ct)
    {
        var plan = new MembershipPlan { Name = "", Description = "", CreatedAt = DateTime.UtcNow };
        Apply(plan, input);
        db.MembershipPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        return plan.Id;
    }

    public async Task<bool> UpdatePlan(int id, MembershipPlanInput input, CancellationToken ct)
    {
        var plan = await db.MembershipPlans.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (plan is null) return false;
        Apply(plan, input);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void Apply(MembershipPlan plan, MembershipPlanInput input)
    {
        plan.Name = input.Name.Trim();
        plan.Description = input.Description.Trim();
        plan.Price = input.Price;
        plan.DurationDays = input.DurationDays;
        plan.Active = input.Active;
    }

    // Memberships

    public Task<bool> HasPremium(string owner, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.Memberships.AnyAsync(x => x.AccountId == owner && x.RevokedAt == null && x.StartsAt <= now && x.EndsAt > now, ct);
    }

    public async Task<MyMembership> Mine(string owner, CancellationToken ct)
    {
        var premium = await HasPremium(owner, ct);
        return new(premium, premium ? await LastEnd(owner, ct) : null, gateway.Enabled && await Selling(ct));
    }

    private Task<bool> Selling(CancellationToken ct) => db.PlatformSettings.Select(x => x.PremiumSales).SingleAsync(ct);

    private Task<DateTime?> LastEnd(string owner, CancellationToken ct) =>
        db.Memberships.Where(x => x.AccountId == owner && x.RevokedAt == null).MaxAsync(x => (DateTime?)x.EndsAt, ct);

    // Payments

    public async Task<Page<PaymentDto>> Payments(string? owner, PaymentStatus? status, bool openRefund, string? search,
        DateOnly? from, DateOnly? to, int page, int size, CancellationToken ct)
    {
        var query = db.Payments.AsNoTracking();
        if (owner is not null) query = query.Where(x => x.AccountId == owner);
        if (status is { } value) query = query.Where(x => x.Status == value);
        if (from is { } first)
        {
            var start = first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(x => x.CreatedAt >= start);
        }
        if (to is { } last)
        {
            var end = last.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(1);
            query = query.Where(x => x.CreatedAt < end);
        }
        if (openRefund)
            query = query.Where(x => x.Refunds.Any(r => r.Status == RefundStatus.Pending ||
                r.Status == RefundStatus.Approved && r.StripeRefundId == null));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Account.Username.ToLower().Contains(term) ||
                (x.Account.FirstName + " " + x.Account.LastName).ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.Id).Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    /// <returns>The address of the Stripe page, or null when the plan is not for sale.</returns>
    public async Task<(int PaymentId, string Url)?> Checkout(string owner, int planId, string returnUrl, CancellationToken ct)
    {
        if (!gateway.Enabled) throw new ServiceUnavailableException("Plaćanje još nije podešeno.");
        if (!await Selling(ct)) throw new BusinessException("Kupovina članarine trenutno nije moguća.");
        var plan = await db.MembershipPlans.AsNoTracking().SingleOrDefaultAsync(x => x.Id == planId && x.Active, ct);
        if (plan is null) return null;

        // Continue an open checkout, so tapping "Kupi" again cannot lead to paying twice.
        var recent = DateTime.UtcNow.AddMinutes(-30);
        var open = await db.Payments.AsNoTracking().Where(x => x.AccountId == owner && x.MembershipPlanId == planId &&
                x.Status == PaymentStatus.Pending && x.StripeSessionId != null && x.CreatedAt > recent &&
                x.Amount == plan.Price && x.DurationDays == plan.DurationDays)
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        if (open is not null)
        {
            var existing = await Ask(() => gateway.Get(open.StripeSessionId!, ct));
            await Settle(existing.SessionId, existing.State, existing.PaymentIntentId, ct);
            if (existing.State == CheckoutState.Paid) throw new BusinessException("Ova uplata je već završena.");
            if (existing is { State: CheckoutState.Open, Url: { } openUrl }) return (open.Id, openUrl);
        }

        var payment = new Payment
        {
            AccountId = owner, MembershipPlanId = plan.Id, PlanName = plan.Name, Amount = plan.Price, Currency = Currency,
            DurationDays = plan.DurationDays, CreatedAt = DateTime.UtcNow
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        try
        {
            var checkout = await gateway.Create(new(payment.Id, plan.Name, plan.Price, Currency, returnUrl), ct);
            payment.StripeSessionId = checkout.SessionId;
            await db.SaveChangesAsync(ct);
            return (payment.Id, checkout.Url!);
        }
        catch (GatewayError ex)
        {
            // The member never received an address to pay at.
            log.LogWarning(ex, "Stripe checkout failed for payment {Payment}.", payment.Id);
            payment.Status = PaymentStatus.Expired;
            await db.SaveChangesAsync(ct);
            throw new ServiceUnavailableException(Unavailable);
        }
    }

    /// <summary>Asks Stripe about a payment, for when the webhook has not arrived.</summary>
    public async Task<PaymentStatus?> Check(string owner, int id, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.AccountId == owner, ct);
        if (payment is null) return null;
        if (payment.Status != PaymentStatus.Pending || payment.StripeSessionId is null || !gateway.Enabled) return payment.Status;
        var checkout = await Ask(() => gateway.Get(payment.StripeSessionId, ct));
        await Settle(checkout.SessionId, checkout.State, checkout.PaymentIntentId, ct);
        return await db.Payments.Where(x => x.Id == id).Select(x => (PaymentStatus?)x.Status).SingleAsync(ct);
    }

    public async Task Handle(PaymentEvent received, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StripeEvents.Add(new() { Id = received.Id, Type = received.Type, ReceivedAt = DateTime.UtcNow });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return;
        }
        if (received is { SessionId: { } session, State: { } state })
            await Apply(x => x.StripeSessionId == session, p => Settle(p, state, received.PaymentIntentId, ct), ct);
        else if (received is { Refunded: true, PaymentIntentId: { } intent })
            await Apply(x => x.StripePaymentIntentId == intent, p => MarkRefunded(p, null, ct), ct);
        await tx.CommitAsync(ct);
    }

    private Task Settle(string session, CheckoutState state, string? intent, CancellationToken ct) =>
        InTransaction(() => Apply(x => x.StripeSessionId == session, p => Settle(p, state, intent, ct), ct), ct);

    private async Task Settle(Payment payment, CheckoutState state, string? intent, CancellationToken ct)
    {
        if (payment.Status is not (PaymentStatus.Pending or PaymentStatus.Expired)) return;
        if (state == CheckoutState.Expired) payment.Status = PaymentStatus.Expired;
        if (state != CheckoutState.Paid) return;

        var now = DateTime.UtcNow;
        payment.Status = PaymentStatus.Paid;
        payment.PaidAt = now;
        payment.StripePaymentIntentId = intent;
        // Buying again before the end adds the days to the current membership.
        var start = await LastEnd(payment.AccountId, ct) is { } end && end > now ? end : now;
        var membership = new Membership
        {
            AccountId = payment.AccountId, PaymentId = payment.Id, StartsAt = start, EndsAt = start.AddDays(payment.DurationDays)
        };
        db.Memberships.Add(membership);
        await Notify(payment, "Uplata je uspješna", $"{payment.PlanName}: Premium članarina vrijedi do {membership.EndsAt:yyyy-MM-dd}.", ct);
    }

    // Refunds

    public async Task<bool> RequestRefund(string owner, int id, string reason, CancellationToken ct)
    {
        var status = await db.Payments.Where(x => x.Id == id && x.AccountId == owner)
            .Select(x => (PaymentStatus?)x.Status).SingleOrDefaultAsync(ct);
        if (status is null) return false;
        if (status != PaymentStatus.Paid) throw new BusinessException("Povrat je moguć samo za plaćenu članarinu.");
        db.RefundRequests.Add(new() { PaymentId = id, Reason = reason.Trim(), CreatedAt = DateTime.UtcNow });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new BusinessException("Zahtjev za povrat je već poslan.");
        }
        return true;
    }

    public async Task<bool> Decide(string admin, int paymentId, RefundDecision decision, CancellationToken ct)
    {
        string? key = null, intent = null;
        // Approval is saved before Stripe is called, so nobody can reject a refund that is under way.
        var found = await InTransaction(() => Apply(x => x.Id == paymentId, async payment =>
        {
            var request = await OpenRequest(payment.Id, ct) ?? throw new BusinessException("Nema otvorenog zahtjeva za povrat.");
            if (!decision.Approve && request.Status == RefundStatus.Approved)
                throw new BusinessException("Povrat je već odobren i čeka potvrdu Stripe servisa.");
            if (decision.Approve && !gateway.Enabled) throw new ServiceUnavailableException("Plaćanje još nije podešeno.");
            request.AdminNote = string.IsNullOrWhiteSpace(decision.Note) ? null : decision.Note.Trim();
            request.ResolvedById = admin;
            if (decision.Approve)
            {
                request.Status = RefundStatus.Approved;
                (key, intent) = ($"refund-{request.Id}-{request.Attempt}", payment.StripePaymentIntentId);
                return;
            }
            request.Status = RefundStatus.Rejected;
            request.ResolvedAt = DateTime.UtcNow;
            await Notify(payment, "Zahtjev za povrat je odbijen", $"{payment.PlanName}: {request.AdminNote}", ct);
        }, ct), ct);
        if (key is null) return found;

        string refund;
        try { refund = await gateway.Refund(intent!, key, ct); }
        catch (GatewayError ex)
        {
            log.LogWarning(ex, "Stripe refund failed for payment {Payment}.", paymentId);
            if (!ex.Declined) throw new ServiceUnavailableException("Stripe nije potvrdio povrat. Odobrite ga ponovo.");
            await InTransaction(() => Apply(x => x.Id == paymentId, async payment =>
            {
                if (await OpenRequest(payment.Id, ct) is not { } request || payment.Status != PaymentStatus.Paid) return;
                request.Status = RefundStatus.Pending;
                request.ResolvedById = null;
                request.Attempt++;
            }, ct), ct);
            throw new ServiceUnavailableException("Stripe je odbio povrat. Provjerite uplatu u Stripe panelu.");
        }
        await InTransaction(() => Apply(x => x.Id == paymentId, payment => MarkRefunded(payment, refund, ct), ct), ct);
        return true;
    }

    private Task<RefundRequest?> OpenRequest(int paymentId, CancellationToken ct) =>
        db.RefundRequests.SingleOrDefaultAsync(x => x.PaymentId == paymentId && (x.Status == RefundStatus.Pending ||
            x.Status == RefundStatus.Approved && x.StripeRefundId == null), ct);

    /// <param name="refundId">Null when the refund was made in the Stripe dashboard.</param>
    private async Task MarkRefunded(Payment payment, string? refundId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (await OpenRequest(payment.Id, ct) is { } request)
        {
            request.Status = RefundStatus.Approved;
            request.StripeRefundId = refundId ?? "webhook";
            request.ResolvedAt = now;
        }
        if (payment.Status != PaymentStatus.Paid) return;
        payment.Status = PaymentStatus.Refunded;
        var memberships = await db.Memberships.Where(x => x.AccountId == payment.AccountId && x.RevokedAt == null).ToListAsync(ct);
        var refunded = memberships.Single(x => x.PaymentId == payment.Id);
        refunded.RevokedAt = now;
        // Memberships bought after this one move forward into the days it no longer uses.
        var unused = refunded.EndsAt - (refunded.StartsAt > now ? refunded.StartsAt : now);
        if (unused > TimeSpan.Zero)
            foreach (var later in memberships.Where(x => x != refunded && x.StartsAt >= refunded.EndsAt))
                (later.StartsAt, later.EndsAt) = (later.StartsAt - unused, later.EndsAt - unused);
        await Notify(payment, "Povrat novca je odobren", $"{payment.PlanName}: vraćeno je {payment.Amount:0.00} KM, a ova članarina više ne vrijedi.", ct);
    }

    // Helpers

    private async Task Notify(Payment payment, string title, string body, CancellationToken ct)
    {
        if (await db.PlatformSettings.Select(x => x.PaymentNotices).SingleAsync(ct))
            db.MemberNotices.Add(new() { OwnerId = payment.AccountId, Kind = NoticeKind.Payment, Title = title, Body = body, At = DateTime.UtcNow });
    }

    private static async Task<T> Ask<T>(Func<Task<T>> question)
    {
        try { return await question(); }
        catch (GatewayError) { throw new ServiceUnavailableException(Unavailable); }
    }

    /// <summary>Changes one payment while its member's row is locked. Needs an open transaction.</summary>
    private async Task<bool> Apply(Expression<Func<Payment, bool>> which, Func<Payment, Task> change, CancellationToken ct)
    {
        var owner = await db.Payments.AsNoTracking().Where(which).Select(x => x.AccountId).SingleOrDefaultAsync(ct);
        if (owner is null) return false;
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Accounts\" WHERE \"Id\" = {owner} FOR UPDATE", ct);
        db.ChangeTracker.Clear();
        await change(await db.Payments.SingleAsync(which, ct));
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<T> InTransaction<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await operation();
        await tx.CommitAsync(ct);
        return result;
    }
}
