using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedTenantOverridesAndAutoRenew : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse to discard unexpected history on other installations.
            migrationBuilder.Sql("""
                LOCK TABLE tenant_feature_overrides, tenant_quota_overrides, tenant_subscriptions IN ACCESS EXCLUSIVE MODE;
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM tenant_feature_overrides UNION ALL SELECT 1 FROM tenant_quota_overrides UNION ALL SELECT 1 FROM tenant_subscriptions WHERE auto_renew) THEN
                        RAISE EXCEPTION 'Cleanup stopped: retired storage contains data requiring explicit review and archival';
                    END IF;
                END $cleanup$;
                """);

            migrationBuilder.DropTable(
                name: "tenant_feature_overrides");

            migrationBuilder.DropTable(
                name: "tenant_quota_overrides");

            migrationBuilder.DropColumn(
                name: "auto_renew",
                table: "tenant_subscriptions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "auto_renew",
                table: "tenant_subscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "tenant_feature_overrides",
                columns: table => new
                {
                    override_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false)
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
                    quota_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    limit_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false)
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
        }
    }
}
