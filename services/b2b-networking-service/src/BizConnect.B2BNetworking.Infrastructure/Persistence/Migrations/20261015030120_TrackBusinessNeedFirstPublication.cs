using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrackBusinessNeedFirstPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedAt",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            // Prefer retained first-activation evidence. Old rows did not store publication time;
            // UpdatedAt below is only an approximation for states proving prior activation.
            // CLOSED can also mean a discarded draft, so without evidence it stays unknown/null.
            migrationBuilder.Sql("""
                UPDATE "BusinessNeed" AS n
                SET "PublishedAt" = (
                    SELECT min(o."OccurredAt") FROM "OutboxMessage" AS o
                    WHERE o."AggregateId" = n."BusinessNeedId" AND o."AggregateType" = 'BusinessNeed'
                      AND o."EventType" = 'BizConnect.B2BNetworking.BusinessNeedActivated.v1')
                WHERE n."Status" <> 'DRAFT';

                UPDATE "BusinessNeed" SET "PublishedAt" = "UpdatedAt"
                WHERE "PublishedAt" IS NULL AND "Status" IN ('ACTIVE', 'PAUSED', 'EXPIRED');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessNeed_CompanyId_PublishedAt",
                table: "BusinessNeed",
                columns: new[] { "CompanyId", "PublishedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BusinessNeed_CompanyId_PublishedAt",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "BusinessNeed");
        }
    }
}
