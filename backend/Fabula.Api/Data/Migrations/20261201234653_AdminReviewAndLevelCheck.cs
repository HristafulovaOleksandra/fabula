using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class AdminReviewAndLevelCheck : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LevelTestedAt",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AgeFloor",
                table: "Stories",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContentDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsImage = table.Column<bool>(type: "boolean", nullable: false),
                    Location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ModelAge = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    ModelVerdict = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    ModelReasons = table.Column<List<string>>(type: "text[]", nullable: false),
                    Age = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Blocked = table.Column<bool>(type: "boolean", nullable: false),
                    ReviewedById = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContentDecisions_Stories_StoryId",
                        column: x => x.StoryId,
                        principalTable: "Stories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContentDecisions_Users_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "LevelFeedback",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LineId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(1200)", maxLength: 1200, nullable: false),
                    Narration = table.Column<bool>(type: "boolean", nullable: false),
                    StoryLevel = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    ModelLevel = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    ModelScore = table.Column<double>(type: "double precision", nullable: true),
                    ModelName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CorrectLevel = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LevelFeedback", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LevelFeedback_Stories_StoryId",
                        column: x => x.StoryId,
                        principalTable: "Stories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LevelFeedback_Users_ReviewerId",
                        column: x => x.ReviewerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PlacementResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Level = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    PreviousLevel = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    Correct = table.Column<int>(type: "integer", nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    StoriesBefore = table.Column<int>(type: "integer", nullable: false),
                    TakenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlacementResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlacementResults_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContentDecisions_ReviewedById",
                table: "ContentDecisions",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_ContentDecisions_StoryId_ContentHash",
                table: "ContentDecisions",
                columns: new[] { "StoryId", "ContentHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LevelFeedback_LineId",
                table: "LevelFeedback",
                column: "LineId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LevelFeedback_ReviewerId",
                table: "LevelFeedback",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_LevelFeedback_StoryId",
                table: "LevelFeedback",
                column: "StoryId");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementResults_UserId_TakenAt",
                table: "PlacementResults",
                columns: new[] { "UserId", "TakenAt" });

            migrationBuilder.Sql("UPDATE \"Users\" SET \"LevelTestedAt\" = now() WHERE \"Level\" IS NOT NULL;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentDecisions");

            migrationBuilder.DropTable(
                name: "LevelFeedback");

            migrationBuilder.DropTable(
                name: "PlacementResults");

            migrationBuilder.DropColumn(
                name: "LevelTestedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AgeFloor",
                table: "Stories");
        }
    }
}
