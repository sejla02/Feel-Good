using FeelGood.Application;
using Stripe;
using Stripe.Checkout;

namespace FeelGood.Infrastructure;

public sealed class StripeGateway : IPaymentGateway
{
    private readonly StripeClient? client;
    private readonly string? webhookSecret;

    /// <param name="handler">Replaces the network in tests.</param>
    public StripeGateway(string? secretKey, string? webhookSecret, HttpMessageHandler? handler = null)
    {
        this.webhookSecret = webhookSecret;
        if (string.IsNullOrWhiteSpace(secretKey)) return;
        // This project must never charge a real card. The Stripe CLI gives "rkcs_test_" keys for temporary sandboxes.
        if (!new[] { "sk_test_", "rk_test_", "rkcs_test_" }.Any(secretKey.StartsWith))
            throw new InvalidOperationException("STRIPE_SECRET_KEY must be a Stripe test key.");
        client = new StripeClient(secretKey, httpClient: new SystemNetHttpClient(
            new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(6) }, maxNetworkRetries: 1));
    }

    public bool Enabled => client is not null;

    public Task<Checkout> Create(CheckoutRequest request, CancellationToken ct) => Call(async stripe =>
        Read(await stripe.V1.Checkout.Sessions.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            ClientReferenceId = request.PaymentId.ToString(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(35),
            SuccessUrl = request.ReturnUrl + "?paid=true",
            CancelUrl = request.ReturnUrl + "?paid=false",
            LineItems =
            [
                new()
                {
                    Quantity = 1,
                    PriceData = new()
                    {
                        Currency = request.Currency.ToLowerInvariant(),
                        UnitAmount = (long)(request.Amount * 100),
                        ProductData = new() { Name = request.Name }
                    }
                }
            ]
        }, new RequestOptions { IdempotencyKey = $"checkout-{request.PaymentId}-{Guid.NewGuid():N}" }, ct)));

    public Task<Checkout> Get(string sessionId, CancellationToken ct) =>
        Call(async stripe => Read(await stripe.V1.Checkout.Sessions.GetAsync(sessionId, null, null, ct)));

    public Task<string> Refund(string paymentIntentId, string idempotencyKey, CancellationToken ct) => Call(async stripe =>
    {
        var refund = await stripe.V1.Refunds.CreateAsync(new RefundCreateOptions { PaymentIntent = paymentIntentId },
            new RequestOptions { IdempotencyKey = idempotencyKey }, ct);
        return refund.Status is "failed" or "canceled" ? throw new GatewayError(true) : refund.Id;
    });

    public PaymentEvent? ReadEvent(string body, string? signature)
    {
        if (string.IsNullOrWhiteSpace(webhookSecret) || string.IsNullOrEmpty(signature)) return null;
        Event received;
        try { received = EventUtility.ConstructEvent(body, signature, webhookSecret, throwOnApiVersionMismatch: false); }
        catch (StripeException) { return null; }

        return received.Data.Object switch
        {
            Session session when Read(session) is var checkout =>
                new(received.Id, received.Type, checkout.SessionId, checkout.State, checkout.PaymentIntentId, false),
            Charge charge => new(received.Id, received.Type, null, null, charge.PaymentIntentId, charge.Refunded),
            _ => new(received.Id, received.Type, null, null, null, false)
        };
    }

    private static Checkout Read(Session session) => new(session.Id, session.Url,
        session.PaymentStatus == "paid" ? CheckoutState.Paid
            : session.Status == "expired" ? CheckoutState.Expired : CheckoutState.Open,
        session.PaymentIntentId);

    private async Task<T> Call<T>(Func<StripeClient, Task<T>> action)
    {
        if (client is null) throw new InvalidOperationException("Stripe is not configured.");
        try { return await action(client); }
        catch (StripeException ex)
        {
            // 409 and 5xx leave the outcome open; other answers mean that Stripe refused.
            var status = (int)ex.HttpStatusCode;
            throw new GatewayError(status is >= 400 and < 500 and not 409, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { throw new GatewayError(false, ex); }
    }
}
