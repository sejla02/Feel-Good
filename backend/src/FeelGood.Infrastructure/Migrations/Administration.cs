using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeelGood.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Administration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "HiddenAt",
                table: "ContentRatings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RatedAt",
                table: "ContentRatings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "ConsultationSlots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    PremiumSales = table.Column<bool>(type: "boolean", nullable: false),
                    ConsultationNotices = table.Column<bool>(type: "boolean", nullable: false),
                    PaymentNotices = table.Column<bool>(type: "boolean", nullable: false),
                    RecommendationsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    RecommendationsPerKind = table.Column<int>(type: "integer", nullable: false),
                    InterestWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    GoalWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    ActivityWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    RatingWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    BmiWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    LevelWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    PopularityWeight = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Id);
                    table.CheckConstraint("CK_PlatformSettings_Count", "\"RecommendationsPerKind\" BETWEEN 1 AND 10");
                    table.CheckConstraint("CK_PlatformSettings_Single", "\"Id\" = 1");
                    table.CheckConstraint("CK_PlatformSettings_Weights", "\"InterestWeight\" BETWEEN 0 AND 5 AND \"GoalWeight\" BETWEEN 0 AND 5 AND \"ActivityWeight\" BETWEEN 0 AND 5 AND \"RatingWeight\" BETWEEN 0 AND 5 AND \"BmiWeight\" BETWEEN 0 AND 5 AND \"LevelWeight\" BETWEEN 0 AND 5 AND \"PopularityWeight\" BETWEEN 0 AND 5");
                });

            // The starting values keep the application working as it did before.
            migrationBuilder.Sql("""
                INSERT INTO "PlatformSettings" ("Id","PremiumSales","ConsultationNotices","PaymentNotices","RecommendationsEnabled",
                    "RecommendationsPerKind","InterestWeight","GoalWeight","ActivityWeight","RatingWeight","BmiWeight","LevelWeight",
                    "PopularityWeight","UpdatedAt")
                VALUES (1,TRUE,TRUE,TRUE,TRUE,3,3,3,2,1.5,1.5,1,0.5,now());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "HiddenAt",
                table: "ContentRatings");

            migrationBuilder.DropColumn(
                name: "RatedAt",
                table: "ContentRatings");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "ConsultationSlots");
        }
    }
}
