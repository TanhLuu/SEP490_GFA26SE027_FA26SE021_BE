using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantLandingSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenant_landing_settings",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tagline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    show_member_count = table.Column<bool>(type: "boolean", nullable: false),
                    show_packages = table.Column<bool>(type: "boolean", nullable: false),
                    show_events = table.Column<bool>(type: "boolean", nullable: false),
                    show_news = table.Column<bool>(type: "boolean", nullable: false),
                    show_featured_members = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_landing_settings", x => x.tenant_id);
                    table.CheckConstraint("ck_tenant_landing_settings_tagline", "tagline IS NULL OR char_length(tagline) <= 200");
                    table.ForeignKey(
                        name: "FK_tenant_landing_settings_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_landing_settings");
        }
    }
}
