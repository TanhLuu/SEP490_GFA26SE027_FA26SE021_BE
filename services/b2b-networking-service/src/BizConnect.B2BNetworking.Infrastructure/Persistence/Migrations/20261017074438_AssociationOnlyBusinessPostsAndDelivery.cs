using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AssociationOnlyBusinessPostsAndDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Private legacy posts never become visible simply because their old flag disappears.
            // Cached suggestions are derived data; retain the original posts, scopes and audit history.
            migrationBuilder.Sql("""
                DELETE FROM "NeedRecommendationSet" s USING "BusinessNeed" n
                WHERE s."BusinessNeedId" = n."BusinessNeedId" AND n."Visibility" <> 'ASSOCIATION_SCOPED';
                UPDATE "BusinessNeed" n SET "Status" = 'DRAFT', "Version" = "Version" + 1
                WHERE n."Status" IN ('ACTIVE', 'PAUSED') AND
                  (n."Visibility" = 'PRIVATE' OR NOT EXISTS (
                    SELECT 1 FROM "BusinessNeedScope" s JOIN "CompanyMembershipProjection" m
                      ON m."CompanyId" = n."CompanyId" AND m."TenantId" = s."TenantId" AND m."Status" = 'ACTIVE'
                    WHERE s."BusinessNeedId" = n."BusinessNeedId"));
                UPDATE "Connection" c SET "ClosedAt" = COALESCE(
                  (SELECT max(h."OccurredAt") FROM "ConnectionHistory" h WHERE h."ConnectionId" = c."ConnectionId"
                    AND h."ToStatus" = c."Status"), c."RequestedAt")
                WHERE c."Status" IN ('DECLINED', 'CLOSED') AND c."ClosedAt" IS NULL;
                """);
            migrationBuilder.DropColumn(
                name: "Visibility",
                table: "BusinessNeed");

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveryClaimId",
                table: "OutboxMessage",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveryLeaseUntil",
                table: "OutboxMessage",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextDeliveryAttemptAt",
                table: "OutboxMessage",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BlockedByCompanyId",
                table: "Connection",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryClaimId",
                table: "OutboxMessage");

            migrationBuilder.DropColumn(
                name: "DeliveryLeaseUntil",
                table: "OutboxMessage");

            migrationBuilder.DropColumn(
                name: "NextDeliveryAttemptAt",
                table: "OutboxMessage");

            migrationBuilder.DropColumn(
                name: "BlockedByCompanyId",
                table: "Connection");

            migrationBuilder.AddColumn<string>(
                name: "Visibility",
                table: "BusinessNeed",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "ASSOCIATION_SCOPED");
        }
    }
}
