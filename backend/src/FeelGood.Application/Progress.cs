using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record ProgressInput(DateOnly Day, ProgressMetric Metric, decimal Value, decimal? HeightCm)
    : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Day < new DateOnly(1900, 1, 1) || Day > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
            yield return new("Unesite datum do današnjeg dana.", [nameof(Day)]);

        var (minimum, maximum) = Metric switch
        {
            ProgressMetric.Calories => (1, 10000),
            ProgressMetric.Water => (1, 10000),
            ProgressMetric.Weight => (10, 500),
            ProgressMetric.Waist or ProgressMetric.Hips or ProgressMetric.Chest => (10, 400),
            _ => (0, 0)
        };
        if (maximum == 0)
            yield return new("Odaberite vrstu zapisa.", [nameof(Metric)]);
        else if (Value < minimum || Value > maximum || decimal.Round(Value, 2) != Value)
            yield return new($"Unesite vrijednost od {minimum} do {maximum} s najviše dvije decimale.", [nameof(Value)]);

        if (Metric == ProgressMetric.Weight && (HeightCm is null or < 50 or > 250 || decimal.Round(HeightCm.Value, 2) != HeightCm))
            yield return new("Unesite visinu od 50 do 250 cm s najviše dvije decimale.", [nameof(HeightCm)]);
        if (Metric != ProgressMetric.Weight && HeightCm is not null)
            yield return new("Visina se unosi uz težinu.", [nameof(HeightCm)]);
    }
}

public sealed record ProgressDto(int Id, DateOnly Day, ProgressMetric Metric, decimal Value, decimal? HeightCm)
{
    public decimal? Bmi => Metric == ProgressMetric.Weight && HeightCm is > 0
        ? decimal.Round(Value * 10000 / (HeightCm.Value * HeightCm.Value), 1)
        : null;
}

public sealed record DailyProgress(decimal Calories, decimal WaterMl, ProgressDto? LatestWeight);

public interface IProgress
{
    Task<DailyProgress> Summary(string owner, DateOnly day, CancellationToken ct);
    Task<Page<ProgressDto>> History(string owner, ProgressMetric? metric, int page, int size, CancellationToken ct);
    Task<ProgressDto> Add(string owner, ProgressInput input, CancellationToken ct);
    Task<bool> Delete(string owner, int id, CancellationToken ct);
}
