using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class RerateGrammarV2 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "Lines" SET "LevelCheckedAt" = NULL WHERE "Kind" = 'Speech';""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
