using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class AdministrationTests(ApiFixture fixture)
{
    private static Task<JsonElement> Json(HttpClient client, string url) => client.GetFromJsonAsync<JsonElement>(url);
    private static async Task<int> Id(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
    private static async Task<string> Me(HttpClient client) => (await Json(client, "/api/me/profile")).GetProperty("id").GetString()!;
    private static int Total(JsonElement page) => page.GetProperty("total").GetInt32();

    private static async Task WithSettings(HttpClient admin, Dictionary<string, object> changes, Func<Task> action)
    {
        var original = (await admin.GetFromJsonAsync<Dictionary<string, object>>("/api/admin/settings"))!;
        var changed = new Dictionary<string, object>(original);
        foreach (var (key, value) in changes) changed[key] = value;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/settings", changed)).StatusCode);
        try { await action(); }
        finally { (await admin.PutAsJsonAsync("/api/admin/settings", original)).EnsureSuccessStatusCode(); }
    }

    private async Task<int> PaidPayment(string account, PaymentStatus status = PaymentStatus.Paid)
    {
        return await fixture.Database(async db =>
        {
            var now = DateTime.UtcNow;
            var payment = new Payment
            {
                AccountId = account, MembershipPlanId = (await db.MembershipPlans.FirstAsync()).Id, PlanName = "Premium", Amount = 39,
                Currency = "BAM", DurationDays = 30, Status = status, CreatedAt = now, PaidAt = now
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync();
            return payment.Id;
        });
    }

    [Fact]
    public async Task Only_administrators_may_use_administration()
    {
        foreach (var client in new[] { (await fixture.NewMember()).Client, await fixture.Trainer() })
            foreach (var path in new[] { "dashboard", "settings", "ratings", "accounts/Member/history" })
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/" + path)).StatusCode);
    }

    [Fact]
    public async Task Dashboard_counts_members_bookings_and_revenue()
    {
        var admin = await fixture.Admin();
        var before = await Json(admin, "/api/admin/dashboard?months=3");
        var (member, _) = await fixture.NewMember();
        var id = await Me(member);
        await PaidPayment(id);
        await PaidPayment(id, PaymentStatus.Refunded);
        var after = await Json(admin, "/api/admin/dashboard?months=3");

        int Change(string name) => after.GetProperty(name).GetInt32() - before.GetProperty(name).GetInt32();
        Assert.Equal(1, Change("members"));
        Assert.Equal(1, Change("activeMembers"));
        Assert.Equal(39m, after.GetProperty("revenue").GetDecimal() - before.GetProperty("revenue").GetDecimal());
        Assert.Equal(39m, after.GetProperty("refunded").GetDecimal() - before.GetProperty("refunded").GetDecimal());
        Assert.Equal(3, after.GetProperty("months").GetArrayLength());
        JsonElement now = after.GetProperty("months")[2], then = before.GetProperty("months")[2];
        Assert.Equal(DateTime.UtcNow.Month, now.GetProperty("month").GetInt32());
        Assert.Equal(1, now.GetProperty("newMembers").GetInt32() - then.GetProperty("newMembers").GetInt32());
        Assert.Equal(2, now.GetProperty("memberships").GetInt32() - then.GetProperty("memberships").GetInt32());
        Assert.Equal(39m, now.GetProperty("revenue").GetDecimal() - then.GetProperty("revenue").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/dashboard?months=0")).StatusCode);
    }

    [Fact]
    public async Task Hidden_rating_does_not_count_even_after_rating_again()
    {
        var admin = await fixture.Admin();
        var name = "Moderacija " + Guid.NewGuid().ToString("N");
        var workout = await Id(await admin.PostAsJsonAsync("/api/workouts", new { name, description = "Opis", durationMinutes = 20, published = true }));
        var (good, _) = await fixture.NewMember();
        var (bad, _) = await fixture.NewMember();
        var rate = $"/api/me/recommendations/ratings/1/{workout}";
        await good.PutAsJsonAsync(rate, new { score = 5 });
        await bad.PutAsJsonAsync(rate, new { score = 1 });
        async Task<double> Average() => (await Json(good, $"/api/workouts/{workout}")).GetProperty("rating").GetDouble();
        Assert.Equal(3, await Average());

        var list = $"/api/admin/ratings?search={Uri.EscapeDataString(name)}";
        var found = (await Json(admin, list + "&score=1&kind=1")).GetProperty("items")[0];
        Assert.NotEqual(JsonValueKind.Null, found.GetProperty("ratedAt").ValueKind);
        var url = $"/api/admin/ratings/{found.GetProperty("id").GetInt32()}/hidden";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(url, new { hidden = true })).StatusCode);
        Assert.Equal(5, await Average());
        await bad.PutAsJsonAsync(rate, new { score = 2 });
        Assert.Equal(5, await Average());
        Assert.Equal(1, Total(await Json(admin, list + "&hidden=true")));
        Assert.Equal(1, Total(await Json(admin, list + "&hidden=false")));

        await admin.PutAsJsonAsync(url, new { hidden = false });
        Assert.Equal(3.5, await Average());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync("/api/admin/ratings/999999/hidden", new { hidden = true })).StatusCode);
    }

    [Fact]
    public async Task Settings_control_recommendations_sales_and_notices()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var plan = (await Json(member, "/api/membership-plans")).GetProperty("items")[0].GetProperty("id").GetInt32();
        Task<JsonElement> Recommended() => Json(member, "/api/me/recommendations");
        int Items(JsonElement data) => data.GetProperty("items").EnumerateArray().Count(x => x.GetProperty("kind").GetInt32() == 1);

        await WithSettings(admin, new() { ["recommendationsPerKind"] = 1 }, async () => Assert.Equal(1, Items(await Recommended())));
        await WithSettings(admin, new() { ["recommendationsEnabled"] = false }, async () =>
        {
            var data = await Recommended();
            Assert.False(data.GetProperty("enabled").GetBoolean());
            Assert.Equal(0, data.GetProperty("items").GetArrayLength());
        });
        await WithSettings(admin, new() { ["premiumSales"] = false, ["consultationNotices"] = false }, async () =>
        {
            Assert.False((await Json(member, "/api/me/membership")).GetProperty("paymentsEnabled").GetBoolean());
            Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync("/api/me/payments", new { planId = plan })).StatusCode);
            var slot = await Slot(admin, "Trainer", 40);
            await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));
            Assert.Equal(0, Total(await Json(member, "/api/me/notices")));
        });
        Assert.True((await Recommended()).GetProperty("enabled").GetBoolean());

        var settings = (await admin.GetFromJsonAsync<Dictionary<string, object>>("/api/admin/settings"))!;
        settings["goalWeight"] = 6;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/settings", settings)).StatusCode);
    }

    private static async Task<int> Slot(HttpClient staff, string trainer, int days)
    {
        var start = DateTimeOffset.UtcNow.AddDays(days);
        return await Id(await staff.PostAsJsonAsync("/api/consultations/slots",
            new { trainerId = trainer, startsAt = start, endsAt = start.AddMinutes(30) }));
    }

    [Fact]
    public async Task Slot_can_be_moved_or_deleted_until_it_is_booked()
    {
        var admin = await fixture.Admin();
        var trainer = await fixture.Trainer();
        var (member, _) = await fixture.NewMember();
        var (_, other) = await NewTrainer(admin);
        var foreign = await Slot(admin, other, 50);
        var slot = await Slot(trainer, "Trainer", 50);
        var start = DateTimeOffset.UtcNow.AddDays(51);
        object Time(DateTimeOffset at) => new { startsAt = at, endsAt = at.AddMinutes(45) };

        Assert.Equal(HttpStatusCode.NoContent, (await trainer.PutAsJsonAsync($"/api/consultations/slots/{slot}", Time(start))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await trainer.PutAsJsonAsync($"/api/consultations/slots/{foreign}", Time(start))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await trainer.DeleteAsync($"/api/consultations/slots/{foreign}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync($"/api/consultations/slots/{slot}")).StatusCode);
        var second = await Slot(trainer, "Trainer", 53);
        Assert.Equal(HttpStatusCode.Conflict, (await trainer.PutAsJsonAsync($"/api/consultations/slots/{second}", Time(start))).StatusCode);

        var booking = await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));
        Assert.Equal(HttpStatusCode.Conflict, (await trainer.PutAsJsonAsync($"/api/consultations/slots/{slot}", Time(start.AddDays(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await trainer.DeleteAsync($"/api/consultations/slots/{slot}")).StatusCode);
        await member.PutAsJsonAsync($"/api/consultations/bookings/{booking}/status", new { status = 4 });
        Assert.Equal(HttpStatusCode.NoContent, (await trainer.DeleteAsync($"/api/consultations/slots/{slot}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot })).StatusCode);
        // The time is free again and the old booking is still in the history.
        Assert.Equal(HttpStatusCode.NoContent, (await trainer.PutAsJsonAsync($"/api/consultations/slots/{second}", Time(start))).StatusCode);
        Assert.Equal(1, Total(await Json(member, "/api/consultations/bookings")));
    }

    private async Task<(HttpClient Client, string Id)> NewTrainer(HttpClient admin)
    {
        var username = "t" + Guid.NewGuid().ToString("N")[..12];
        var response = await admin.PostAsJsonAsync("/api/admin/accounts", new
        {
            username, email = username + "@example.com", firstName = "Novi", lastName = "Trener", password = "Lozinka-Test-123",
            role = "Trainer", specialtyId = 2
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var account = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, account.GetProperty("specialtyId").GetInt32());
        return (await ApiFixture.SignIn(fixture.Api, username, "Lozinka-Test-123"), account.GetProperty("id").GetString()!);
    }

    [Fact]
    public async Task Administrator_adds_and_edits_accounts()
    {
        var admin = await fixture.Admin();
        var (trainer, id) = await NewTrainer(admin);
        var (_, taken) = await fixture.NewMember();
        var url = "/api/admin/accounts/" + id;
        object Edit(string email) => new { email, firstName = "Ana", lastName = "Test", specialtyId = 3 };
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(url, Edit(taken + "@example.com"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(url, Edit(id + "@example.com"))).StatusCode);
        var profile = await Json(trainer, "/api/me/profile");
        Assert.Equal(("Ana", 3), (profile.GetProperty("firstName").GetString(), profile.GetProperty("specialtyId").GetInt32()));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/accounts/Admin", Edit("x@example.com"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/accounts", new
        {
            username = "drugiadmin", email = "drugi@example.com", firstName = "A", lastName = "B", password = "Lozinka-Test-123", role = "Admin"
        })).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_member_removes_personal_data_and_keeps_the_records()
    {
        var admin = await fixture.Admin();
        var (member, username) = await fixture.NewMember(new { goalId = 1, heightCm = 170, weightKg = 70 });
        var id = await Me(member);
        var url = "/api/admin/accounts/" + id;
        await member.PostAsJsonAsync("/api/me/activity/logs", new { name = "Trčanje", typeId = 2, day = DateTime.UtcNow.ToString("yyyy-MM-dd"), durationMinutes = 20 });
        await member.PutAsJsonAsync("/api/me/recommendations/ratings/1/1", new { score = 4 });
        var slot = await Slot(admin, "Trainer", 60);
        await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));
        var payment = await PaidPayment(id);

        var history = await Json(admin, url + "/history");
        Assert.Equal((1, 1, 1, 1), (history.GetProperty("workouts").GetInt32(), history.GetProperty("consultations").GetInt32(),
            history.GetProperty("payments").GetInt32(), history.GetProperty("ratings").GetInt32()));
        Assert.Equal(4, history.GetProperty("recent").GetArrayLength());

        await member.PostAsJsonAsync($"/api/me/payments/{payment}/refund", new { reason = "Test" });
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(url)).StatusCode);
        await admin.PutAsJsonAsync($"/api/payments/{payment}/refund", new { approve = false, note = "Ne" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(url)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/me/profile")).StatusCode);
        foreach (var gone in new[] { await admin.DeleteAsync(url), await admin.GetAsync(url + "/history"),
                     await admin.PutAsJsonAsync(url + "/active", new { active = true }) })
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(0, Total(await Json(admin, "/api/admin/accounts?search=" + username)));
        await fixture.Database(async db =>
        {
            var account = await db.Accounts.SingleAsync(x => x.Id == id);
            Assert.DoesNotContain(username, account.Username + account.Email);
            Assert.Equal((null, null, null, ""), (account.BirthDate, account.HeightCm, account.GoalId, account.PasswordHash));
            Assert.False(await db.ProgressEntries.AnyAsync(x => x.OwnerId == id) || await db.WorkoutLogs.AnyAsync(x => x.AccountId == id) ||
                await db.MemberNotices.AnyAsync(x => x.OwnerId == id) || await db.AccountSessions.AnyAsync(x => x.AccountId == id));
            Assert.True(await db.Payments.AnyAsync(x => x.AccountId == id) && await db.ContentRatings.AnyAsync(x => x.AccountId == id));
            Assert.Equal(BookingStatus.Cancelled, (await db.ConsultationBookings.SingleAsync(x => x.MemberId == id)).Status);
            return true;
        });
        // The name can be used again.
        Assert.Equal(HttpStatusCode.Created, (await fixture.Register(username)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync("/api/admin/accounts/Admin")).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_trainer_cancels_bookings_and_informs_members()
    {
        var admin = await fixture.Admin();
        var (_, trainer) = await NewTrainer(admin);
        var (member, _) = await fixture.NewMember();
        var booked = await Slot(admin, trainer, 70);
        var free = await Slot(admin, trainer, 71);
        await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = booked }));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/accounts/" + trainer)).StatusCode);

        var booking = (await Json(member, "/api/consultations/bookings")).GetProperty("items")[0];
        Assert.Equal((int)BookingStatus.Cancelled, booking.GetProperty("status").GetInt32());
        Assert.Equal(2, Total(await Json(member, "/api/me/notices")));
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = free })).StatusCode);
    }

    [Fact]
    public async Task Transactions_are_filtered_by_day()
    {
        var admin = await fixture.Admin();
        var (member, username) = await fixture.NewMember();
        var id = await Me(member);
        await PaidPayment(id);
        // Half past midnight on 21 January in Sarajevo, which is still the previous day in UTC.
        var paid = new DateTime(2026, 1, 20, 23, 30, 0, DateTimeKind.Utc);
        await fixture.Database(db => db.Payments.Where(x => x.AccountId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.CreatedAt, paid)));

        async Task<int> Count(int first, int last)
        {
            string Midnight(int day) => new DateTimeOffset(2026, 1, day, 0, 0, 0, TimeSpan.FromHours(1)).UtcDateTime.ToString("O");
            return Total(await Json(admin, $"/api/payments?search={username}&from={Midnight(first)}&to={Midnight(last + 1)}"));
        }
        Assert.Equal((0, 1, 1, 0), (await Count(20, 20), await Count(21, 21), await Count(15, 21), await Count(22, 25)));
    }
}
