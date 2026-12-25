namespace FeelGood.Domain;

/// <summary>An entry of a list that administrators maintain, such as workout types.</summary>
public abstract class ReferenceItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>Tells recommendations whom an entry suits according to the member's BMI.</summary>
public enum BmiEffect { None, LoseWeight, GainWeight }

public interface IBmiRelevant
{
    BmiEffect BmiEffect { get; set; }
}

public sealed class WorkoutType : ReferenceItem, IBmiRelevant
{
    /// <summary>Used when no type is chosen. It says nothing about the content, so recommendations ignore it.</summary>
    public const int Other = 6;
    public BmiEffect BmiEffect { get; set; }
}

public sealed class DietType : ReferenceItem
{
    /// <inheritdoc cref="WorkoutType.Other"/>
    public const int Other = 7;
}

public sealed class FitnessGoal : ReferenceItem, IBmiRelevant
{
    public BmiEffect BmiEffect { get; set; }
}

public sealed class TrainerSpecialty : ReferenceItem;
