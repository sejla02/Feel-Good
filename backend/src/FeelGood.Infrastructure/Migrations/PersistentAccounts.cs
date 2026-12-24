using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FeelGood.Infrastructure.Migrations;

[DbContext(typeof(FeelGoodDb))]
[Migration("20261119000400_PersistentAccounts")]
public sealed class PersistentAccounts : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        builder.CreateTable("Accounts", columns: table => new
        {
            Id = table.Column<string>(maxLength: 128, nullable: false),
            Username = table.Column<string>(maxLength: 32, nullable: false),
            Email = table.Column<string>(maxLength: 254, nullable: false),
            FirstName = table.Column<string>(maxLength: 80, nullable: false),
            LastName = table.Column<string>(maxLength: 80, nullable: false),
            BirthDate = table.Column<DateOnly>(nullable: true),
            Role = table.Column<string>(maxLength: 24, nullable: false),
            PasswordHash = table.Column<string>(nullable: false),
            Active = table.Column<bool>(nullable: false)
        }, constraints: table => table.PrimaryKey("PK_Accounts", account => account.Id));
        builder.CreateIndex("IX_Accounts_Username", "Accounts", "Username", unique: true);
        builder.CreateIndex("IX_Accounts_Email", "Accounts", "Email", unique: true);

        // Reserve stable IDs for demo data written before accounts existed.
        // Startup sets the demo password hashes from environment configuration.
        builder.Sql("""
            INSERT INTO "Accounts" ("Id","Username","Email","FirstName","LastName","Role","PasswordHash","Active") VALUES
              ('Admin','admin','admin@feelgood.example','Demo','Admin','Admin','',true),
              ('Member','member','member@feelgood.example','Demo','Member','Member','',true);
            """);
        builder.AddForeignKey("FK_ProgressEntries_Accounts_OwnerId", "ProgressEntries", "OwnerId",
            "Accounts", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder builder)
    {
        builder.DropForeignKey("FK_ProgressEntries_Accounts_OwnerId", "ProgressEntries");
        builder.DropTable("Accounts");
    }
}
