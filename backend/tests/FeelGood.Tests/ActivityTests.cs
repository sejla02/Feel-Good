using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class ActivityTests(ApiFixture fixture)
{
    private const string Route = "/api/me/activity";
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    private static async Task<int> Id(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<int> Content(HttpClient admin, int kind) => await Id(kind == 1
        ? await admin.PostAsJsonAsync("/api/workouts",
            new { name = "Aktivnost", description = "Opis", durationMinutes = 30, published = true, typeId = 2 })
        : await admin.PostAsJsonAsync("/api/nutrition-plans",
            new { name = "Aktivnost", description = "Opis", durationDays = 7, dailyCalories = 2000, mealSchedule = "Obroci", published = true }));

    private static Task<HttpResponseMessage> Enroll(HttpClient client, int kind, int contentId) =>
        client.PostAsJsonAsync(Route + "/enrollments", new { kind, contentId });

    [Theory, InlineData(1), InlineData(2)]
    public async Task Enrollment_is_unique_while_open_and_counted(int kind)
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var (other, _) = await fixture.NewMember();
        var content = await Content(admin, kind);
        var url = $"/api/{(kind == 1 ? "workouts" : "nutrition-plans")}/{content}";

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Enroll(member, kind, content)));
        Assert.Equal(3, attempts.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var id = await Id(attempts.Single(r => r.StatusCode == HttpStatusCode.Created));
        await Id(await Enroll(other, kind, content));
        await member.PutAsJsonAsync($"/api/me/recommendations/ratings/{kind}/{content}", new { score = 4 });
        var item = await admin.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(2, item.GetProperty("enrolled").GetInt32());
        Assert.Equal(4, item.GetProperty("rating").GetDouble());

        var status = $"{Route}/enrollments/{id}/status";
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(status, new { status = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsJsonAsync(status, new { status = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync(status, new { status = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(status, new { status = 3 })).StatusCode);

        await Id(await Enroll(member, kind, content));
        async Task<int> Total(string query) =>
            (await member.GetFromJsonAsync<JsonElement>($"{Route}/enrollments?{query}")).GetProperty("total").GetInt32();
        Assert.Equal(1, await Total("active=true"));
        Assert.Equal(1, await Total("active=false"));
        Assert.Equal(2, await Total($"kind={kind}&contentId={content}"));
        Assert.Equal(0, await Total($"kind={3 - kind}"));
    }

    [Fact]
    public async Task Hidden_content_cannot_be_joined_but_followed_workout_can_be_logged()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var (other, _) = await fixture.NewMember();
        var content = await Content(admin, 1);
        await Id(await Enroll(member, 1, content));
        await admin.PutAsJsonAsync($"/api/workouts/{content}/published", new { published = false });

        Assert.Equal(HttpStatusCode.NotFound, (await Enroll(other, 1, content)).StatusCode);
        var log = new { workoutId = content, day = Today, durationMinutes = 30 };
        await Id(await member.PostAsJsonAsync(Route + "/logs", log));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(Route + "/logs", log)).StatusCode);

        await admin.DeleteAsync($"/api/workouts/{content}");
        var enrollments = await member.GetFromJsonAsync<JsonElement>(Route + "/enrollments");
        Assert.Equal("Aktivnost", enrollments.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Logs_keep_their_values_and_fill_the_summary()
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var (other, _) = await fixture.NewMember();
        var content = await Content(admin, 1);
        // Wednesday 2026-07-15; Monday is 13 July, Sunday 19 July.
        async Task<int> Log(object data) => await Id(await member.PostAsJsonAsync(Route + "/logs", data));
        var first = await Log(new { workoutId = content, name = "ignorisano", day = "2026-07-13", durationMinutes = 30, calories = 200 });
        await Log(new { name = "Šetnja", day = "2026-07-19", durationMinutes = 45 });
        await Log(new { name = "Trčanje", typeId = 2, day = "2026-07-12", durationMinutes = 20, calories = 150 });
        await Log(new { name = "Prošli mjesec", day = "2026-06-30", durationMinutes = 99 });
        await admin.PutAsJsonAsync($"/api/workouts/{content}",
            new { name = "Promijenjeno", description = "Opis", durationMinutes = 90, published = true, typeId = 5 });

        var logs = (await member.GetFromJsonAsync<JsonElement>(Route + "/logs")).GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(["Šetnja", "Aktivnost", "Trčanje", "Prošli mjesec"], logs.Select(x => x.GetProperty("name").GetString()));
        Assert.Equal(2, logs[1].GetProperty("typeId").GetInt32());

        var summary = await member.GetFromJsonAsync<JsonElement>(Route + "/summary?day=2026-07-15");
        Assert.Equal(3, summary.GetProperty("monthWorkouts").GetInt32());
        Assert.Equal(95, summary.GetProperty("monthMinutes").GetInt32());
        Assert.Equal(350, summary.GetProperty("monthCalories").GetInt32());
        Assert.Equal([30, 0, 0, 0, 0, 0, 45],
            summary.GetProperty("week").EnumerateArray().Select(x => x.GetProperty("minutes").GetInt32()));

        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Route}/logs/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.DeleteAsync($"{Route}/logs/{first}")).StatusCode);
    }

    [Fact]
    public async Task Invalid_logs_and_other_roles_are_rejected()
    {
        var (member, _) = await fixture.NewMember();
        var future = DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd");
        foreach (var data in new object[]
        {
            new { day = Today, durationMinutes = 30 },
            new { name = "X", day = future, durationMinutes = 30 },
            new { name = "X", day = Today, durationMinutes = 0 },
            new { name = "X", day = Today, durationMinutes = 30, calories = 0 },
            new { name = "X", day = Today, durationMinutes = 30, typeId = 9 }
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await member.PostAsJsonAsync(Route + "/logs", data)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await fixture.Trainer()).GetAsync(Route + "/logs")).StatusCode);
    }
}
