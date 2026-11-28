using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class RuleLines : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Lines",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Speech");

            migrationBuilder.AddColumn<string>(
                name: "RuleCode",
                table: "Lines",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleExample",
                table: "Lines",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleTitle",
                table: "Lines",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UserRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Title = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Example = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SourceStoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    SavedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserRules_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserRules_UserId_Title",
                table: "UserRules",
                columns: new[] { "UserId", "Title" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserRules");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "RuleCode",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "RuleExample",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "RuleTitle",
                table: "Lines");
        }
    }
}
