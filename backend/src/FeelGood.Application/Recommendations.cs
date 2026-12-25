using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record RecommendationDto(int Id, CatalogKind Kind, string Name, string Reason, double? Rating, bool Premium,
    DateTime? ImageUpdatedAt = null);

/// <summary>What the member told us or did. Every part is optional.</summary>
/// <param name="AdultBmi">Only for adults, because the limits used here do not apply to children.</param>
/// <param name="LoggedWorkouts">Number of all logged workouts; a rough measure of experience.</param>
/// <param name="WorkoutTypes">How often each type, by its id, was recently logged or followed.</param>
public sealed record MemberSignals(string Interests, int? GoalId, decimal? AdultBmi, int LoggedWorkouts,
    IReadOnlyDictionary<int, int> WorkoutTypes, IReadOnlyDictionary<int, int> DietTypes);

/// <summary>An entry of a list that administrators maintain.</summary>
public sealed record Choice(int Id, string Name, BmiEffect BmiEffect = BmiEffect.None);

/// <param name="Text">The name and, unless the content is locked for the member, its description.</param>
/// <param name="MyScore">The member's own rating.</param>
public sealed record RecommendationContent(int Id, CatalogKind Kind, string Name, string Text, bool Premium, bool Following,
    Choice? Goal, Choice? Type, WorkoutDifficulty? Difficulty, Choice? Diet, int? DailyCalories,
    int Votes, double? Average, short? MyScore, int Enrolled, DateTime? ImageUpdatedAt = null);

/// <summary>The most points each signal can give. Administrators can change them.</summary>
public sealed record RecommendationWeights(double Interest = 3, double Goal = 3, double Activity = 2, double Rating = 1.5,
    double Bmi = 1.5, double Level = 1, double Popularity = 0.5);

/// <summary>
/// Content-based filtering with weighted scores: the member's profile is compared with the attributes of each item.
/// Without any signals the most popular and best rated content is offered.
/// </summary>
public static class Recommender
{
    public static IReadOnlyList<RecommendationDto> Rank(MemberSignals member, IReadOnlyList<RecommendationContent> content, int count,
        RecommendationWeights? weights = null)
    {
        weights ??= new();
        var interests = Words(member.Interests);
        return content
            // Followed content is already known, and low ratings mean "not for me".
            .Where(x => !x.Following && (x.MyScore is null || x.MyScore >= 3))
            .Select(x =>
            {
                var signals = Signals(member, weights, interests, x, content).ToList();
                var popularity = Popularity(x);
                var reasons = signals.Where(s => s.Score > 0.2 && s.Reason is not null)
                    .OrderByDescending(s => s.Score).Take(2).Select(s => s.Reason);
                var reason = string.Join(" ", reasons);
                return (Item: x, Score: signals.Sum(s => s.Score) + weights.Popularity * popularity,
                    Reason: reason.Length > 0 ? reason : PopularityReason(x));
            })
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Item.Votes).ThenBy(x => x.Item.Id).Take(count)
            .Select(x => new RecommendationDto(x.Item.Id, x.Item.Kind, x.Item.Name, x.Reason, x.Item.Average, x.Item.Premium, x.Item.ImageUpdatedAt))
            .ToList();
    }

    private static IEnumerable<(double Score, string? Reason)> Signals(MemberSignals member, RecommendationWeights weights,
        IReadOnlyList<string> interests, RecommendationContent item, IReadOnlyList<RecommendationContent> all)
    {
        var category = item.Type is { Id: not WorkoutType.Other } type ? type.Name : item.Diet is { Id: not DietType.Other } diet ? diet.Name : null;

        var words = Words($"{item.Text} {category} {item.Goal?.Name}");
        var matches = interests.Where(interest => words.Any(word => SameWord(interest, word))).Take(3).ToList();
        if (matches.Count > 0)
            yield return (weights.Interest * matches.Count / 3, $"Podudara se s interesima: {string.Join(", ", matches)}.");

        var underweight = member.AdultBmi < 18.5m;
        // Losing more weight is never suggested to an underweight member, whatever goal is chosen.
        if (item.Goal is { } goal && goal.Id == member.GoalId && !(underweight && goal.BmiEffect == BmiEffect.LoseWeight))
            yield return (weights.Goal, $"Odgovara vašem cilju: {goal.Name}.");

        if (Bmi(member.AdultBmi, item) is var bmi and not 0)
            yield return (weights.Bmi * bmi, "Prilagođeno vašem BMI-ju.");

        var (mine, total) = item.Type is { } t
            ? (member.WorkoutTypes.GetValueOrDefault(t.Id), member.WorkoutTypes.Values.Sum())
            : (item.Diet is { } d ? member.DietTypes.GetValueOrDefault(d.Id) : 0, member.DietTypes.Values.Sum());
        if (category is not null && mine > 0)
            yield return (weights.Activity * mine / total, item.Kind == CatalogKind.Workout
                ? $"Slično treninzima koje radite: {category}." : $"Slično planovima koje pratite: {category}.");

        if (category is not null)
        {
            var scores = all.Where(x => x.Id != item.Id && x.MyScore is not null && x.Type?.Id == item.Type?.Id && x.Diet?.Id == item.Diet?.Id)
                .Select(x => (x.MyScore!.Value - 3) / 2.0).ToList();
            if (scores.Count > 0) yield return (weights.Rating * scores.Average(), "Slično sadržaju koji ste visoko ocijenili.");
        }

        if (item.Difficulty is { } difficulty && member.LoggedWorkouts > 0)
        {
            var level = member.LoggedWorkouts < 10 ? 1 : member.LoggedWorkouts < 40 ? 2 : 3;
            yield return (weights.Level * (1 - Math.Abs((int)difficulty - level)), null);
        }
    }

    /// <summary>From -1 (unsuitable) to 1 (suitable).</summary>
    private static double Bmi(decimal? bmi, RecommendationContent item) => bmi switch
    {
        < 18.5m when item.Goal?.BmiEffect == BmiEffect.LoseWeight || item.DailyCalories < 1800 => -1,
        < 18.5m when item.Goal?.BmiEffect == BmiEffect.GainWeight || item.Type?.BmiEffect == BmiEffect.GainWeight || item.DailyCalories >= 2200 => 1,
        >= 25 when item.Goal?.BmiEffect == BmiEffect.LoseWeight => 1,
        >= 25 when item.Type?.BmiEffect == BmiEffect.LoseWeight || item.DailyCalories is >= 1500 and <= 2000 => 0.5,
        _ => 0
    };

    /// <summary>From 0 to 1. A few votes or followers change it only slightly.</summary>
    private static double Popularity(RecommendationContent item)
    {
        const int assumedVotes = 3;
        const double assumedScore = 3;
        var rating = ((item.Average ?? 0) * item.Votes + assumedScore * assumedVotes) / (item.Votes + assumedVotes);
        return 0.7 * (rating - 1) / 4 + 0.3 * item.Enrolled / (item.Enrolled + 5.0);
    }

    private static string PopularityReason(RecommendationContent item) =>
        item.Votes > 0 ? string.Create(CultureInfo.InvariantCulture, $"Prosječna ocjena {item.Average:0.0}").Replace('.', ',') +
                $" / 5 (broj ocjena: {item.Votes})."
            : item.Enrolled > 0 ? $"Popularno među članovima (upisano: {item.Enrolled})."
            : "Dostupno u katalogu; još nema ocjena.";

    private static List<string> Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]{3,}")
        .Select(m => m.Value).Distinct().ToList();

    /// <summary>Accepts different endings ("snaga", "snage") and missing diacritics ("povrce").</summary>
    private static bool SameWord(string first, string second)
    {
        var (a, b) = (Plain(first), Plain(second));
        var common = a.Zip(b).TakeWhile(x => x.First == x.Second).Count();
        var tail = Math.Max(a.Length, b.Length) - common;
        return tail == 0 || common >= 3 && tail <= 1 || common >= 4 && tail <= 2 || common >= 6 && tail <= 3;
    }

    private static string Plain(string word) => string.Concat(word.Replace('đ', 'd').Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
