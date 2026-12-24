using System.ComponentModel.DataAnnotations;
using FeelGood.Domain;

namespace FeelGood.Application;

public sealed record PlatformSettingsDto(
    bool PremiumSales, bool ConsultationNotices, bool PaymentNotices, bool ContentNotices, bool RecommendationsEnabled,
    [Range(1, 10)] int RecommendationsPerKind,
    [Range(0.0, 5.0)] decimal InterestWeight,
    [Range(0.0, 5.0)] decimal GoalWeight,
    [Range(0.0, 5.0)] decimal ActivityWeight,
    [Range(0.0, 5.0)] decimal RatingWeight,
    [Range(0.0, 5.0)] decimal BmiWeight,
    [Range(0.0, 5.0)] decimal LevelWeight,
    [Range(0.0, 5.0)] decimal PopularityWeight);

/// <param name="Memberships">Memberships sold in the month, including those refunded later.</param>
/// <param name="Revenue">Payments received in the month, without those refunded later.</param>
public sealed record MonthStats(int Year, int Month, int NewMembers, int Bookings, int Memberships, decimal Revenue);

/// <param name="ActiveMembers">Members who used the application in the last 30 days.</param>
/// <param name="Revenue">All payments that were not refunded.</param>
public sealed record DashboardDto(int Members, int ActiveMembers, int ActiveMemberships, int PendingBookings,
    int UpcomingBookings, int CompletedBookings, decimal Revenue, decimal Refunded, int OpenRefunds,
    IReadOnlyList<MonthStats> Months);

public sealed record RatingDto(int Id, CatalogKind Kind, string Content, string MemberName, string Username, short Score,
    DateTime? RatedAt, bool Hidden);
public sealed record HiddenInput(bool Hidden);

public enum HistoryKind { Workout = 1, Program, Consultation, Payment, Rating }
public sealed record HistoryItem(HistoryKind Kind, string Title, DateTime At);
public sealed record AccountHistory(DateTime CreatedAt, DateTime? LastActiveAt, DateTime? PremiumUntil, int Workouts,
    int Programs, int Consultations, int Payments, int Ratings, IReadOnlyList<HistoryItem> Recent);

public sealed record NewAccountInput(
    [Required, RegularExpression("^[a-zA-Z0-9_.-]{3,32}$")] string Username,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80)] string FirstName,
    [Required, StringLength(80)] string LastName,
    [Required, StringLength(128, MinimumLength = 12)] string Password,
    [Required, AllowedValues(AccountRoles.Member, AccountRoles.Trainer)] string Role,
    [EnumDataType(typeof(TrainerSpecialty))] TrainerSpecialty? Specialty);

public sealed record EditAccountInput(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80)] string FirstName,
    [Required, StringLength(80)] string LastName,
    [EnumDataType(typeof(TrainerSpecialty))] TrainerSpecialty? Specialty);

public sealed class AdministrationProblem(string message) : Exception(message);
