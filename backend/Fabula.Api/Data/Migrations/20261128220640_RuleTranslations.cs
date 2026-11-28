using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class RuleTranslations : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TextUk",
                table: "UserRules",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleUk",
                table: "UserRules",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleTextUk",
                table: "Lines",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleTitleUk",
                table: "Lines",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TextUk",
                table: "UserRules");

            migrationBuilder.DropColumn(
                name: "TitleUk",
                table: "UserRules");

            migrationBuilder.DropColumn(
                name: "RuleTextUk",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "RuleTitleUk",
                table: "Lines");
        }
    }
}
