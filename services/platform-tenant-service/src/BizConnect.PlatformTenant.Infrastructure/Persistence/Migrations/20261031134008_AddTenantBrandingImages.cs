using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantBrandingImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "favicon_checksum",
                table: "tenant_branding",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "favicon_content_type",
                table: "tenant_branding",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "favicon_size",
                table: "tenant_branding",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "logo_checksum",
                table: "tenant_branding",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "logo_content_type",
                table: "tenant_branding",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "logo_size",
                table: "tenant_branding",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "favicon_checksum",
                table: "tenant_branding");

            migrationBuilder.DropColumn(
                name: "favicon_content_type",
                table: "tenant_branding");

            migrationBuilder.DropColumn(
                name: "favicon_size",
                table: "tenant_branding");

            migrationBuilder.DropColumn(
                name: "logo_checksum",
                table: "tenant_branding");

            migrationBuilder.DropColumn(
                name: "logo_content_type",
                table: "tenant_branding");

            migrationBuilder.DropColumn(
                name: "logo_size",
                table: "tenant_branding");
        }
    }
}
