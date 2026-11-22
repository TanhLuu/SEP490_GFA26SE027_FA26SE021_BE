using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantOperationsAndSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "support_requests",
                columns: table => new
                {
                    support_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requester_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_requests", x => x.support_request_id);
                    table.ForeignKey(
                        name: "FK_support_requests_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_export_packages",
                columns: table => new
                {
                    export_package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    manifest_checksum_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    record_count = table.Column<long>(type: "bigint", nullable: true),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_export_packages", x => x.export_package_id);
                    table.ForeignKey(
                        name: "FK_tenant_export_packages_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_feature_overrides",
                columns: table => new
                {
                    override_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_feature_overrides", x => x.override_id);
                    table.ForeignKey(
                        name: "FK_tenant_feature_overrides_feature_definitions_feature_id",
                        column: x => x.feature_id,
                        principalTable: "feature_definitions",
                        principalColumn: "feature_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tenant_feature_overrides_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_quota_overrides",
                columns: table => new
                {
                    override_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quota_id = table.Column<Guid>(type: "uuid", nullable: false),
                    limit_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_quota_overrides", x => x.override_id);
                    table.ForeignKey(
                        name: "FK_tenant_quota_overrides_quota_definitions_quota_id",
                        column: x => x.quota_id,
                        principalTable: "quota_definitions",
                        principalColumn: "quota_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tenant_quota_overrides_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_usage_snapshots",
                columns: table => new
                {
                    usage_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quota_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usage_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_usage_snapshots", x => x.usage_snapshot_id);
                    table.ForeignKey(
                        name: "FK_tenant_usage_snapshots_quota_definitions_quota_id",
                        column: x => x.quota_id,
                        principalTable: "quota_definitions",
                        principalColumn: "quota_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tenant_usage_snapshots_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "support_access_grants",
                columns: table => new
                {
                    grant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    support_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_to_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_code = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_access_grants", x => x.grant_id);
                    table.ForeignKey(
                        name: "FK_support_access_grants_support_requests_support_request_id",
                        column: x => x.support_request_id,
                        principalTable: "support_requests",
                        principalColumn: "support_request_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_support_access_grants_request_account_scope_expiry",
                table: "support_access_grants",
                columns: new[] { "support_request_id", "granted_to_account_id", "scope_code", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ix_support_requests_status_created_at",
                table: "support_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_support_requests_tenant_status_created_at",
                table: "support_requests",
                columns: new[] { "tenant_id", "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_export_packages_tenant_status_created_at",
                table: "tenant_export_packages",
                columns: new[] { "tenant_id", "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_overrides_feature_id",
                table: "tenant_feature_overrides",
                column: "feature_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_feature_overrides_tenant_feature_from",
                table: "tenant_feature_overrides",
                columns: new[] { "tenant_id", "feature_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_quota_overrides_quota_id",
                table: "tenant_quota_overrides",
                column: "quota_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_quota_overrides_tenant_quota_from",
                table: "tenant_quota_overrides",
                columns: new[] { "tenant_id", "quota_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_usage_snapshots_quota_id",
                table: "tenant_usage_snapshots",
                column: "quota_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_usage_snapshots_tenant_quota_period_end",
                table: "tenant_usage_snapshots",
                columns: new[] { "tenant_id", "quota_id", "period_end" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "support_access_grants");

            migrationBuilder.DropTable(
                name: "tenant_export_packages");

            migrationBuilder.DropTable(
                name: "tenant_feature_overrides");

            migrationBuilder.DropTable(
                name: "tenant_quota_overrides");

            migrationBuilder.DropTable(
                name: "tenant_usage_snapshots");

            migrationBuilder.DropTable(
                name: "support_requests");
        }
    }
}
