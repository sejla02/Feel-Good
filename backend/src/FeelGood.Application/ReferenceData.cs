using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public enum ReferenceKind { WorkoutTypes = 1, DietTypes, Goals, Specialties }

/// <param name="BmiEffect">Null for lists that recommendations do not compare with the BMI.</param>
/// <param name="Removable">False while other records use the entry or it is the default choice.</param>
public sealed record ReferenceDto(int Id, string Name, BmiEffect? BmiEffect, bool Removable);

public sealed record ReferenceInput([Required, StringLength(80)] string Name,
    [EnumDataType(typeof(BmiEffect))] BmiEffect? BmiEffect = null);
