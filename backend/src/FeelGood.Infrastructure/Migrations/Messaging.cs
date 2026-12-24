using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FeelGood.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Messaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnnouncedAt",
                table: "Workouts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ContentNotices",
                table: "PlatformSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AnnouncedAt",
                table: "NutritionPlans",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "MemberNotices",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            // Existing notices are about consultations, apart from these; published content is not announced again.
            migrationBuilder.Sql("""
                ALTER TABLE "PlatformSettings" ALTER COLUMN "ContentNotices" DROP DEFAULT;
                ALTER TABLE "MemberNotices" ALTER COLUMN "Kind" DROP DEFAULT;
                UPDATE "MemberNotices" SET "Kind"=2
                WHERE "Title" IN ('Uplata je uspješna','Zahtjev za povrat je odbijen','Povrat novca je odobren');
                UPDATE "Workouts" SET "AnnouncedAt"=now() WHERE "Published";
                UPDATE "NutritionPlans" SET "AnnouncedAt"=now() WHERE "Published";
                """);

            migrationBuilder.CreateTable(
                name: "PasswordResets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountId = table.Column<string>(type: "character varying(128)", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PasswordResets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PasswordResets_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    AccountId = table.Column<string>(type: "character varying(128)", nullable: false),
                    PasswordResetId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessage_Kind", "\"Kind\" BETWEEN 1 AND 2 AND (\"Kind\" = 1) = (\"PasswordResetId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_OutboxMessages_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutboxMessages_PasswordResets_PasswordResetId",
                        column: x => x.PasswordResetId,
                        principalTable: "PasswordResets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MemberNotice_Kind",
                table: "MemberNotices",
                sql: "\"Kind\" BETWEEN 1 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_AccountId",
                table: "OutboxMessages",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_PasswordResetId",
                table: "OutboxMessages",
                column: "PasswordResetId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Waiting",
                table: "OutboxMessages",
                column: "Id",
                filter: "\"PublishedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PasswordResets_AccountId",
                table: "PasswordResets",
                column: "AccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "PasswordResets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MemberNotice_Kind",
                table: "MemberNotices");

            migrationBuilder.DropColumn(
                name: "AnnouncedAt",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "ContentNotices",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "AnnouncedAt",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "MemberNotices");
        }
    }
}
