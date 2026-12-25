using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Shared;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

public sealed class FakeBus : IEmailBus
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();
    public bool Enabled => true;

    public Task Publish(EmailMessage message, CancellationToken ct)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public async Task<List<EmailMessage>> WaitFor(string username, int count)
    {
        for (var i = 0; ; i++)
        {
            var found = Sent.Where(x => x.To == username + "@example.com").ToList();
            if (found.Count >= count) return found;
            Assert.True(i < 100, $"Only {found.Count} of {count} emails arrived.");
            await Task.Delay(100);
        }
    }
}

[Collection("api")]
public sealed class MessagingTests(ApiFixture fixture)
{
    private const string Old = "Lozinka-Test-123";
    private const string New = "Nova-Lozinka-456";

    private static string Code(EmailMessage email) => Regex.Match(email.Body, "[A-Z2-9]{4}-[A-Z2-9]{4}").Value;
    private static Task<HttpResponseMessage> Forgot(HttpClient client, string login) =>
        client.PostAsJsonAsync("/api/auth/forgot-password", new { login });
    private static Task<HttpResponseMessage> Reset(HttpClient client, string login, string code, string newPassword = New) =>
        client.PostAsJsonAsync("/api/auth/reset-password", new { login, code, newPassword });
    private static Task<HttpResponseMessage> Login(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password });
    private static async Task<List<JsonElement>> Notices(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<JsonElement>("/api/me/notices?size=100" + query)).GetProperty("items").EnumerateArray().ToList();

    [Fact]
    public async Task Emailed_code_sets_a_new_password_once_and_ends_sessions()
    {
        var (member, name) = await fixture.NewMember();
        using var anonymous = fixture.Api.CreateClient();
        Assert.Equal(HttpStatusCode.Accepted, (await Forgot(anonymous, name.ToUpperInvariant() + "@example.com")).StatusCode);
        var email = (await ApiFixture.Bus.WaitFor(name, 1))[0];
        var code = Code(email);
        Assert.NotNull(email.ExpiresAt);

        var stored = await fixture.Database(db => db.PasswordResets.AsNoTracking().SingleAsync(x => x.CodeHash != null &&
            db.Accounts.Any(a => a.Id == x.AccountId && a.Username == name)));
        Assert.DoesNotContain(code.Replace("-", ""), stored.CodeHash);

        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name, code, "kratka")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Reset(anonymous, name, code.ToLowerInvariant().Replace("-", " "))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/me/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(anonymous, name, Old)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(anonymous, name, New)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name, code, "Treca-Lozinka-789")).StatusCode);

        var confirmation = (await ApiFixture.Bus.WaitFor(name, 2))[1];
        Assert.Contains("promijenjena", confirmation.Subject);
        Assert.NotEqual(email.Id, confirmation.Id);
    }

    [Fact]
    public async Task Only_the_newest_unexpired_code_works()
    {
        var (_, name) = await fixture.NewMember();
        using var anonymous = fixture.Api.CreateClient();
        await Forgot(anonymous, name);
        var first = Code((await ApiFixture.Bus.WaitFor(name, 1))[0]);
        await Forgot(anonymous, name);
        var second = Code((await ApiFixture.Bus.WaitFor(name, 2))[1]);
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name, first)).StatusCode);

        await fixture.Database(db => db.Database.ExecuteSqlAsync(
            $"""UPDATE "PasswordResets" SET "ExpiresAt"=now() WHERE "AccountId"=(SELECT "Id" FROM "Accounts" WHERE "Username"={name})"""));
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name, second)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(anonymous, name, Old)).StatusCode);
    }

    [Fact]
    public async Task Wrong_codes_are_limited()
    {
        var (_, name) = await fixture.NewMember();
        using var anonymous = fixture.Api.CreateClient();
        await Forgot(anonymous, name);
        var code = Code((await ApiFixture.Bus.WaitFor(name, 1))[0]);
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name, "AAAA-AAAA")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Reset(anonymous, name, code)).StatusCode);
        // The email is a second way to name the account; the limit on the code itself still holds.
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(anonymous, name + "@example.com", code)).StatusCode);
    }

    [Fact]
    public async Task Unknown_and_inactive_accounts_get_the_same_answer_but_no_email()
    {
        var (_, name) = await fixture.NewMember();
        await fixture.Database(db => db.Accounts.Where(x => x.Username == name).ExecuteUpdateAsync(x => x.SetProperty(a => a.Active, false)));
        using var anonymous = fixture.Api.CreateClient();
        var inactive = await Forgot(anonymous, name);
        var unknown = await Forgot(anonymous, "nema-" + name);
        Assert.Equal(HttpStatusCode.Accepted, inactive.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(await inactive.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.False(await fixture.Database(db => db.PasswordResets.AnyAsync(x => db.Accounts.Any(a => a.Id == x.AccountId && a.Username == name))));
        for (var i = 0; i < 4; i++) await Forgot(anonymous, name);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Forgot(anonymous, name)).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one_and_keeps_only_this_session()
    {
        var (member, name) = await fixture.NewMember();
        using var other = await ApiFixture.SignIn(fixture.Api, name, Old);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await member.PutAsJsonAsync("/api/me/password", new { currentPassword = New, newPassword = New })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await member.PutAsJsonAsync("/api/me/password", new { currentPassword = Old, newPassword = New })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/me/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/me/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(other, name, New)).StatusCode);
        await ApiFixture.Bus.WaitFor(name, 1);
    }

    [Fact]
    public async Task Members_hear_about_new_content_once_when_it_is_published()
    {
        var (member, _) = await fixture.NewMember();
        using var admin = await fixture.Admin();
        var title = "Najava " + Guid.NewGuid().ToString("N")[..8];
        async Task<int> Count() => (await Notices(member, "&kind=3")).Count(x => x.GetProperty("body").GetString()!.StartsWith(title));
        object Workout(bool published) => new { name = title, description = "Opis", durationMinutes = 20, typeId = 1, difficulty = 1, goalId = 1, published };

        var created = await admin.PostAsJsonAsync("/api/workouts", Workout(false));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var url = "/api/workouts/" + (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(0, await Count());
        foreach (var published in new[] { true, false, true })
            (await admin.PutAsJsonAsync(url + "/published", new { published })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync(url, Workout(true))).EnsureSuccessStatusCode();
        Assert.Equal(1, await Count());
        Assert.Empty(await Notices(member, "&kind=2"));
        Assert.DoesNotContain(await Notices(await fixture.Trainer()), x => x.GetProperty("kind").GetInt32() == (int)NoticeKind.Content);

        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsync("/api/me/notices/read", null)).StatusCode);
        Assert.Empty(await Notices(member, "&unreadOnly=true"));
    }

    [Fact]
    public async Task Content_notices_can_be_switched_off()
    {
        var (member, _) = await fixture.NewMember();
        using var admin = await fixture.Admin();
        Task Switch(bool on) => fixture.Database(db => db.PlatformSettings.ExecuteUpdateAsync(x => x.SetProperty(s => s.ContentNotices, on)));
        await Switch(false);
        try
        {
            var response = await admin.PostAsJsonAsync("/api/nutrition-plans", new
            {
                name = "Tiha objava", description = "Opis", durationDays = 7, dailyCalories = 2000, mealSchedule = "Tri obroka",
                dietTypeId = 1, goalId = 1, published = true
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Empty(await Notices(member));
        }
        finally { await Switch(true); }
    }

    [Fact]
    public async Task Trainer_hears_about_new_and_cancelled_bookings()
    {
        var (member, _) = await fixture.NewMember();
        using var trainer = await fixture.Trainer();
        var starts = DateTime.UtcNow.AddDays(200).AddMinutes(Random.Shared.Next(100000));
        var trainerId = await fixture.Database(db => db.Accounts.Where(x => x.Username == "trainer").Select(x => x.Id).SingleAsync());
        var slot = new ConsultationSlot { TrainerId = trainerId, StartsAt = starts, EndsAt = starts.AddMinutes(30) };
        await fixture.Database(async db => { db.ConsultationSlots.Add(slot); return await db.SaveChangesAsync(); });
        await fixture.Database(db => db.MemberNotices.Where(x => x.OwnerId == trainerId).ExecuteDeleteAsync());

        var booked = await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot.Id });
        Assert.True(booked.IsSuccessStatusCode, await booked.Content.ReadAsStringAsync());
        Assert.Equal("Novi zahtjev za konsultaciju", (await Notices(trainer)).Single().GetProperty("title").GetString());
        var id = (await booked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        (await member.PutAsJsonAsync($"/api/consultations/bookings/{id}/status", new { status = 4 })).EnsureSuccessStatusCode();
        Assert.Contains(await Notices(trainer), x => x.GetProperty("body").GetString()!.StartsWith("Član je otkazao"));
    }
}
