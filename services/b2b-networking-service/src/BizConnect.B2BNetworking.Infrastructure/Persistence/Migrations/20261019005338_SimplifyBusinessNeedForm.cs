using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyBusinessNeedForm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed");

            migrationBuilder.Sql("""
                -- Preserve free text and range prices before retiring the dedicated columns.
                UPDATE "BusinessNeed"
                SET "Description" = concat_ws(E'\n\n', "Description",
                        CASE WHEN nullif(btrim("OfferingName"), '') IS NOT NULL THEN 'Sản phẩm/dịch vụ: ' || btrim("OfferingName") END,
                        CASE WHEN nullif(btrim("IndustryName"), '') IS NOT NULL THEN 'Ngành nghề của bài: ' || btrim("IndustryName") END,
                        CASE WHEN nullif(btrim("Requirements"), '') IS NOT NULL THEN 'Yêu cầu: ' || btrim("Requirements") END,
                        CASE WHEN "PriceMode" = 'RANGE' THEN 'Khoảng giá tham khảo: ' || "PriceFrom"::text || ' – ' || "PriceTo"::text || ' VNĐ (' ||
                            CASE WHEN "PriceBasis" = 'PER_UNIT' THEN 'mỗi đơn vị' ELSE 'tổng dự kiến' END || '). Liên hệ để xác nhận giá.' END,
                        CASE WHEN "PriceMode" = 'NEGOTIABLE' THEN 'Giá: thỏa thuận.' END),
                    "Version" = "Version" + 1,
                    "UpdatedAt" = CURRENT_TIMESTAMP;
                
                -- A hidden active post must not become visible just because its dates disappear.
                -- Queue quota release in this transaction; the existing worker retries delivery.
                INSERT INTO "OutboxMessage" ("EventId", "EventType", "AggregateType", "AggregateId", "PayloadVersion", "Payload", "OccurredAt", "Status", "RetryCount")
                SELECT gen_random_uuid(), 'membership.benefit.release.v1', 'MembershipBenefit', n."CompanyId", 1,
                    jsonb_build_object('TenantId', s."TenantId", 'CompanyId', n."CompanyId", 'BenefitCode', 'B2B_ACTIVE_BUSINESS_NEED',
                        'Quantity', 1, 'IdempotencyKey', 'simplify-post-release:' || replace(n."BusinessNeedId"::text, '-', '') || ':' || replace(s."TenantId"::text, '-', ''),
                        'SourceService', 'b2b-networking-service', 'SourceReference', replace(n."BusinessNeedId"::text, '-', '')),
                    CURRENT_TIMESTAMP, 'PENDING', 0
                FROM "BusinessNeed" n JOIN "BusinessNeedScope" s ON s."BusinessNeedId" = n."BusinessNeedId"
                WHERE n."Status" = 'ACTIVE' AND (n."ValidFrom" > CURRENT_TIMESTAMP OR n."ValidUntil" <= CURRENT_TIMESTAMP);
                
                UPDATE "BusinessNeed"
                SET "Status" = CASE
                        WHEN "Status" = 'EXPIRED' OR ("Status" = 'ACTIVE' AND "ValidUntil" <= CURRENT_TIMESTAMP) THEN 'CLOSED'
                        WHEN "Status" = 'ACTIVE' AND "ValidFrom" > CURRENT_TIMESTAMP THEN 'PAUSED'
                        ELSE "Status" END,
                    "PriceFrom" = CASE WHEN "PriceMode" = 'FIXED' THEN "PriceFrom" ELSE NULL END,
                    "PriceBasis" = CASE WHEN "PriceMode" = 'FIXED' THEN "PriceBasis" ELSE 'TOTAL' END;
                """);

            migrationBuilder.DropColumn(
                name: "IndustryId",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "IndustryName",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "OfferingName",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceTo",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceMode",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "Requirements",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "ValidFrom",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "BusinessNeed");

            migrationBuilder.RenameColumn(
                name: "PriceFrom",
                table: "BusinessNeed",
                newName: "Price");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_Status",
                table: "BusinessNeed",
                sql: "\"Status\" IN ('DRAFT','ACTIVE','PAUSED','CLOSED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed",
                sql: "(\"Price\" IS NULL OR \"Price\" > 0) AND (\"Quantity\" IS NULL OR \"Quantity\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed",
                sql: "\"PriceBasis\" IN ('TOTAL','PER_UNIT') AND (\"Price\" IS NOT NULL OR \"PriceBasis\" = 'TOTAL')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed",
                sql: "(\"Quantity\" IS NULL AND NOT (\"PriceBasis\" = 'PER_UNIT' AND \"Price\" IS NOT NULL)) OR \"UnitId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_Status",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed");

            migrationBuilder.RenameColumn(
                name: "Price",
                table: "BusinessNeed",
                newName: "PriceFrom");

            migrationBuilder.AddColumn<Guid>(
                name: "IndustryId",
                table: "BusinessNeed",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IndustryName",
                table: "BusinessNeed",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfferingName",
                table: "BusinessNeed",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceTo",
                table: "BusinessNeed",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceMode",
                table: "BusinessNeed",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "UNSPECIFIED");

            migrationBuilder.AddColumn<string>(
                name: "Requirements",
                table: "BusinessNeed",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ValidFrom",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ValidUntil",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "BusinessNeed" SET "PriceMode" = CASE WHEN "PriceFrom" IS NULL THEN 'UNSPECIFIED' ELSE 'FIXED' END;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed",
                sql: "(\"PriceFrom\" IS NULL OR \"PriceFrom\" > 0) AND (\"PriceTo\" IS NULL OR \"PriceTo\" > 0) AND (\"Quantity\" IS NULL OR \"Quantity\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed",
                sql: "\"PriceBasis\" IN ('TOTAL','PER_UNIT') AND ((\"PriceMode\" IN ('UNSPECIFIED','NEGOTIABLE') AND \"PriceFrom\" IS NULL AND \"PriceTo\" IS NULL) OR (\"PriceMode\" = 'FIXED' AND \"PriceFrom\" IS NOT NULL AND \"PriceTo\" IS NULL) OR (\"PriceMode\" = 'RANGE' AND \"PriceFrom\" IS NOT NULL AND \"PriceTo\" IS NOT NULL AND \"PriceFrom\" <= \"PriceTo\"))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed",
                sql: "(\"Quantity\" IS NULL AND NOT (\"PriceBasis\" = 'PER_UNIT' AND \"PriceMode\" IN ('FIXED','RANGE'))) OR \"UnitId\" IS NOT NULL");
        }
    }
}
