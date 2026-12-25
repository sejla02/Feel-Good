using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

/// <summary>Plays Stripe's part. Webhook signatures are still checked by the real gateway.</summary>
public sealed class FakeGateway : IPaymentGateway
{
    public const string WebhookSecret = "whsec_test_only";
    private readonly StripeGateway real = new(null, WebhookSecret, new HttpClient());
    private readonly ConcurrentDictionary<string, Checkout> sessions = new();
    public ConcurrentBag<string> RefundKeys { get; } = [];
    /// <summary>Failures by payment intent.</summary>
    public ConcurrentDictionary<string, GatewayError> RefundErrors { get; } = new();

    public bool Enabled => true;

    public Task<Checkout> Create(CheckoutRequest request, CancellationToken ct)
    {
        Assert.Equal("BAM", request.Currency);
        var id = "cs_test_" + Guid.NewGuid().ToString("N");
        return Task.FromResult(sessions[id] = new(id, "https://checkout.test/" + id, CheckoutState.Open, null));
    }

    public string Complete(string session, CheckoutState state = CheckoutState.Paid)
    {
        var intent = "pi_" + session;
        sessions[session] = sessions[session] with { State = state, PaymentIntentId = intent, Url = null };
        return intent;
    }

    public Task<Checkout> Get(string sessionId, CancellationToken ct) => Task.FromResult(sessions[sessionId]);

    public Task<string> Refund(string paymentIntentId, string idempotencyKey, CancellationToken ct)
    {
        RefundKeys.Add(idempotencyKey);
        return RefundErrors.TryGetValue(paymentIntentId, out var error) ? throw error : Task.FromResult("re_" + idempotencyKey);
    }

    public PaymentEvent? ReadEvent(string body, string? signature) => real.ReadEvent(body, signature);
}

[Collection("api")]
public sealed class PaymentTests(ApiFixture fixture)
{
    private static FakeGateway Stripe => ApiFixture.Gateway;

    private static async Task<JsonElement> Json(HttpClient client, string url) => await client.GetFromJsonAsync<JsonElement>(url);

    private async Task<(int Id, string Session)> Buy(HttpClient member)
    {
        var plan = (await Json(member, "/api/membership-plans")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var response = await member.PostAsJsonAsync("/api/me/payments", new { planId = plan });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (checkout.GetProperty("id").GetInt32(), checkout.GetProperty("url").GetString()!.Split('/')[^1]);
    }

    private async Task<(int Id, string Intent)> Pay(HttpClient member)
    {
        var (id, session) = await Buy(member);
        var intent = Stripe.Complete(session);
        Assert.Equal(2, await Check(member, id));
        return (id, intent);
    }

    private static async Task<int> Check(HttpClient member, int id)
    {
        var response = await member.PostAsync($"/api/me/payments/{id}/check", null);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32();
    }

    private async Task<HttpResponseMessage> Webhook(string id, string type, object data, string secret = FakeGateway.WebhookSecret)
    {
        var body = JsonSerializer.Serialize(new { id, @object = "event", type, api_version = "2020-08-27", data = new { @object = data } });
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{body}")));
        using var client = fixture.Api.CreateClient();
        client.DefaultRequestHeaders.Add("Stripe-Signature", $"t={time},v1={signature}");
        return await client.PostAsync("/api/stripe/webhook", new StringContent(body, Encoding.UTF8, "application/json"));
    }

    private static object Session(string id) => new
        { id, @object = "checkout.session", status = "complete", payment_status = "paid", payment_intent = "pi_" + id };

    private static async Task<bool> Premium(HttpClient member) =>
        (await Json(member, "/api/me/membership")).GetProperty("premium").GetBoolean();

    [Fact]
    public async Task Webhook_confirms_a_payment_once()
    {
        var (member, username) = await fixture.NewMember();
        var (id, session) = await Buy(member);
        Assert.False(await Premium(member));
        var evt = "evt_" + session;

        Assert.Equal(HttpStatusCode.BadRequest, (await Webhook(evt, "checkout.session.completed", Session(session), "whsec_wrong")).StatusCode);
        Assert.False(await Premium(member));
        // The same event twice, another event and a manual check, all at once.
        Stripe.Complete(session);
        var results = await Task.WhenAll(
            Webhook(evt, "checkout.session.completed", Session(session)), Webhook(evt, "checkout.session.completed", Session(session)),
            Webhook(evt + "b", "checkout.session.completed", Session(session)), member.PostAsync($"/api/me/payments/{id}/check", null));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        Assert.True(await Premium(member));
        Assert.Equal(1, await fixture.Database(db => db.Memberships.CountAsync(x => x.PaymentId == id)));
        Assert.Equal(1, await fixture.Database(db => db.MemberNotices.CountAsync(x => db.Accounts.Any(a => a.Id == x.OwnerId && a.Username == username))));
        var payment = (await Json(member, "/api/me/payments")).GetProperty("items")[0];
        Assert.Equal(39m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal(2, payment.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Open_checkout_is_reused_and_expired_one_is_replaced()
    {
        var (member, _) = await fixture.NewMember();
        var (other, _) = await fixture.NewMember();
        var first = await Buy(member);
        Assert.Equal(first, await Buy(member));
        Assert.Equal(1, await Check(member, first.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/me/payments/{first.Id}/check", null)).StatusCode);

        Stripe.Complete(first.Session, CheckoutState.Expired);
        var second = await Buy(member);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(3, await Check(member, first.Id));
        Assert.False(await Premium(member));
    }

    [Fact]
    public async Task Buying_again_extends_and_refund_closes_the_gap()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var first = await Pay(member);
        await Pay(member);
        async Task<double> Days() => ((await Json(member, "/api/me/membership")).GetProperty("until").GetDateTime() - DateTime.UtcNow).TotalDays;
        Assert.InRange(await Days(), 59.9, 60);

        var url = $"/api/me/payments/{first.Id}/refund";
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PostAsJsonAsync(url, new { reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await member.PostAsJsonAsync(url, new { reason = "Greška" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync(url, new { reason = "Opet" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/payments/{first.Id}/refund", new { approve = true })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/payments/{first.Id}/refund", new { approve = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"/api/payments/{first.Id}/refund", new { approve = true })).StatusCode);
        Assert.True(await Premium(member));
        Assert.InRange(await Days(), 29.9, 30);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync(url, new { reason = "Ponovo" })).StatusCode);
    }

    [Fact]
    public async Task Failed_refund_can_be_retried_safely()
    {
        var admin = await fixture.Admin();
        var (member, username) = await fixture.NewMember();
        var (id, intent) = await Pay(member);
        await member.PostAsJsonAsync($"/api/me/payments/{id}/refund", new { reason = "Ne treba" });
        var request = await fixture.Database(db => db.RefundRequests.Where(x => x.PaymentId == id).Select(x => x.Id).SingleAsync());
        Task<HttpResponseMessage> Decide(object decision) => admin.PutAsJsonAsync($"/api/payments/{id}/refund", decision);
        async Task<int> Open() => (await Json(admin, $"/api/payments?openRefund=true&search={username}")).GetProperty("total").GetInt32();

        // Unknown outcome: the same key is used again and the request cannot be rejected meanwhile.
        Stripe.RefundErrors[intent] = new GatewayError(false);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Decide(new { approve = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Decide(new { approve = false, note = "Ne" })).StatusCode);
        Assert.Equal(1, await Open());
        // Declined: a new key is used from now on.
        Stripe.RefundErrors[intent] = new GatewayError(true);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Decide(new { approve = true })).StatusCode);
        Assert.True(await Premium(member));
        Stripe.RefundErrors.Clear();
        Assert.Equal(HttpStatusCode.NoContent, (await Decide(new { approve = true })).StatusCode);

        Assert.Equal([$"refund-{request}-0", $"refund-{request}-0", $"refund-{request}-1"],
            Stripe.RefundKeys.Where(x => x.StartsWith($"refund-{request}-")).Order());
        Assert.False(await Premium(member));
        Assert.Equal(0, await Open());
    }

    [Fact]
    public async Task Rejected_request_keeps_membership_and_dashboard_refund_ends_it()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var (id, intent) = await Pay(member);
        await member.PostAsJsonAsync($"/api/me/payments/{id}/refund", new { reason = "Ne treba" });
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/payments/{id}/refund", new { approve = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/payments/{id}/refund", new { approve = false, note = "Kasno" })).StatusCode);
        Assert.True(await Premium(member));
        Assert.Equal("Kasno", (await Json(member, "/api/me/payments")).GetProperty("items")[0].GetProperty("refund").GetProperty("note").GetString());

        object Charge(bool refunded) => new { id = "ch_" + id, @object = "charge", refunded, payment_intent = intent };
        await Webhook($"evt_part_{intent}", "charge.refunded", Charge(false));
        Assert.True(await Premium(member));
        await Webhook($"evt_full_{intent}", "charge.refunded", Charge(true));
        Assert.False(await Premium(member));
    }

    [Theory, InlineData("workouts"), InlineData("nutrition-plans")]
    public async Task Premium_content_is_locked_without_membership(string route)
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var workout = route == "workouts";
        var name = "Premium " + Guid.NewGuid().ToString("N")[..8];
        var created = await (workout
            ? await admin.PostAsJsonAsync("/api/workouts", new { name, description = "Tajna", durationMinutes = 30, published = true, premium = true })
            : await admin.PostAsJsonAsync("/api/nutrition-plans", new { name, description = "Tajna", durationDays = 7, dailyCalories = 2000,
                mealSchedule = "Tajna", published = true, premium = true, meals = new[] { new { name = "Tajna", calories = 1, proteinG = 1, carbsG = 1, fatG = 1 } } }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();
        var enroll = new { kind = workout ? 1 : 2, contentId = id };

        foreach (var url in new[] { $"/api/{route}/{id}", $"/api/{route}?search={Uri.EscapeDataString(name)}" })
        {
            var locked = await member.GetStringAsync(url);
            Assert.Contains(name, locked);
            Assert.Contains("\"locked\":true", locked);
            Assert.DoesNotContain("Tajna", locked);
            Assert.Contains("Tajna", await admin.GetStringAsync(url));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/me/activity/enrollments", enroll)).StatusCode);
        if (workout)
            Assert.Equal(HttpStatusCode.NotFound, (await member.PostAsJsonAsync("/api/me/activity/logs",
                new { workoutId = id, day = DateTime.UtcNow.ToString("yyyy-MM-dd"), durationMinutes = 5 })).StatusCode);

        var rating = $"/api/me/recommendations/ratings/{enroll.kind}/{id}";
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync(rating, new { score = 5 })).StatusCode);
        Assert.False(await fixture.Database(db => db.ContentRatings.AnyAsync(r => workout ? r.WorkoutId == id : r.NutritionPlanId == id)));

        await Pay(member);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync(rating, new { score = 5 })).StatusCode);
        Assert.Contains("Tajna", await member.GetStringAsync($"/api/{route}/{id}"));
        Assert.Equal(HttpStatusCode.Created, (await member.PostAsJsonAsync("/api/me/activity/enrollments", enroll)).StatusCode);
    }

    [Fact]
    public async Task Admin_edits_plans_and_old_payments_keep_their_price()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        object Plan(decimal price, bool active) => new { name = "Probna", description = "Opis", price, durationDays = 7, active };
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/membership-plans", Plan(5, true))).StatusCode);
        foreach (var price in new[] { 0m, 5.001m, 10001m })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/membership-plans", Plan(price, true))).StatusCode);
        var id = (await (await admin.PostAsJsonAsync("/api/membership-plans", Plan(5000.50m, true))).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Created, (await member.PostAsJsonAsync("/api/me/payments", new { planId = id })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/membership-plans/{id}", Plan(6000, false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.PostAsJsonAsync("/api/me/payments", new { planId = id })).StatusCode);
        Assert.Equal(5000.50m, (await Json(member, "/api/me/payments")).GetProperty("items")[0].GetProperty("amount").GetDecimal());
        Assert.DoesNotContain("Probna", await member.GetStringAsync("/api/membership-plans"));
    }

    private sealed class StripeAnswer(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public string? Path, Form, Key;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Path = request.RequestUri!.AbsolutePath;
            Form = request.Content is null ? null : Uri.UnescapeDataString(await request.Content.ReadAsStringAsync(ct));
            Key = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;
            return new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private static StripeGateway Gateway(HttpMessageHandler answer) => new("sk_test_x", null, new HttpClient(answer));

    [Fact]
    public async Task Stripe_requests_and_answers_are_translated()
    {
        const string open = """{"id":"cs_1","object":"checkout.session","url":"https://pay.test","status":"open","payment_status":"unpaid"}""";
        var create = new StripeAnswer(HttpStatusCode.OK, open);
        var checkout = await Gateway(create)
            .Create(new(7, "Premium", 39.90m, "BAM", "http://localhost/return"), default);
        Assert.Equal(new Checkout("cs_1", "https://pay.test", CheckoutState.Open, null), checkout);
        Assert.Equal("/v1/checkout/sessions", create.Path);
        foreach (var part in new[] { "mode=payment", "client_reference_id=7", "[currency]=bam", "[unit_amount]=3990",
            "allowed_payment_method_types[0]=card", "success_url=http://localhost/return?paid=true" })
            Assert.Contains(part, create.Form);

        var paid = new StripeAnswer(HttpStatusCode.OK, open.Replace("unpaid", "paid").Replace("}", ",\"payment_intent\":\"pi_1\"}"));
        var found = await Gateway(paid).Get("cs_1", default);
        Assert.Equal((CheckoutState.Paid, "pi_1"), (found.State, found.PaymentIntentId));

        async Task<GatewayError> Fails(HttpStatusCode status, string json) => await Assert.ThrowsAsync<GatewayError>(() =>
            Gateway(new StripeAnswer(status, json)).Refund("pi_1", "key", default));
        const string error = """{"error":{"type":"invalid_request_error","message":"No"}}""";
        Assert.True((await Fails(HttpStatusCode.BadRequest, error)).Declined);
        Assert.False((await Fails(HttpStatusCode.InternalServerError, error)).Declined);
        Assert.True((await Fails(HttpStatusCode.OK, """{"id":"re_1","object":"refund","status":"failed"}""")).Declined);

        var refund = new StripeAnswer(HttpStatusCode.OK, """{"id":"re_1","object":"refund","status":"succeeded"}""");
        Assert.Equal("re_1", await Gateway(refund).Refund("pi_1", "key", default));
        Assert.Equal(("key", "payment_intent=pi_1"), (refund.Key, refund.Form));
    }

    [Fact]
    public void Live_keys_are_refused()
    {
        foreach (var key in new[] { "sk_live_example", "rk_live_example", "rkcs_live_example", "pk_test_example" })
            Assert.Throws<InvalidOperationException>(() => new StripeGateway(key, null, new HttpClient()));
        Assert.False(new StripeGateway("", null, new HttpClient()).Enabled);
        Assert.True(new StripeGateway("sk_test_example", null, new HttpClient()).Enabled);
        Assert.True(new StripeGateway("rkcs_test_example", null, new HttpClient()).Enabled);
    }
}
