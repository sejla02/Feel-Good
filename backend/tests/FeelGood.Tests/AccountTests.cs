using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FeelGood.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class AccountTests(ApiFixture fixture)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    [Fact]
    public async Task Session_survives_restart_and_ends_on_logout()
    {
        var (client, _) = await fixture.NewMember();
        await using var restarted = ApiFixture.Start();
        using var second = restarted.CreateClient();
        second.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/me/profile")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/me/profile")).StatusCode);
    }

    [Fact]
    public async Task Expired_session_is_rejected()
    {
        var (client, username) = await fixture.NewMember();
        await fixture.Database(db => db.AccountSessions.Where(s => s.Account.Username == username)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me/profile")).StatusCode);
    }

    [Fact]
    public async Task Deactivation_ends_every_session()
    {
        var (first, username) = await fixture.NewMember();
        var second = await ApiFixture.SignIn(fixture.Api, username, "Lozinka-Test-123");
        var id = (await first.GetFromJsonAsync<JsonElement>("/api/me/profile")).GetProperty("id").GetString();
        var admin = await fixture.Admin();
        await admin.PutAsJsonAsync($"/api/admin/accounts/{id}/active", new { active = false });
        await admin.PutAsJsonAsync($"/api/admin/accounts/{id}/active", new { active = true });
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/me/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/me/profile")).StatusCode);
    }

    [Fact]
    public async Task Restart_keeps_changed_demo_password()
    {
        const string changed = "Changed-Password-1";
        async Task SetPassword(string password) => await fixture.Database(async db =>
        {
            var trainer = await db.Accounts.SingleAsync(a => a.Id == "Trainer");
            trainer.PasswordHash = new PasswordHasher<Account>().HashPassword(trainer, password);
            return await db.SaveChangesAsync();
        });
        await SetPassword(changed);
        try
        {
            await using var restarted = ApiFixture.Start();
            await ApiFixture.SignIn(restarted, "trainer", changed);
        }
        finally { await SetPassword(ApiFixture.TrainerPassword); }
    }

    [Fact]
    public async Task Registration_stores_details_and_first_weight()
    {
        var (client, _) = await fixture.NewMember(new { goalId = 2, sex = 1, heightCm = 170.5, weightKg = 65.5 });
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/me/profile");
        Assert.Equal(2, profile.GetProperty("goalId").GetInt32());
        Assert.Equal(1, profile.GetProperty("sex").GetInt32());
        Assert.Equal(170.5m, profile.GetProperty("heightCm").GetDecimal());
        Assert.True(profile.GetProperty("createdAt").GetDateTime() > DateTime.UtcNow.AddMinutes(-5));
        Assert.NotEqual(JsonValueKind.Null, profile.GetProperty("lastActiveAt").ValueKind);

        var summary = await client.GetFromJsonAsync<JsonElement>("/api/me/progress/summary");
        Assert.Equal(22.5m, summary.GetProperty("latestWeight").GetProperty("bmi").GetDecimal());
    }

    [Fact]
    public async Task Registration_details_are_optional()
    {
        var (client, _) = await fixture.NewMember();
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/me/profile");
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("goalId").ValueKind);
        var history = await client.GetFromJsonAsync<JsonElement>("/api/me/progress");
        Assert.Equal(0, history.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Registration_rejects_invalid_details()
    {
        foreach (object details in new object[] { new { weightKg = 70 }, new { goalId = 9 }, new { sex = 0 }, new { heightCm = 20 } })
            Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Register("bad" + Guid.NewGuid().ToString("N")[..8], details)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_registration_leaves_no_weight_entry()
    {
        var (_, username) = await fixture.NewMember();
        var before = await fixture.Database(db => db.ProgressEntries.CountAsync());
        var response = await fixture.Register(username, new { heightCm = 170, weightKg = 65 });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await fixture.Database(db => db.ProgressEntries.CountAsync()));
    }

    [Fact]
    public async Task Profile_update_changes_details()
    {
        var (client, _) = await fixture.NewMember(new { goalId = 1 });
        var response = await client.PutAsJsonAsync("/api/me/profile",
            new { firstName = "Novo", lastName = "Ime", goalId = 4, sex = 2, heightCm = 180 });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/me/profile");
        Assert.Equal(4, profile.GetProperty("goalId").GetInt32());
        Assert.Equal(180m, profile.GetProperty("heightCm").GetDecimal());
    }

    [Fact]
    public async Task Photo_is_private_replaceable_and_removable()
    {
        var (client, _) = await fixture.NewMember();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/me/photo")).StatusCode);
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 9];
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync("/api/me/photo", new ByteArrayContent(Png))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync("/api/me/photo", new ByteArrayContent(jpeg))).StatusCode);

        var photo = await client.GetAsync("/api/me/photo");
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);
        Assert.Equal(jpeg, await photo.Content.ReadAsByteArrayAsync());

        var (other, _) = await fixture.NewMember();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/me/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/me/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/me/photo")).StatusCode);
    }

    [Fact]
    public async Task Photo_rejects_other_formats_and_large_files()
    {
        var (client, _) = await fixture.NewMember();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsync("/api/me/photo", new StringContent("<svg/>"))).StatusCode);
        var large = new byte[2 * 1024 * 1024 + 1];
        Png.CopyTo(large, 0);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await client.PutAsync("/api/me/photo", new ByteArrayContent(large))).StatusCode);
    }

    [Fact]
    public async Task Repeated_wrong_passwords_block_username_and_email()
    {
        var (_, username) = await fixture.NewMember();
        using var client = fixture.Api.CreateClient();
        Task<HttpResponseMessage> Login(string name, string password) =>
            client.PostAsJsonAsync("/api/auth/login", new { username = name, password });

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Login(i % 2 == 0 ? username : username + "@example.com", "pogresna")).StatusCode);
        var blocked = await Login(username, "Lozinka-Test-123");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter);
        Assert.Contains("Previše", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        await fixture.NewMember();
    }

    [Fact]
    public async Task Successful_login_resets_failed_attempts()
    {
        var (_, username) = await fixture.NewMember();
        using var client = fixture.Api.CreateClient();
        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 4; i++)
                await client.PostAsJsonAsync("/api/auth/login", new { username, password = "pogresna" });
            await ApiFixture.SignIn(fixture.Api, username, "Lozinka-Test-123");
        }
    }

    [Fact]
    public void Login_block_expires()
    {
        var clock = new Clock();
        var limiter = new FeelGood.API.LoginLimiter(clock);
        for (var i = 0; i < 5; i++) Assert.Null(limiter.Begin("a"));
        Assert.Equal(TimeSpan.FromMinutes(15), limiter.Begin("a"));
        Assert.Null(limiter.Begin("b"));
        clock.Now += TimeSpan.FromMinutes(15);
        Assert.Null(limiter.Begin("a"));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Validation_messages_are_bosnian()
    {
        var response = await fixture.Register("validan" + Guid.NewGuid().ToString("N")[..6],
            new { firstName = "", password = "kratka", heightCm = 20 });
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("Polje „Ime“ je obavezno.", errors.GetProperty("FirstName")[0].GetString());
        Assert.Equal("Polje „Lozinka“ mora imati od 12 do 128 znakova.", errors.GetProperty("Password")[0].GetString());
        Assert.Equal("Polje „Visina“ mora biti između 50 i 250.", errors.GetProperty("HeightCm")[0].GetString());
    }

    [Fact]
    public async Task Existing_trainer_has_specialty()
    {
        var trainer = await (await fixture.Trainer()).GetFromJsonAsync<JsonElement>("/api/me/profile");
        Assert.Equal(1, trainer.GetProperty("specialtyId").GetInt32());
    }
}
