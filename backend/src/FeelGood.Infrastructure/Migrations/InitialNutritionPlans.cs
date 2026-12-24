using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace FeelGood.Infrastructure.Migrations;

[DbContext(typeof(FeelGoodDb))]
[Migration("20261119000200_InitialNutritionPlans")]
public sealed class InitialNutritionPlans : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        builder.CreateTable("NutritionPlans", columns: table => new
        {
            Id = table.Column<int>(nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            Name = table.Column<string>(maxLength: 120, nullable: false),
            Description = table.Column<string>(maxLength: 4000, nullable: false),
            DurationDays = table.Column<int>(nullable: false),
            DailyCalories = table.Column<int>(nullable: false),
            MealSchedule = table.Column<string>(maxLength: 4000, nullable: false),
            Published = table.Column<bool>(nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_NutritionPlans", x => x.Id);
            table.CheckConstraint("CK_NutritionPlan_Duration", "\"DurationDays\" BETWEEN 1 AND 365");
            table.CheckConstraint("CK_NutritionPlan_Calories", "\"DailyCalories\" BETWEEN 1 AND 10000");
        });

        builder.Sql("""
            INSERT INTO "NutritionPlans" ("Name", "Description", "DurationDays", "DailyCalories", "MealSchedule", "Published") VALUES
            ('Mediteranska sedmica', 'Sedmični primjer jelovnika.', 7, 2000,
             'Doručak: zob, jogurt i voće. Ručak: riba i povrće. Večera: salata sa slanutkom.', TRUE),
            ('Biljna sedmica', 'Sedmični primjer jelovnika s mahunarkama i žitaricama.', 7, 2200,
             'Doručak: zob i banana. Ručak: leća s rižom. Večera: tofu i povrće.', FALSE);
            """);
    }

    protected override void Down(MigrationBuilder builder) => builder.DropTable("NutritionPlans");
}
