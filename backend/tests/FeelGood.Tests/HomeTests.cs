using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class HomeTests(ApiFixture fixture)
{
    [Fact]
    public async Task Home_shows_today_the_week_and_the_change_this_month()
    {
        var (member, name) = await fixture.NewMember();
        var empty = await member.GetFromJsonAsync<JsonElement>("/api/me/home");
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("weightChange").ValueKind);
        Assert.Equal(7, empty.GetProperty("water").GetArrayLength());

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var month = new DateOnly(today.Year, today.Month, 1);
        async Task Add(DateOnly day, ProgressMetric metric, decimal value) => (await member.PostAsJsonAsync("/api/me/progress",
            new { day, metric, value, heightCm = metric == ProgressMetric.Weight ? 170 : (int?)null })).EnsureSuccessStatusCode();
        await Add(month.AddDays(-40), ProgressMetric.Weight, 90);
        await Add(month.AddDays(-1), ProgressMetric.Weight, 82.5m);
        await Add(today, ProgressMetric.Weight, 81);
        await Add(today, ProgressMetric.Water, 500);
        await Add(today, ProgressMetric.Water, 250);
        await Add(today.AddDays(-6), ProgressMetric.Water, 1000);
        await Add(today.AddDays(-7), ProgressMetric.Water, 9000);

        var home = await member.GetFromJsonAsync<JsonElement>($"/api/me/home?day={today:yyyy-MM-dd}");
        Assert.Equal(-1.5m, home.GetProperty("weightChange").GetDecimal());
        Assert.Equal(750, home.GetProperty("waterMl").GetDecimal());
        Assert.Equal([1000, 0, 0, 0, 0, 0, 750], home.GetProperty("water").EnumerateArray().Select(x => x.GetProperty("value").GetDecimal()));
        Assert.Equal(HttpStatusCode.BadRequest, (await member.GetAsync("/api/me/home?day=2020-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await fixture.Admin()).GetAsync("/api/me/home")).StatusCode);
    }

    [Fact]
    public async Task Home_lists_only_the_next_open_consultations()
    {
        var (member, name) = await fixture.NewMember();
        await fixture.Database(async db =>
        {
            var id = await db.Accounts.Where(x => x.Username == name).Select(x => x.Id).SingleAsync();
            var start = DateTime.UtcNow.AddDays(400).AddMinutes(Random.Shared.Next(100000));
            void Book(DateTime at, BookingStatus status) => db.ConsultationBookings.Add(new()
            {
                MemberId = id, Status = status, Slot = new() { TrainerId = "Trainer", StartsAt = at, EndsAt = at.AddMinutes(5) }
            });
            Book(DateTime.UtcNow.AddDays(-400), BookingStatus.Confirmed);
            Book(start.AddHours(2), BookingStatus.Pending);
            Book(start.AddHours(1), BookingStatus.Confirmed);
            Book(start, BookingStatus.Cancelled);
            return await db.SaveChangesAsync();
        });
        var home = await member.GetFromJsonAsync<JsonElement>("/api/me/home");
        Assert.Equal([2, 1], home.GetProperty("consultations").EnumerateArray().Select(x => x.GetProperty("status").GetInt32()));
    }

    [Fact]
    public async Task Demo_data_is_added_once()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("TEST_DATABASE_SERVER")!)
        {
            Database = $"feelgood_demo_{Guid.NewGuid():N}", Pooling = false
        };
        await using var db = new FeelGoodDb(new DbContextOptionsBuilder<FeelGoodDb>().UseNpgsql(connection.ConnectionString).Options);
        await db.Database.MigrateAsync();
        try
        {
            Assert.True(await DemoData.Seed(db, _ => "hash"));
            var accounts = await db.Accounts.CountAsync();
            Assert.False(await DemoData.Seed(db, _ => "hash"));
            Assert.Equal(accounts, await db.Accounts.CountAsync());
            Assert.Equal(10, accounts);
            Assert.Equal(0, await db.Payments.CountAsync());
            Assert.Equal(await db.Workouts.CountAsync() + await db.NutritionPlans.CountAsync(), await db.ContentImages.CountAsync());

            // The same trainer is never in two places at once.
            var slots = await db.ConsultationSlots.AsNoTracking().OrderBy(x => x.TrainerId).ThenBy(x => x.StartsAt).ToListAsync();
            Assert.All(slots.Zip(slots.Skip(1)).Where(x => x.First.TrainerId == x.Second.TrainerId),
                x => Assert.True(x.First.EndsAt <= x.Second.StartsAt));
            Assert.True(await db.ConsultationBookings.CountAsync(x => x.Status == BookingStatus.Completed) >= 15);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
