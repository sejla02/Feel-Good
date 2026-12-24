using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Tests;

[Collection("api")]
public sealed class ContentTests(ApiFixture fixture)
{
    private static readonly object[] TwoMeals =
    [
        new { name = "Doručak", calories = 500, proteinG = 20.5, carbsG = 70, fatG = 15 },
        new { name = "Ručak", calories = 800, proteinG = 45, carbsG = 80, fatG = 30 }
    ];

    private static async Task<JsonElement> Created(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static object Plan(string name, object? meals) => new
    {
        name, description = "Opis", durationDays = 7, dailyCalories = 2000, mealSchedule = "Tri obroka",
        dietType = 5, goal = 1, premium = true, published = true, meals
    };

    [Fact]
    public async Task Workout_details_are_stored_and_filterable()
    {
        var admin = await fixture.Admin();
        var member = await fixture.Member();
        var name = "Filter " + Guid.NewGuid().ToString("N")[..8];
        var workout = await Created(await admin.PostAsJsonAsync("/api/workouts", new
        {
            name, description = "Opis", durationMinutes = 40, published = true,
            type = 2, difficulty = 3, goal = 1, calories = 350, premium = true
        }));
        Assert.Equal(350, workout.GetProperty("calories").GetInt32());
        Assert.True(workout.GetProperty("premium").GetBoolean());

        async Task<int> Count(string filter) => (await member.GetFromJsonAsync<JsonElement>(
            $"/api/workouts?search={name}&{filter}")).GetProperty("total").GetInt32();
        Assert.Equal(1, await Count("type=2&difficulty=3&goal=1"));
        Assert.Equal(0, await Count("type=1"));
        Assert.Equal(0, await Count("difficulty=1"));
        Assert.Equal(0, await Count("goal=2"));
        Assert.Equal(HttpStatusCode.BadRequest, (await member.GetAsync("/api/workouts?type=99")).StatusCode);
    }

    [Fact]
    public async Task Meals_are_ordered_replaced_kept_and_cleared()
    {
        var admin = await fixture.Admin();
        var plan = await Created(await admin.PostAsJsonAsync("/api/nutrition-plans", Plan("Obroci", TwoMeals)));
        var url = $"/api/nutrition-plans/{plan.GetProperty("id").GetInt32()}";
        async Task<JsonElement[]> Meals() =>
            (await admin.GetFromJsonAsync<JsonElement>(url)).GetProperty("meals").EnumerateArray().ToArray();

        var meals = await Meals();
        Assert.Equal(["Doručak", "Ručak"], meals.Select(m => m.GetProperty("name").GetString()));
        Assert.Equal(20.5m, meals[0].GetProperty("proteinG").GetDecimal());

        await admin.PutAsJsonAsync(url, Plan("Obroci", null));
        Assert.Equal(2, (await Meals()).Length);
        await admin.PutAsJsonAsync(url, Plan("Obroci", TwoMeals[1..]));
        Assert.Equal("Ručak", Assert.Single(await Meals()).GetProperty("name").GetString());
        await admin.PutAsJsonAsync(url, Plan("Obroci", Array.Empty<object>()));
        Assert.Empty(await Meals());
    }

    [Fact]
    public async Task Invalid_content_is_rejected()
    {
        var admin = await fixture.Admin();
        foreach (var meals in new object[]
        {
            new[] { new { name = "", calories = 1, proteinG = 1, carbsG = 1, fatG = 1 } },
            new[] { new { name = "Obrok", calories = -1, proteinG = 1, carbsG = 1, fatG = 1 } },
            Enumerable.Repeat(TwoMeals[0], 13).ToArray()
        })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.PostAsJsonAsync("/api/nutrition-plans", Plan("Neispravno", meals))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/workouts",
            new { name = "X", description = "X", durationMinutes = 10, published = false, type = 9 })).StatusCode);
    }

    [Theory, InlineData("/api/workouts"), InlineData("/api/nutrition-plans")]
    public async Task Unpublish_hides_and_delete_removes_but_keeps_ratings(string route)
    {
        var admin = await fixture.Admin();
        var (member, _) = await fixture.NewMember();
        var nutrition = route.EndsWith("plans");
        var item = await Created(await admin.PostAsJsonAsync(route, nutrition ? Plan("Brisanje", TwoMeals)
            : new { name = "Brisanje", description = "Opis", durationMinutes = 10, published = true }));
        var url = $"{route}/{item.GetProperty("id").GetInt32()}";
        var rating = $"/api/me/recommendations/ratings/{(nutrition ? "Nutrition" : "Workout")}/{item.GetProperty("id").GetInt32()}";
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync(rating, new { score = 5 })).StatusCode);
        var ratings = await fixture.Database(db => db.ContentRatings.CountAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync(url + "/published", new { published = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(url + "/published", new { published = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(url + "/published", new { published = true })).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(url + "/published", new { published = true })).StatusCode);
        Assert.Equal(ratings, await fixture.Database(db => db.ContentRatings.CountAsync()));
        var recommended = await member.GetStringAsync("/api/me/recommendations");
        Assert.DoesNotContain("Brisanje", recommended);
    }

    [Fact]
    public async Task Demo_content_has_details()
    {
        var admin = await fixture.Admin();
        var workouts = await admin.GetFromJsonAsync<JsonElement>("/api/workouts?search=Osnove%20snage");
        Assert.Equal(1, workouts.GetProperty("items")[0].GetProperty("type").GetInt32());
        var plans = await admin.GetFromJsonAsync<JsonElement>("/api/nutrition-plans?search=Mediteranska");
        var plan = plans.GetProperty("items")[0];
        Assert.Equal(plan.GetProperty("dailyCalories").GetInt32(),
            plan.GetProperty("meals").EnumerateArray().Sum(m => m.GetProperty("calories").GetInt32()));
    }
}
