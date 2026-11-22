using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenInputInvariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_profiles_address_length",
                table: "tenant_profiles",
                sql: "address_text IS NULL OR length(address_text) <= 500");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_profiles_description_length",
                table: "tenant_profiles",
                sql: "description IS NULL OR length(description) <= 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_profiles_phone_format",
                table: "tenant_profiles",
                sql: "contact_phone IS NULL OR (length(contact_phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(contact_phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND contact_phone LIKE '0%')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_association_registrations_address_length",
                table: "association_registrations",
                sql: "address_text IS NULL OR length(address_text) <= 500");

            migrationBuilder.AddCheckConstraint(
                name: "ck_association_registrations_phone_format",
                table: "association_registrations",
                sql: "contact_phone IS NULL OR (length(contact_phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(contact_phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND contact_phone LIKE '0%')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_profiles_address_length",
                table: "tenant_profiles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_profiles_description_length",
                table: "tenant_profiles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_profiles_phone_format",
                table: "tenant_profiles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_association_registrations_address_length",
                table: "association_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_association_registrations_phone_format",
                table: "association_registrations");
        }
    }
}
