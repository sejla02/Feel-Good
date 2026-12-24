using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FeelGood.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContentDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Calories",
                table: "Workouts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Workouts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Workouts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Difficulty",
                table: "Workouts",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "Goal",
                table: "Workouts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Premium",
                table: "Workouts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Workouts",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "NutritionPlans",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "NutritionPlans",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DietType",
                table: "NutritionPlans",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<int>(
                name: "Goal",
                table: "NutritionPlans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Premium",
                table: "NutritionPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "NutritionMeals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NutritionPlanId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Calories = table.Column<int>(type: "integer", nullable: false),
                    ProteinG = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CarbsG = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    FatG = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NutritionMeals", x => x.Id);
                    table.CheckConstraint("CK_NutritionMeal_Calories", "\"Calories\" BETWEEN 0 AND 5000");
                    table.CheckConstraint("CK_NutritionMeal_Macros", "\"ProteinG\" BETWEEN 0 AND 500 AND \"CarbsG\" BETWEEN 0 AND 500 AND \"FatG\" BETWEEN 0 AND 500");
                    table.ForeignKey(
                        name: "FK_NutritionMeals_NutritionPlans_NutritionPlanId",
                        column: x => x.NutritionPlanId,
                        principalTable: "NutritionPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Calories",
                table: "Workouts",
                sql: "\"Calories\" BETWEEN 1 AND 5000");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Difficulty",
                table: "Workouts",
                sql: "\"Difficulty\" BETWEEN 1 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Goal",
                table: "Workouts",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Type",
                table: "Workouts",
                sql: "\"Type\" BETWEEN 1 AND 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NutritionPlan_DietType",
                table: "NutritionPlans",
                sql: "\"DietType\" BETWEEN 1 AND 7");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NutritionPlan_Goal",
                table: "NutritionPlans",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionMeals_NutritionPlanId",
                table: "NutritionMeals",
                column: "NutritionPlanId");

            // Describe and translate the demo content, but only where nobody has edited it.
            migrationBuilder.Sql("""
                UPDATE "Workouts" SET "Name"='Početni kružni trening',"Description"='Kratak uvod u trening s vlastitom težinom.',"Type"=1,"Difficulty"=1,"Goal"=3,"Calories"=180
                WHERE "Name"='Beginner bodyweight circuit' AND "Description"='A short introduction to bodyweight training.';
                UPDATE "Workouts" SET "Name"='Mobilnost i oporavak',"Description"='Lagani pokreti za dan aktivnog oporavka.',"Type"=4,"Difficulty"=1,"Goal"=4,"Calories"=70
                WHERE "Name"='Mobility and recovery' AND "Description"='Gentle movement for an active recovery day.';
                UPDATE "Workouts" SET "Name"='Osnove snage',"Description"='Vježbanje osnovnih pokreta snage.',"Type"=1,"Difficulty"=2,"Goal"=2,"Calories"=230
                WHERE "Name"='Strength fundamentals' AND "Description"='Practice basic strength movements.';
                UPDATE "NutritionPlans" SET "DietType"=2,"Goal"=3 WHERE "Name"='Mediteranska sedmica' AND "MealSchedule"='Doručak: zob, jogurt i voće. Ručak: riba i povrće. Večera: salata sa slanutkom.';
                INSERT INTO "NutritionMeals" ("NutritionPlanId","Position","Name","Calories","ProteinG","CarbsG","FatG")
                SELECT p."Id", m.* FROM "NutritionPlans" p CROSS JOIN (VALUES
                    (1,'Doručak: zob, jogurt i voće',500,20,75,13),
                    (2,'Ručak: riba i povrće',800,50,70,35),
                    (3,'Večera: salata sa slanutkom',700,25,85,29)) m
                WHERE p."Name"='Mediteranska sedmica' AND p."MealSchedule"='Doručak: zob, jogurt i voće. Ručak: riba i povrće. Večera: salata sa slanutkom.' AND p."DailyCalories"=2000;
                UPDATE "NutritionPlans" SET "DietType"=4,"Goal"=4 WHERE "Name"='Biljna sedmica' AND "MealSchedule"='Doručak: zob i banana. Ručak: leća s rižom. Večera: tofu i povrće.';
                INSERT INTO "NutritionMeals" ("NutritionPlanId","Position","Name","Calories","ProteinG","CarbsG","FatG")
                SELECT p."Id", m.* FROM "NutritionPlans" p CROSS JOIN (VALUES
                    (1,'Doručak: zob i banana',600,18,100,14),
                    (2,'Ručak: leća s rižom',900,36,140,22),
                    (3,'Večera: tofu i povrće',700,38,60,34)) m
                WHERE p."Name"='Biljna sedmica' AND p."MealSchedule"='Doručak: zob i banana. Ručak: leća s rižom. Večera: tofu i povrće.' AND p."DailyCalories"=2200;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Workouts" SET "Name"='Beginner bodyweight circuit',"Description"='A short introduction to bodyweight training.'
                WHERE "Name"='Početni kružni trening' AND "Description"='Kratak uvod u trening s vlastitom težinom.';
                UPDATE "Workouts" SET "Name"='Mobility and recovery',"Description"='Gentle movement for an active recovery day.'
                WHERE "Name"='Mobilnost i oporavak' AND "Description"='Lagani pokreti za dan aktivnog oporavka.';
                UPDATE "Workouts" SET "Name"='Strength fundamentals',"Description"='Practice basic strength movements.'
                WHERE "Name"='Osnove snage' AND "Description"='Vježbanje osnovnih pokreta snage.';
                """);

            migrationBuilder.DropTable(
                name: "NutritionMeals");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Calories",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Difficulty",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Goal",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Type",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NutritionPlan_DietType",
                table: "NutritionPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NutritionPlan_Goal",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "Calories",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "Difficulty",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "Goal",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "Premium",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "DietType",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "Goal",
                table: "NutritionPlans");

            migrationBuilder.DropColumn(
                name: "Premium",
                table: "NutritionPlans");
        }
    }
}
