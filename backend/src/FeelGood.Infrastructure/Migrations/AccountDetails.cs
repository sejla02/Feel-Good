using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeelGood.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AccountDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Goal",
                table: "Accounts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HeightCm",
                table: "Accounts",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastActiveAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sex",
                table: "Accounts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Specialty",
                table: "Accounts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccountPhotos",
                columns: table => new
                {
                    AccountId = table.Column<string>(type: "character varying(128)", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountPhotos", x => x.AccountId);
                    table.ForeignKey(
                        name: "FK_AccountPhotos_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountSessions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AccountId = table.Column<string>(type: "character varying(128)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountSessions_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Goal",
                table: "Accounts",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Height",
                table: "Accounts",
                sql: "\"HeightCm\" BETWEEN 50 AND 250");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Sex",
                table: "Accounts",
                sql: "\"Sex\" BETWEEN 1 AND 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Specialty",
                table: "Accounts",
                sql: "\"Specialty\" BETWEEN 1 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_AccountSessions_AccountId",
                table: "AccountSessions",
                column: "AccountId");

            migrationBuilder.Sql("""UPDATE "Accounts" SET "Specialty" = 1 WHERE "Role" = 'Trainer';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountPhotos");

            migrationBuilder.DropTable(
                name: "AccountSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Goal",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Height",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Sex",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Specialty",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Goal",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "HeightCm",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "LastActiveAt",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Sex",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Specialty",
                table: "Accounts");
        }
    }
}
