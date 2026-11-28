using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class GrammarTags : Migration
    {
        private static readonly (string Code, string Name)[] Grammar =
        [
            ("present_simple", "Present Simple"),
            ("present_continuous", "Present Continuous"),
            ("past_simple", "Past Simple"),
            ("past_continuous", "Past Continuous"),
            ("present_perfect", "Present Perfect"),
            ("past_perfect", "Past Perfect"),
            ("future_will", "Future (will)"),
            ("going_to", "Be going to"),
            ("modal_verbs", "Modal verbs"),
            ("passive", "Passive voice"),
            ("conditionals", "Conditionals"),
            ("comparison", "Comparatives and superlatives"),
            ("relative_clauses", "Relative clauses"),
            ("imperative", "Imperative"),
            ("questions", "Questions"),
            ("there_is", "There is / there are"),
        ];

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Tags",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Code",
                table: "Tags",
                column: "Code",
                unique: true);

            foreach (var (code, name) in Grammar)
            {
                migrationBuilder.Sql(
                    $"INSERT INTO \"Tags\" (\"Name\", \"Kind\", \"Status\", \"Code\") VALUES ('{name}', 'Grammar', 'Approved', '{code}') " +
                    $"ON CONFLICT (\"Name\") DO UPDATE SET \"Kind\" = 'Grammar', \"Status\" = 'Approved', \"Code\" = '{code}';");
            }
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"Tags\" WHERE \"Kind\" = 'Grammar';");

            migrationBuilder.DropIndex(
                name: "IX_Tags_Code",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Tags");
        }
    }
}
