using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class ExistingFeatureTests(ApiFixture fixture)
{
    private static async Task<int> Id(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    [Fact]
    public Task Model_matches_migrations() => fixture.Database(db =>
    {
        Assert.False(db.Database.HasPendingModelChanges());
        return Task.FromResult(true);
    });

    [Fact]
    public async Task Members_see_only_published_workouts()
    {
        var admin = await fixture.Admin();
        var member = await fixture.Member();
        var id = await Id(await admin.PostAsJsonAsync("/api/workouts",
            new { name = "Test", description = "Opis", durationMinutes = 30, published = true }));
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync($"/api/workouts/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync($"/api/workouts/{id}")).StatusCode);
        await admin.DeleteAsync($"/api/workouts/{id}");
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/workouts/{id}")).StatusCode);
    }

    [Fact]
    public async Task Booking_flow_protects_slot_and_messages()
    {
        var trainer = await fixture.Trainer();
        var (member, _) = await fixture.NewMember();
        var (other, _) = await fixture.NewMember();
        var start = DateTimeOffset.UtcNow.AddDays(3);
        var slot = await Id(await trainer.PostAsJsonAsync("/api/consultations/slots",
            new { trainerId = "Trainer", startsAt = start, endsAt = start.AddMinutes(30) }));

        var booking = await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));
        Assert.Equal(HttpStatusCode.Conflict,
            (await other.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await trainer.PutAsJsonAsync($"/api/consultations/bookings/{booking}/status", new { status = 2 })).StatusCode);

        var messages = $"/api/consultations/bookings/{booking}/messages";
        await Id(await member.PostAsJsonAsync(messages, new { body = "Zdravo" }));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(messages)).StatusCode);
        var notices = await member.GetFromJsonAsync<JsonElement>("/api/me/notices");
        Assert.Equal(2, notices.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Bookings_are_filtered_by_the_local_day()
    {
        var trainer = await fixture.Trainer();
        var (member, _) = await fixture.NewMember();
        // Half past midnight in Sarajevo in winter, which is still the previous day in UTC.
        var start = new DateTimeOffset(DateTime.UtcNow.Year + 1, 1, 20, 23, 30, 0, TimeSpan.Zero);
        var slot = await Id(await trainer.PostAsJsonAsync("/api/consultations/slots",
            new { trainerId = "Trainer", startsAt = start, endsAt = start.AddMinutes(30) }));
        await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));

        async Task<int> Count(int day)
        {
            var from = new DateTimeOffset(start.Year, 1, day, 0, 0, 0, TimeSpan.FromHours(1)).UtcDateTime;
            return (await member.GetFromJsonAsync<JsonElement>(
                $"/api/consultations/bookings?from={from:O}&to={from.AddDays(1):O}")).GetProperty("total").GetInt32();
        }
        Assert.Equal(0, await Count(20));
        Assert.Equal(1, await Count(21));
        Assert.Equal(0, await Count(22));
    }

    [Theory, InlineData(3), InlineData(4)]
    public async Task Closed_booking_keeps_history_but_rejects_messages(int status)
    {
        var trainer = await fixture.Trainer();
        var (member, _) = await fixture.NewMember();
        var start = DateTimeOffset.UtcNow.AddDays(10 + status);
        var slot = await Id(await trainer.PostAsJsonAsync("/api/consultations/slots",
            new { trainerId = "Trainer", startsAt = start, endsAt = start.AddMinutes(30) }));
        var booking = await Id(await member.PostAsJsonAsync("/api/consultations/bookings", new { slotId = slot }));
        var messages = $"/api/consultations/bookings/{booking}/messages";
        await Id(await member.PostAsJsonAsync(messages, new { body = "Zdravo" }));
        await trainer.PutAsJsonAsync($"/api/consultations/bookings/{booking}/status", new { status, reason = "Zauzeto" });

        foreach (var sender in new[] { member, trainer })
            Assert.Equal(HttpStatusCode.Conflict, (await sender.PostAsJsonAsync(messages, new { body = "Opet" })).StatusCode);
        var history = await member.GetFromJsonAsync<JsonElement>(messages);
        Assert.Equal(1, history.GetProperty("total").GetInt32());
    }
}
