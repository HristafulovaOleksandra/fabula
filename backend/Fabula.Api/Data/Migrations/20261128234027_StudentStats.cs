using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class StudentStats : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Completed",
                table: "GameSessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "GameSessions" g SET "Completed" = TRUE
                WHERE g."FinishedAt" IS NOT NULL AND (
                    (cardinality(g."ChoiceIds") > 0 AND EXISTS (
                        SELECT 1 FROM "Choices" c WHERE c."Id" = g."ChoiceIds"[cardinality(g."ChoiceIds")] AND c."NextSceneId" IS NULL))
                    OR (cardinality(g."ScenePath") > 0 AND NOT EXISTS (
                        SELECT 1 FROM "Choices" c WHERE c."SceneId" = g."ScenePath"[cardinality(g."ScenePath")])));
                """);

            migrationBuilder.CreateTable(
                name: "WordAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserWordId = table.Column<Guid>(type: "uuid", nullable: true),
                    Lemma = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Correct = table.Column<bool>(type: "boolean", nullable: false),
                    AnsweredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WordAnswers_UserWords_UserWordId",
                        column: x => x.UserWordId,
                        principalTable: "UserWords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WordAnswers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WordAnswers_UserId_AnsweredAt",
                table: "WordAnswers",
                columns: new[] { "UserId", "AnsweredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WordAnswers_UserWordId",
                table: "WordAnswers",
                column: "UserWordId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WordAnswers");

            migrationBuilder.DropColumn(
                name: "Completed",
                table: "GameSessions");
        }
    }
}
