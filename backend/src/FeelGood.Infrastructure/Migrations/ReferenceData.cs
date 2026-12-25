using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FeelGood.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReferenceData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Goal",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Workout_Type",
                table: "Workouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutLog_Type",
                table: "WorkoutLogs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NutritionPlan_DietType",
                table: "NutritionPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NutritionPlan_Goal",
                table: "NutritionPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Goal",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Account_Specialty",
                table: "Accounts");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "Workouts",
                newName: "TypeId");

            migrationBuilder.RenameColumn(
                name: "Goal",
                table: "Workouts",
                newName: "GoalId");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "WorkoutLogs",
                newName: "TypeId");

            migrationBuilder.RenameColumn(
                name: "Goal",
                table: "NutritionPlans",
                newName: "GoalId");

            migrationBuilder.RenameColumn(
                name: "DietType",
                table: "NutritionPlans",
                newName: "DietTypeId");

            migrationBuilder.RenameColumn(
                name: "Specialty",
                table: "Accounts",
                newName: "SpecialtyId");

            migrationBuilder.RenameColumn(
                name: "Goal",
                table: "Accounts",
                newName: "GoalId");

            migrationBuilder.AddColumn<int>(
                name: "NutritionPlanId",
                table: "MemberNotices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkoutId",
                table: "MemberNotices",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContentImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkoutId = table.Column<int>(type: "integer", nullable: true),
                    NutritionPlanId = table.Column<int>(type: "integer", nullable: true),
                    ContentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentImages", x => x.Id);
                    table.CheckConstraint("CK_ContentImage_Content", "(\"WorkoutId\" IS NULL) <> (\"NutritionPlanId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_ContentImages_NutritionPlans_NutritionPlanId",
                        column: x => x.NutritionPlanId,
                        principalTable: "NutritionPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContentImages_Workouts_WorkoutId",
                        column: x => x.WorkoutId,
                        principalTable: "Workouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DietTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'101', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DietTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FitnessGoals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'101', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BmiEffect = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FitnessGoals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TrainerSpecialties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'101', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainerSpecialties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkoutTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'101', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BmiEffect = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkoutTypes", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "DietTypes",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Uravnotežena" },
                    { 2, "Mediteranska" },
                    { 3, "Vegetarijanska" },
                    { 4, "Veganska" },
                    { 5, "Keto" },
                    { 6, "Visokoproteinska" },
                    { 7, "Ostalo" }
                });

            migrationBuilder.InsertData(
                table: "FitnessGoals",
                columns: new[] { "Id", "BmiEffect", "Name" },
                values: new object[,]
                {
                    { 1, 1, "Smanjiti težinu" },
                    { 2, 2, "Povećati mišićnu masu" },
                    { 3, 0, "Održati kondiciju" },
                    { 4, 0, "Unaprijediti zdravlje" }
                });

            migrationBuilder.InsertData(
                table: "TrainerSpecialties",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Fitness" },
                    { 2, "Ishrana" },
                    { 3, "Medicina" }
                });

            migrationBuilder.InsertData(
                table: "WorkoutTypes",
                columns: new[] { "Id", "BmiEffect", "Name" },
                values: new object[,]
                {
                    { 1, 2, "Snaga" },
                    { 2, 1, "Kardio" },
                    { 3, 0, "HIIT" },
                    { 4, 1, "Mobilnost" },
                    { 5, 0, "Joga" },
                    { 6, 0, "Ostalo" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_GoalId",
                table: "Workouts",
                column: "GoalId");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_TypeId",
                table: "Workouts",
                column: "TypeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogs_TypeId",
                table: "WorkoutLogs",
                column: "TypeId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionPlans_DietTypeId",
                table: "NutritionPlans",
                column: "DietTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionPlans_GoalId",
                table: "NutritionPlans",
                column: "GoalId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberNotices_NutritionPlanId",
                table: "MemberNotices",
                column: "NutritionPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberNotices_WorkoutId",
                table: "MemberNotices",
                column: "WorkoutId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_GoalId",
                table: "Accounts",
                column: "GoalId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_SpecialtyId",
                table: "Accounts",
                column: "SpecialtyId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentImages_NutritionPlanId",
                table: "ContentImages",
                column: "NutritionPlanId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContentImages_WorkoutId",
                table: "ContentImages",
                column: "WorkoutId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DietTypes_Name",
                table: "DietTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FitnessGoals_Name",
                table: "FitnessGoals",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrainerSpecialties_Name",
                table: "TrainerSpecialties",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutTypes_Name",
                table: "WorkoutTypes",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_FitnessGoals_GoalId",
                table: "Accounts",
                column: "GoalId",
                principalTable: "FitnessGoals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_TrainerSpecialties_SpecialtyId",
                table: "Accounts",
                column: "SpecialtyId",
                principalTable: "TrainerSpecialties",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MemberNotices_NutritionPlans_NutritionPlanId",
                table: "MemberNotices",
                column: "NutritionPlanId",
                principalTable: "NutritionPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_MemberNotices_Workouts_WorkoutId",
                table: "MemberNotices",
                column: "WorkoutId",
                principalTable: "Workouts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_NutritionPlans_DietTypes_DietTypeId",
                table: "NutritionPlans",
                column: "DietTypeId",
                principalTable: "DietTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NutritionPlans_FitnessGoals_GoalId",
                table: "NutritionPlans",
                column: "GoalId",
                principalTable: "FitnessGoals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutLogs_WorkoutTypes_TypeId",
                table: "WorkoutLogs",
                column: "TypeId",
                principalTable: "WorkoutTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Workouts_FitnessGoals_GoalId",
                table: "Workouts",
                column: "GoalId",
                principalTable: "FitnessGoals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Workouts_WorkoutTypes_TypeId",
                table: "Workouts",
                column: "TypeId",
                principalTable: "WorkoutTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Pictures for the content that comes with the platform.
            foreach (var (table, column, name, picture) in new[]
            {
                ("Workouts", "WorkoutId", "Početni kružni trening", "circuit"),
                ("Workouts", "WorkoutId", "Mobilnost i oporavak", "mobility"),
                ("Workouts", "WorkoutId", "Osnove snage", "strength"),
                ("NutritionPlans", "NutritionPlanId", "Mediteranska sedmica", "mediterranean"),
                ("NutritionPlans", "NutritionPlanId", "Biljna sedmica", "plant")
            })
                migrationBuilder.Sql($"""
                    INSERT INTO "ContentImages" ("{column}","ContentType","Content","UpdatedAt")
                    SELECT "Id", '{ContentPictures.ContentType}', decode('{System.Convert.ToHexString(ContentPictures.Read(picture))}','hex'), now()
                    FROM "{table}" WHERE "Name"='{name}' AND "DeletedAt" IS NULL;
                    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_FitnessGoals_GoalId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_TrainerSpecialties_SpecialtyId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_MemberNotices_NutritionPlans_NutritionPlanId",
                table: "MemberNotices");

            migrationBuilder.DropForeignKey(
                name: "FK_MemberNotices_Workouts_WorkoutId",
                table: "MemberNotices");

            migrationBuilder.DropForeignKey(
                name: "FK_NutritionPlans_DietTypes_DietTypeId",
                table: "NutritionPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_NutritionPlans_FitnessGoals_GoalId",
                table: "NutritionPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutLogs_WorkoutTypes_TypeId",
                table: "WorkoutLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_Workouts_FitnessGoals_GoalId",
                table: "Workouts");

            migrationBuilder.DropForeignKey(
                name: "FK_Workouts_WorkoutTypes_TypeId",
                table: "Workouts");

            migrationBuilder.DropTable(
                name: "ContentImages");

            migrationBuilder.DropTable(
                name: "DietTypes");

            migrationBuilder.DropTable(
                name: "FitnessGoals");

            migrationBuilder.DropTable(
                name: "TrainerSpecialties");

            migrationBuilder.DropTable(
                name: "WorkoutTypes");

            migrationBuilder.DropIndex(
                name: "IX_Workouts_GoalId",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_Workouts_TypeId",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogs_TypeId",
                table: "WorkoutLogs");

            migrationBuilder.DropIndex(
                name: "IX_NutritionPlans_DietTypeId",
                table: "NutritionPlans");

            migrationBuilder.DropIndex(
                name: "IX_NutritionPlans_GoalId",
                table: "NutritionPlans");

            migrationBuilder.DropIndex(
                name: "IX_MemberNotices_NutritionPlanId",
                table: "MemberNotices");

            migrationBuilder.DropIndex(
                name: "IX_MemberNotices_WorkoutId",
                table: "MemberNotices");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_GoalId",
                table: "Accounts");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_SpecialtyId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "NutritionPlanId",
                table: "MemberNotices");

            migrationBuilder.DropColumn(
                name: "WorkoutId",
                table: "MemberNotices");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                table: "Workouts",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "GoalId",
                table: "Workouts",
                newName: "Goal");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                table: "WorkoutLogs",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "GoalId",
                table: "NutritionPlans",
                newName: "Goal");

            migrationBuilder.RenameColumn(
                name: "DietTypeId",
                table: "NutritionPlans",
                newName: "DietType");

            migrationBuilder.RenameColumn(
                name: "SpecialtyId",
                table: "Accounts",
                newName: "Specialty");

            migrationBuilder.RenameColumn(
                name: "GoalId",
                table: "Accounts",
                newName: "Goal");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Goal",
                table: "Workouts",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Workout_Type",
                table: "Workouts",
                sql: "\"Type\" BETWEEN 1 AND 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutLog_Type",
                table: "WorkoutLogs",
                sql: "\"Type\" BETWEEN 1 AND 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NutritionPlan_DietType",
                table: "NutritionPlans",
                sql: "\"DietType\" BETWEEN 1 AND 7");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NutritionPlan_Goal",
                table: "NutritionPlans",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Goal",
                table: "Accounts",
                sql: "\"Goal\" BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Account_Specialty",
                table: "Accounts",
                sql: "\"Specialty\" BETWEEN 1 AND 3");
        }
    }
}
