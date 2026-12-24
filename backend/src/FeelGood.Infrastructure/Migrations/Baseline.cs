using Microsoft.EntityFrameworkCore.Migrations;

namespace FeelGood.Infrastructure.Migrations;

// Introduces the EF model snapshot. The tables already exist, so this only aligns the
// key and index names written by hand in earlier migrations with the names EF expects.
public sealed partial class Baseline : Migration
{
    private static readonly string[] RawTables =
    [
        "ConsultationSlots", "ConsultationBookings", "BookingChanges", "MemberNotices",
        "ConsultationMessages", "RecommendationPreferences", "ContentRatings"
    ];

    private static readonly (string Table, string Column, string Principal)[] ForeignKeys =
    [
        ("ConsultationSlots", "TrainerId", "Accounts"),
        ("ConsultationBookings", "SlotId", "ConsultationSlots"),
        ("ConsultationBookings", "MemberId", "Accounts"),
        ("BookingChanges", "ConsultationBookingId", "ConsultationBookings"),
        ("BookingChanges", "ActorId", "Accounts"),
        ("MemberNotices", "OwnerId", "Accounts"),
        ("ConsultationMessages", "BookingId", "ConsultationBookings"),
        ("ConsultationMessages", "SenderId", "Accounts"),
        ("RecommendationPreferences", "AccountId", "Accounts"),
        ("ContentRatings", "AccountId", "Accounts"),
        ("ContentRatings", "WorkoutId", "Workouts"),
        ("ContentRatings", "NutritionPlanId", "NutritionPlans")
    ];

    private static readonly (string Table, string Before, string After)[] Indexes =
    [
        ("ConsultationSlots", "ConsultationSlots_TrainerId_StartsAt_idx", "IX_ConsultationSlots_TrainerId_StartsAt"),
        ("ConsultationBookings", "IX_ConsultationBookings_OpenSlot", "IX_ConsultationBookings_SlotId"),
        ("ConsultationBookings", "ConsultationBookings_MemberId_idx", "IX_ConsultationBookings_MemberId"),
        ("BookingChanges", "BookingChanges_ConsultationBookingId_idx", "IX_BookingChanges_ConsultationBookingId"),
        ("MemberNotices", "MemberNotices_OwnerId_At_idx", "IX_MemberNotices_OwnerId_At"),
        ("ConsultationMessages", "ConsultationMessages_BookingId_SentAt_idx", "IX_ConsultationMessages_BookingId_SentAt"),
        ("ContentRatings", "ContentRatings_WorkoutId_idx", "IX_ContentRatings_WorkoutId"),
        ("ContentRatings", "ContentRatings_NutritionPlanId_idx", "IX_ContentRatings_NutritionPlanId")
    ];

    protected override void Up(MigrationBuilder builder)
    {
        foreach (var table in RawTables)
            RenameConstraint(builder, table, $"{table}_pkey", $"PK_{table}");
        foreach (var (table, column, principal) in ForeignKeys)
            RenameConstraint(builder, table, $"{table}_{column}_fkey", $"FK_{table}_{principal}_{column}");
        foreach (var (table, before, after) in Indexes)
            builder.RenameIndex(before, after, table);

        // EF models these as unique indexes, not constraints.
        foreach (var column in new[] { "WorkoutId", "NutritionPlanId" })
        {
            builder.DropUniqueConstraint($"ContentRatings_AccountId_{column}_key", "ContentRatings");
            builder.CreateIndex($"IX_ContentRatings_AccountId_{column}", "ContentRatings",
                new[] { "AccountId", column }, unique: true);
        }

        builder.CreateIndex("IX_BookingChanges_ActorId", "BookingChanges", "ActorId");
        builder.CreateIndex("IX_ConsultationMessages_SenderId", "ConsultationMessages", "SenderId");
    }

    protected override void Down(MigrationBuilder builder)
    {
        builder.DropIndex("IX_ConsultationMessages_SenderId", "ConsultationMessages");
        builder.DropIndex("IX_BookingChanges_ActorId", "BookingChanges");

        foreach (var column in new[] { "WorkoutId", "NutritionPlanId" })
        {
            builder.DropIndex($"IX_ContentRatings_AccountId_{column}", "ContentRatings");
            builder.AddUniqueConstraint($"ContentRatings_AccountId_{column}_key", "ContentRatings",
                new[] { "AccountId", column });
        }

        foreach (var (table, before, after) in Indexes)
            builder.RenameIndex(after, before, table);
        foreach (var (table, column, principal) in ForeignKeys)
            RenameConstraint(builder, table, $"FK_{table}_{principal}_{column}", $"{table}_{column}_fkey");
        foreach (var table in RawTables)
            RenameConstraint(builder, table, $"PK_{table}", $"{table}_pkey");
    }

    private static void RenameConstraint(MigrationBuilder builder, string table, string before, string after) =>
        builder.Sql($"""ALTER TABLE "{table}" RENAME CONSTRAINT "{before}" TO "{after}";""");
}
