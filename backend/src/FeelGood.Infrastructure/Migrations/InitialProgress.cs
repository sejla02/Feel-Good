using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace FeelGood.Infrastructure.Migrations;

[DbContext(typeof(FeelGoodDb))]
[Migration("20261119000300_InitialProgress")]
public sealed class InitialProgress : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        builder.CreateTable("ProgressEntries", columns: table => new
        {
            Id = table.Column<int>(nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            OwnerId = table.Column<string>(maxLength: 128, nullable: false),
            Day = table.Column<DateOnly>(nullable: false),
            Metric = table.Column<int>(nullable: false),
            Value = table.Column<decimal>(precision: 10, scale: 2, nullable: false),
            HeightCm = table.Column<decimal>(precision: 5, scale: 2, nullable: true)
        }, constraints: table => table.PrimaryKey("PK_ProgressEntries", entry => entry.Id));
        builder.CreateIndex("IX_ProgressEntries_OwnerId_Day", "ProgressEntries", new[] { "OwnerId", "Day" });
    }

    protected override void Down(MigrationBuilder builder) => builder.DropTable("ProgressEntries");
}
