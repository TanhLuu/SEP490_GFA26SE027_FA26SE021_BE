using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessPostExpiryPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiresAt",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BusinessPostPolicy",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    DefaultLifetimeDays = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedByAccountId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessPostPolicy", x => x.Id);
                    table.CheckConstraint("CK_BusinessPostPolicy_Value", "\"Id\" = 1 AND \"DefaultLifetimeDays\" BETWEEN 1 AND 365");
                });

            migrationBuilder.Sql("""
                INSERT INTO "BusinessPostPolicy" ("Id", "DefaultLifetimeDays", "Version") VALUES (1, 30, 0);
                UPDATE "BusinessNeed" SET "ExpiresAt" = CURRENT_TIMESTAMP + (SELECT "DefaultLifetimeDays" FROM "BusinessPostPolicy" WHERE "Id" = 1) * INTERVAL '1 day',
                    "Version" = "Version" + 1, "UpdatedAt" = CURRENT_TIMESTAMP WHERE "Status" IN ('ACTIVE','PAUSED');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessNeed_Status_ExpiresAt",
                table: "BusinessNeed",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_Expiry",
                table: "BusinessNeed",
                sql: "\"Status\" NOT IN ('ACTIVE','PAUSED') OR \"ExpiresAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessPostPolicy");

            migrationBuilder.DropIndex(
                name: "IX_BusinessNeed_Status_ExpiresAt",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_Expiry",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "BusinessNeed");
        }
    }
}
