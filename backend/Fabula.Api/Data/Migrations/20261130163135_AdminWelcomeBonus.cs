using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fabula.Api.Data.Migrations
{
    public partial class AdminWelcomeBonus : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "AdminsWithoutBonus" AS
                SELECT u."Id" FROM "Users" u
                WHERE u."Role" = 'Admin'
                  AND NOT EXISTS (SELECT 1 FROM "Transactions" t WHERE t."UserId" = u."Id" AND t."Reason" = 'WelcomeBonus');
                INSERT INTO "Transactions" ("Id", "UserId", "Amount", "Reason", "CreatedAt")
                SELECT gen_random_uuid(), "Id", 50, 'WelcomeBonus', now() AT TIME ZONE 'utc' FROM "AdminsWithoutBonus";
                UPDATE "Users" SET "CrystalBalance" = "CrystalBalance" + 50 WHERE "Id" IN (SELECT "Id" FROM "AdminsWithoutBonus");
                DROP TABLE "AdminsWithoutBonus";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
