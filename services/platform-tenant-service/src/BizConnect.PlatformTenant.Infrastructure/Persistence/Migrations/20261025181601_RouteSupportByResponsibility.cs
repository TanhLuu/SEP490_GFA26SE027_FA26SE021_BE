using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RouteSupportByResponsibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "occurred_at",
                table: "support_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "related_object_id",
                table: "support_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_screen",
                table: "support_requests",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // Preserve legacy free text in the description. Keep the existing recipient/history;
            // ambiguous old issues get OTHER in that channel, never a new role's authority.
            migrationBuilder.Sql("""
                WITH mapped AS (
                  SELECT support_request_id, category AS original,
                    CASE
                      WHEN recipient_tenant_id IS NOT NULL THEN
                        CASE WHEN category IN ('MEMBERSHIP_APPLICATION','MEMBERSHIP_RENEWAL','MEMBERSHIP_FEE_PAYMENT','MEMBERSHIP_BENEFIT','ASSOCIATION_EVENT','EVENT_FEE_PAYMENT','ASSOCIATION_TECHNICAL','ASSOCIATION_OTHER') THEN category
                          WHEN lower(btrim(category)) IN ('membership','hội viên') THEN 'MEMBERSHIP_BENEFIT'
                          WHEN lower(btrim(category)) IN ('billing','payment','thanh toán','hội phí') THEN 'MEMBERSHIP_FEE_PAYMENT'
                          WHEN lower(btrim(category)) IN ('technical','kỹ thuật') THEN 'ASSOCIATION_TECHNICAL'
                          ELSE 'ASSOCIATION_OTHER' END
                      WHEN tenant_id IS NOT NULL THEN
                        CASE WHEN category IN ('ACCOUNT_ACCESS','ASSOCIATION_PROFILE','PLATFORM_SUBSCRIPTION','PLATFORM_SUBSCRIPTION_PAYMENT','PLATFORM_TECHNICAL','PLATFORM_OTHER') THEN category
                          WHEN lower(btrim(category)) IN ('account','tài khoản') THEN 'ACCOUNT_ACCESS'
                          WHEN lower(btrim(category)) IN ('technical','kỹ thuật') THEN 'PLATFORM_TECHNICAL'
                          ELSE 'PLATFORM_OTHER' END
                      ELSE
                        CASE WHEN category IN ('ACCOUNT_ACCESS','COMPANY_PROFILE','COMPANY_REGISTRATION','PLATFORM_TECHNICAL','PLATFORM_OTHER') THEN category
                          WHEN lower(btrim(category)) IN ('account','tài khoản') THEN 'ACCOUNT_ACCESS'
                          WHEN lower(btrim(category)) IN ('technical','kỹ thuật') THEN 'PLATFORM_TECHNICAL'
                          ELSE 'PLATFORM_OTHER' END
                    END AS normalized
                  FROM support_requests
                )
                UPDATE support_requests AS r SET category = m.normalized,
                  description = CASE WHEN m.original = m.normalized THEN r.description
                    ELSE r.description || E'\n\n[Phân loại trước chuẩn hóa: ' || m.original || ']' END
                FROM mapped m WHERE r.support_request_id = m.support_request_id;
                UPDATE support_requests SET related_object_id = CASE
                  WHEN category = 'ACCOUNT_ACCESS' THEN requester_account_id
                  WHEN category = 'ASSOCIATION_PROFILE' THEN tenant_id
                  WHEN category IN ('COMPANY_PROFILE','COMPANY_REGISTRATION') THEN requester_company_id
                  ELSE NULL END;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_support_requests_category_route",
                table: "support_requests",
                sql: "(tenant_id IS NOT NULL AND category IN ('ACCOUNT_ACCESS','ASSOCIATION_PROFILE','PLATFORM_SUBSCRIPTION','PLATFORM_SUBSCRIPTION_PAYMENT','PLATFORM_TECHNICAL','PLATFORM_OTHER')) OR (requester_company_id IS NOT NULL AND recipient_tenant_id IS NULL AND category IN ('ACCOUNT_ACCESS','COMPANY_PROFILE','COMPANY_REGISTRATION','PLATFORM_TECHNICAL','PLATFORM_OTHER')) OR (requester_company_id IS NOT NULL AND recipient_tenant_id IS NOT NULL AND category IN ('MEMBERSHIP_APPLICATION','MEMBERSHIP_RENEWAL','MEMBERSHIP_FEE_PAYMENT','MEMBERSHIP_BENEFIT','ASSOCIATION_EVENT','EVENT_FEE_PAYMENT','ASSOCIATION_TECHNICAL','ASSOCIATION_OTHER'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_support_requests_category_route",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "occurred_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "related_object_id",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "source_screen",
                table: "support_requests");
        }
    }
}
