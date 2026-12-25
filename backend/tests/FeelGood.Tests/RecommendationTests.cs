using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FeelGood.Application;
using FeelGood.Domain;

namespace FeelGood.Tests;

public sealed class RecommenderTests
{
    private static readonly MemberSignals Nobody =
        new("", null, null, 0, new Dictionary<int, int>(), new Dictionary<int, int>());
    private static readonly Choice Cardio = new(2, "Kardio", BmiEffect.LoseWeight), Hiit = new(3, "HIIT"), Yoga = new(5, "Joga"),
        LoseWeight = new(1, "Smanjiti težinu", BmiEffect.LoseWeight), BuildMuscle = new(2, "Povećati mišićnu masu", BmiEffect.GainWeight),
        KeepFit = new(3, "Održati kondiciju");

    private static RecommendationContent Workout(int id, Choice? type = null, Choice? goal = null) =>
        new(id, CatalogKind.Workout, "W" + id, "W" + id, false, false, goal, type ?? new(WorkoutType.Other, "Ostalo"), WorkoutDifficulty.Beginner, null, null, 0, null, null, 0);

    private static RecommendationContent Plan(int id, int calories, Choice? goal = null) =>
        new(id, CatalogKind.Nutrition, "P" + id, "P" + id, false, false, goal, null, null, new(DietType.Other, "Ostalo"), calories, 0, null, null, 0);

    private static int[] Ids(MemberSignals member, params RecommendationContent[] content) =>
        Recommender.Rank(member, content, 10).Select(x => x.Id).ToArray();

    [Fact]
    public void New_member_gets_popular_and_well_rated_content()
    {
        var one = Workout(1) with { Votes = 1, Average = 5 };
        var many = Workout(2) with { Votes = 40, Average = 4.8 };
        var followed = Workout(3) with { Enrolled = 9 };
        var poor = Workout(4) with { Votes = 10, Average = 1.5 };
        var followedOnce = Workout(5) with { Enrolled = 1 };
        // Many good votes, then nine followers, then a single top vote, then a single follower.
        Assert.Equal([2, 3, 1, 5, 4], Ids(Nobody, poor, one, followed, followedOnce, many));
        Assert.Equal("Prosječna ocjena 4,8 / 5 (broj ocjena: 40).", Recommender.Rank(Nobody, [many], 1)[0].Reason);
    }

    [Fact]
    public void Goal_activity_and_ratings_change_the_order_and_are_explained()
    {
        var goal = Recommender.Rank(Nobody with { GoalId = BuildMuscle.Id },
            [Workout(1, goal: KeepFit), Workout(2, goal: BuildMuscle)], 5);
        Assert.Equal(2, goal[0].Id);
        Assert.Equal("Odgovara vašem cilju: Povećati mišićnu masu.", goal[0].Reason);

        var active = Nobody with { LoggedWorkouts = 4, WorkoutTypes = new Dictionary<int, int> { [Yoga.Id] = 3, [Cardio.Id] = 1 } };
        Assert.Equal([3, 2, 1], Ids(active, Workout(1, Hiit), Workout(2, Cardio), Workout(3, Yoga)));

        var disliked = Workout(1, Hiit) with { MyScore = 1 };
        var liked = Workout(2, Yoga) with { MyScore = 5 };
        Assert.Equal([4, 2, 5, 3], Ids(Nobody, disliked, liked, Workout(3, Hiit), Workout(4, Yoga), Workout(5)));
        Assert.DoesNotContain(7, Ids(Nobody, Workout(6), Workout(7) with { Following = true }));
    }

    [Theory]
    [InlineData("snaga", "Osnove snage", true)]
    [InlineData("povrce", "Riba i povrće", true)]
    [InlineData("vježbanje", "Vježba za leđa", true)]
    [InlineData("trening", "Trenutno stanje", false)]
    [InlineData("voda", "Voće", false)]
    public void Interests_accept_word_endings(string interest, string text, bool match)
    {
        var reason = Recommender.Rank(Nobody with { Interests = interest }, [Workout(1) with { Text = text }], 1)[0].Reason;
        Assert.Equal(match, reason == $"Podudara se s interesima: {interest}.");
    }

    [Fact]
    public void Underweight_member_is_not_offered_weight_loss()
    {
        var member = Nobody with { GoalId = LoseWeight.Id, AdultBmi = 17 };
        var ranked = Recommender.Rank(member, [Plan(1, 1500, LoseWeight), Plan(2, 2500), Plan(3, 2000)], 5);
        Assert.Equal([2, 3, 1], ranked.Select(x => x.Id));
        Assert.DoesNotContain("cilju", ranked[2].Reason);
        Assert.Equal([1, 3, 2], Ids(member with { AdultBmi = 28 }, Plan(1, 1500, LoseWeight), Plan(2, 2500), Plan(3, 2000)));
    }

    [Fact]
    public void Experienced_member_gets_harder_workouts()
    {
        var hard = Workout(2) with { Difficulty = WorkoutDifficulty.Advanced };
        Assert.Equal([1, 2], Ids(Nobody with { LoggedWorkouts = 2 }, hard, Workout(1)));
        Assert.Equal([2, 1], Ids(Nobody with { LoggedWorkouts = 60 }, hard, Workout(1)));
    }
}

[Collection("api")]
public sealed class RecommendationTests(ApiFixture fixture)
{
    [Fact]
    public async Task Recommendations_use_saved_profile_weight_and_activity()
    {
        var admin = await fixture.Admin();
        var word = "zz" + string.Concat(Guid.NewGuid().ToString("N")[..12].Select(c => (char)('a' + c % 26)));
        async Task<int> Add(object data) =>
            (await (await admin.PostAsJsonAsync("/api/workouts", data)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var target = await Add(new { name = "Cilj", description = word, durationMinutes = 20, published = true, typeId = 5, goalId = 1 });
        var locked = await Add(new { name = "Zaključano", description = word, durationMinutes = 20, published = true, premium = true });

        var (member, _) = await fixture.NewMember(new { goalId = 1 });
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        await member.PostAsJsonAsync("/api/me/progress", new { day = today, metric = 3, value = 95, heightCm = 175 });
        await member.PostAsJsonAsync("/api/me/activity/logs", new { name = "Joga", typeId = 5, day = today, durationMinutes = 20 });
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync("/api/me/recommendations/interests", new { interests = word })).StatusCode);

        async Task<JsonElement[]> Items() => (await member.GetFromJsonAsync<JsonElement>("/api/me/recommendations"))
            .GetProperty("items").EnumerateArray().Where(x => x.GetProperty("kind").GetInt32() == 1).ToArray();
        var items = await Items();
        Assert.Equal(target, items[0].GetProperty("id").GetInt32());
        Assert.Contains("cilju", items[0].GetProperty("reason").GetString());
        // The word occurs only in the description, which this member may not read.
        Assert.DoesNotContain(items, x => x.GetProperty("id").GetInt32() == locked && x.GetProperty("reason").GetString()!.Contains(word));

        await member.PostAsJsonAsync("/api/me/activity/enrollments", new { kind = 1, contentId = target });
        Assert.DoesNotContain(await Items(), x => x.GetProperty("id").GetInt32() == target);
    }
}
