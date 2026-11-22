using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssociationNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "association_notices",
                columns: table => new
                {
                    notice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    audience_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    package_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    expiring_within_days = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    recipient_count = table.Column<int>(type: "integer", nullable: false),
                    reminder_count = table.Column<int>(type: "integer", nullable: false),
                    last_reminded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_notices", x => x.notice_id);
                    table.CheckConstraint("ck_association_notices_audience", "(audience_type = 'ALL_MEMBERS' AND cardinality(package_ids) = 0 AND expiring_within_days IS NULL) OR (audience_type = 'MEMBERSHIP_PACKAGE' AND cardinality(package_ids) BETWEEN 1 AND 50 AND expiring_within_days IS NULL) OR (audience_type = 'EXPIRING_MEMBERS' AND cardinality(package_ids) = 0 AND expiring_within_days IS NOT NULL AND expiring_within_days BETWEEN 1 AND 90)");
                    table.CheckConstraint("ck_association_notices_counts", "recipient_count >= 0 AND reminder_count BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_association_notices_priority", "priority IN ('NORMAL', 'IMPORTANT')");
                    table.CheckConstraint("ck_association_notices_status", "status IN ('SENDING', 'SENT')");
                });

            migrationBuilder.CreateTable(
                name: "association_notice_recipients",
                columns: table => new
                {
                    notice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_notice_recipients", x => new { x.notice_id, x.account_id });
                    table.ForeignKey(
                        name: "FK_association_notice_recipients_association_notices_notice_id",
                        column: x => x.notice_id,
                        principalTable: "association_notices",
                        principalColumn: "notice_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_association_notice_recipients_member",
                table: "association_notice_recipients",
                columns: new[] { "tenant_id", "account_id", "delivered_at" });

            migrationBuilder.CreateIndex(
                name: "ix_association_notice_recipients_unread",
                table: "association_notice_recipients",
                columns: new[] { "notice_id", "read_at" });

            migrationBuilder.CreateIndex(
                name: "ix_association_notices_tenant_created_at",
                table: "association_notices",
                columns: new[] { "tenant_id", "created_at" });

            // Same association isolation as EnableTenantRowSecurity: association-scoped sessions see only their rows.
            migrationBuilder.Sql("""
                DO $$
                DECLARE item text;
                BEGIN
                    FOREACH item IN ARRAY ARRAY['association_notices', 'association_notice_recipients']
                    LOOP
                        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', item);
                        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', item);
                        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item);
                        EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON %I USING (%s) WITH CHECK (%s)', item,
                            $p$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid$p$,
                            $p$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid$p$);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "association_notice_recipients");

            migrationBuilder.DropTable(
                name: "association_notices");
        }
    }
}
