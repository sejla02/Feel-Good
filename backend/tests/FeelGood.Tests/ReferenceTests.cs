using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class ReferenceTests(ApiFixture fixture)
{
    private const string Types = "/api/reference-data/WorkoutTypes";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];

    private static async Task<JsonElement> Json(HttpClient client, string url) => await client.GetFromJsonAsync<JsonElement>(url);
    private static async Task<int> Id(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
    private static string Unique(string name) => $"{name} {Guid.NewGuid():N}"[..30];

    [Fact]
    public async Task Admin_manages_entries_and_used_ones_cannot_be_deleted()
    {
        using var admin = await fixture.Admin();
        var name = Unique("Plivanje");
        var id = await Id(await admin.PostAsJsonAsync(Types, new { name, bmiEffect = 1 }));
        foreach (var (kind, entry) in new[] { ("DietTypes", "Paleo"), ("Goals", "Izdržljivost"), ("Specialties", "Rehabilitacija") })
        {
            var other = await Id(await admin.PostAsJsonAsync($"/api/reference-data/{kind}", new { name = Unique(entry) }));
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/reference-data/{kind}/{other}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Types, new { name = " " + name.ToUpperInvariant() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"{Types}/{id}", new { name = "Kardio" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Types, new { name = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Types, new { name = "X", bmiEffect = 9 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Types}/999999", new { name = Unique("X") })).StatusCode);

        var workout = await Id(await admin.PostAsJsonAsync("/api/workouts",
            new { name = "Bazen", description = "Opis", durationMinutes = 20, published = true, typeId = id }));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"{Types}/{id}", new { name = name + "!", bmiEffect = 1 })).StatusCode);
        Assert.Equal(name + "!", (await Json(admin, $"/api/workouts/{workout}")).GetProperty("type").GetString());

        var listed = (await Json(admin, $"{Types}?search={Uri.EscapeDataString(name)}")).GetProperty("items")[0];
        Assert.Equal((false, 1), (listed.GetProperty("removable").GetBoolean(), listed.GetProperty("bmiEffect").GetInt32()));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{Types}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{Types}/6")).StatusCode);
        await admin.PutAsJsonAsync($"/api/workouts/{workout}",
            new { name = "Bazen", description = "Opis", durationMinutes = 20, published = true, typeId = 2 });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Types}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Members_only_read_entries_and_goals_are_public()
    {
        using var member = await fixture.Member();
        var page = await Json(member, Types + "?size=2&page=2");
        Assert.True(page.GetProperty("total").GetInt32() >= 6);
        Assert.Equal(["HIIT", "Mobilnost"], page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("name").GetString()));
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Types, new { name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync(Types + "/3")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await member.GetAsync("/api/reference-data/Nothing")).StatusCode);

        using var visitor = fixture.Api.CreateClient();
        Assert.True((await Json(visitor, "/api/auth/register/goals")).GetProperty("total").GetInt32() >= 4);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(Types)).StatusCode);
    }

    [Fact]
    public async Task Content_pictures_follow_the_content()
    {
        using var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var title = Unique("Slika");
        object Workout(bool published) => new { name = title, description = "Opis", durationMinutes = 20, published };
        var id = await Id(await admin.PostAsJsonAsync("/api/workouts", Workout(false)));
        var url = $"/api/content-images/Workout/{id}";

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsync(url, new ByteArrayContent(Png))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync(url, new StringContent("<svg/>"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsync("/api/content-images/Workout/999999", new ByteArrayContent(Png))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync(url, new ByteArrayContent(Png))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync(url, new ByteArrayContent(Png))).StatusCode);
        // Drafts stay hidden from members.
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(url)).StatusCode);

        await admin.PutAsJsonAsync($"/api/workouts/{id}", Workout(true));
        Assert.Equal(Png, await member.GetByteArrayAsync(url));
        Assert.Equal(JsonValueKind.String, (await Json(member, $"/api/workouts/{id}")).GetProperty("imageUpdatedAt").ValueKind);
        var notice = (await Json(member, "/api/me/notices?kind=3")).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("body").GetString()!.StartsWith(title));
        Assert.Equal((1, id), (notice.GetProperty("contentKind").GetInt32(), notice.GetProperty("contentId").GetInt32()));
        Assert.Equal(JsonValueKind.String, notice.GetProperty("imageUpdatedAt").ValueKind);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Built_in_content_has_pictures_and_payment_page_returns_to_the_app()
    {
        using var member = await fixture.Member();
        var workouts = (await Json(member, "/api/workouts?search=Mobilnost%20i%20oporavak")).GetProperty("items")[0];
        Assert.Equal(JsonValueKind.String, workouts.GetProperty("imageUpdatedAt").ValueKind);

        using var visitor = fixture.Api.CreateClient();
        Assert.Contains("href=\"feelgood://payment\"", await visitor.GetStringAsync("/api/stripe/return?paid=true"));
        Assert.Equal(1, (await Json(member, "/api/membership-plans?size=1")).GetProperty("size").GetInt32());
    }
}
