using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace FeelGood.API;

/// <summary>Bosnian names and messages for the validation attributes used by the input models.</summary>
public sealed class BosnianValidation : IDisplayMetadataProvider, IValidationMetadataProvider
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Username"] = "Korisničko ime", ["Password"] = "Lozinka", ["Email"] = "Email",
        ["FirstName"] = "Ime", ["LastName"] = "Prezime", ["BirthDate"] = "Datum rođenja",
        ["GoalId"] = "Cilj", ["Sex"] = "Spol", ["HeightCm"] = "Visina", ["WeightKg"] = "Težina",
        ["Name"] = "Naziv", ["Description"] = "Opis", ["DurationMinutes"] = "Trajanje u minutama",
        ["DurationDays"] = "Trajanje u danima", ["DailyCalories"] = "Dnevni unos kalorija",
        ["MealSchedule"] = "Raspored obroka", ["TrainerId"] = "Trener", ["SlotId"] = "Termin",
        ["Reason"] = "Razlog", ["Body"] = "Poruka", ["Interests"] = "Interesi", ["Score"] = "Ocjena",
        ["TypeId"] = "Vrsta", ["Difficulty"] = "Nivo", ["DietTypeId"] = "Vrsta ishrane", ["Calories"] = "Kalorije",
        ["Kind"] = "Vrsta sadržaja", ["ContentId"] = "Sadržaj", ["Day"] = "Datum",
        ["Price"] = "Cijena", ["Note"] = "Napomena", ["PlanId"] = "Članarina",
        ["Meals"] = "Obroci", ["ProteinG"] = "Proteini", ["CarbsG"] = "Ugljikohidrati", ["FatG"] = "Masti",
        ["Login"] = "Korisničko ime ili email", ["Code"] = "Kod", ["CurrentPassword"] = "Trenutna lozinka",
        ["NewPassword"] = "Nova lozinka", ["Role"] = "Uloga", ["SpecialtyId"] = "Specijalnost", ["RecommendationsPerKind"] = "Broj preporuka",
        ["InterestWeight"] = "Interesi", ["GoalWeight"] = "Cilj", ["ActivityWeight"] = "Aktivnost",
        ["RatingWeight"] = "Ocjene", ["BmiWeight"] = "BMI", ["LevelWeight"] = "Nivo", ["PopularityWeight"] = "Popularnost",
        ["BmiEffect"] = "Preporuka prema BMI-ju", ["Search"] = "Pretraga", ["Page"] = "Stranica", ["Size"] = "Broj zapisa"
    };

    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.Name is { } name && Names.TryGetValue(name, out var translated))
            context.DisplayMetadata.DisplayName = () => translated;
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var rule in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (rule.ErrorMessage is not null) continue;
            rule.ErrorMessage = rule switch
            {
                RequiredAttribute => "Polje „{0}“ je obavezno.",
                StringLengthAttribute { MinimumLength: > 0 } => "Polje „{0}“ mora imati od {2} do {1} znakova.",
                StringLengthAttribute => "Polje „{0}“ može imati najviše {1} znakova.",
                MaxLengthAttribute => "Polje „{0}“ može imati najviše {1} stavki.",
                RangeAttribute => "Polje „{0}“ mora biti između {1} i {2}.",
                EmailAddressAttribute => "Unesite valjanu email adresu.",
                _ => "Polje „{0}“ nije ispravno."
            };
        }
    }
}
