using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace FeelGood.Infrastructure.Migrations;

[DbContext(typeof(FeelGoodDb))]
[Migration("20261119000100_InitialWorkouts")]
public sealed class InitialWorkouts : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        builder.CreateTable("Workouts", columns: table => new
        {
            Id = table.Column<int>(nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            Name = table.Column<string>(maxLength: 120, nullable: false),
            Description = table.Column<string>(maxLength: 4000, nullable: false),
            DurationMinutes = table.Column<int>(nullable: false),
            Published = table.Column<bool>(nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_Workouts", x => x.Id);
            table.CheckConstraint("CK_Workout_Duration", "\"DurationMinutes\" BETWEEN 1 AND 1440");
        });

        builder.Sql("""
            INSERT INTO "Workouts" ("Name", "Description", "DurationMinutes", "Published") VALUES
            ('Beginner bodyweight circuit', 'A short introduction to bodyweight training.', 25, TRUE),
            ('Mobility and recovery', 'Gentle movement for an active recovery day.', 20, TRUE),
            ('Strength fundamentals', 'Practice basic strength movements.', 35, FALSE);
            """);
    }

    protected override void Down(MigrationBuilder builder) => builder.DropTable("Workouts");
}
