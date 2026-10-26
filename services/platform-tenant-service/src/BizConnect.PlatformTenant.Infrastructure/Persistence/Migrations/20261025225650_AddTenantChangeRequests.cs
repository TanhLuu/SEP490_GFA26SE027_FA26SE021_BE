using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantChangeRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenant_change_requests",
                columns: table => new
                {
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    proposed_legal_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    proposed_display_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    proposed_short_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    proposed_contact_email = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    proposed_contact_phone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    proposed_address_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decision_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_change_requests", x => x.request_id);
                    table.CheckConstraint("ck_tenant_change_request_status", "status IN ('AWAITING_TENANT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_tenant_change_requests_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_profile_changes",
                columns: table => new
                {
                    change_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    old_value = table.Column<string>(type: "text", nullable: true),
                    new_value = table.Column<string>(type: "text", nullable: true),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_profile_changes", x => x.change_id);
                    table.CheckConstraint("ck_tenant_profile_change_source", "source IN ('TENANT_EDIT', 'REQUEST_APPROVED')");
                    table.ForeignKey(
                        name: "FK_tenant_profile_changes_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_change_attachments",
                columns: table => new
                {
                    attachment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_change_attachments", x => x.attachment_id);
                    table.CheckConstraint("ck_tenant_change_attachment_size", "octet_length(content) BETWEEN 12 AND 5242880");
                    table.ForeignKey(
                        name: "FK_tenant_change_attachments_tenant_change_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "tenant_change_requests",
                        principalColumn: "request_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_change_attachments_request_id_created_at",
                table: "tenant_change_attachments",
                columns: new[] { "request_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_change_requests_status_updated_at",
                table: "tenant_change_requests",
                columns: new[] { "status", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "ux_tenant_change_requests_open",
                table: "tenant_change_requests",
                column: "tenant_id",
                unique: true,
                filter: "status IN ('AWAITING_TENANT', 'SUBMITTED')");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_profile_changes_tenant_id_changed_at",
                table: "tenant_profile_changes",
                columns: new[] { "tenant_id", "changed_at" });

            // Same association isolation as every other table with a tenant column (EnableTenantRowSecurity).
            foreach (var table in new[] { "tenant_change_requests", "tenant_profile_changes" })
                migrationBuilder.Sql($"""
                    ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;
                    ALTER TABLE {table} FORCE ROW LEVEL SECURITY;
                    CREATE POLICY bizconnect_tenant_isolation ON {table}
                        USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                        WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                    """);

            // The profile history is evidence: it can be appended to, never changed or removed.
            migrationBuilder.Sql("""
                CREATE FUNCTION tenant_profile_change_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
                    BEGIN RAISE EXCEPTION 'Tenant profile history is append-only' USING ERRCODE = '55000'; END $$;
                CREATE TRIGGER tenant_profile_change_no_update_delete BEFORE UPDATE OR DELETE ON tenant_profile_changes
                    FOR EACH ROW EXECUTE FUNCTION tenant_profile_change_append_only();
                CREATE TRIGGER tenant_profile_change_no_truncate BEFORE TRUNCATE ON tenant_profile_changes
                    FOR EACH STATEMENT EXECUTE FUNCTION tenant_profile_change_append_only();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tenant_profile_change_no_update_delete ON tenant_profile_changes;
                DROP TRIGGER tenant_profile_change_no_truncate ON tenant_profile_changes;
                DROP FUNCTION tenant_profile_change_append_only();
                """);

            migrationBuilder.DropTable(
                name: "tenant_change_attachments");

            migrationBuilder.DropTable(
                name: "tenant_profile_changes");

            migrationBuilder.DropTable(
                name: "tenant_change_requests");
        }
    }
}
