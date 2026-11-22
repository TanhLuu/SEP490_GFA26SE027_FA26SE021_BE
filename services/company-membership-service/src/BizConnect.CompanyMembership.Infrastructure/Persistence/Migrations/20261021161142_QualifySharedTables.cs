using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>Platform-wide tables become schema-qualified (a no-op move within public) so association sessions reach
    /// them; adds the registry of association schemas. No data changes.</summary>
    public partial class QualifySharedTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "public");

            // Registry of association schemas (outside the EF model; read on its own pool).
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS public.membership_tenant_schemas (
                    tenant_id uuid PRIMARY KEY,
                    schema_name varchar(34) NOT NULL UNIQUE,
                    status varchar(20) NOT NULL,
                    applied_migrations integer NOT NULL DEFAULT 0,
                    failure_code varchar(64),
                    created_at timestamptz NOT NULL,
                    updated_at timestamptz NOT NULL,
                    CONSTRAINT ck_membership_tenant_schema_name CHECK (schema_name = 't_' || replace(tenant_id::text, '-', '')),
                    CONSTRAINT ck_membership_tenant_schema_status CHECK (status IN ('PROVISIONING', 'READY', 'FAILED')),
                    CONSTRAINT ck_membership_tenant_schema_migrations CHECK (applied_migrations >= 0)
                );
                """);

            migrationBuilder.RenameTable(
                name: "RegistrationDocumentType",
                newName: "RegistrationDocumentType",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "OutboxMessage",
                newName: "OutboxMessage",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "MembershipBenefitDefinition",
                newName: "MembershipBenefitDefinition",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "Industry",
                newName: "Industry",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "InboxMessage",
                newName: "InboxMessage",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "CompanyIndustry",
                newName: "CompanyIndustry",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "Company",
                newName: "Company",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "BusinessRegistrationHistory",
                newName: "BusinessRegistrationHistory",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "BusinessRegistrationDocument",
                newName: "BusinessRegistrationDocument",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "BusinessRegistration",
                newName: "BusinessRegistration",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "AssociationAiPolicy",
                newName: "AssociationAiPolicy",
                newSchema: "public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS public.membership_tenant_schemas;");

            migrationBuilder.RenameTable(
                name: "RegistrationDocumentType",
                schema: "public",
                newName: "RegistrationDocumentType");

            migrationBuilder.RenameTable(
                name: "OutboxMessage",
                schema: "public",
                newName: "OutboxMessage");

            migrationBuilder.RenameTable(
                name: "MembershipBenefitDefinition",
                schema: "public",
                newName: "MembershipBenefitDefinition");

            migrationBuilder.RenameTable(
                name: "Industry",
                schema: "public",
                newName: "Industry");

            migrationBuilder.RenameTable(
                name: "InboxMessage",
                schema: "public",
                newName: "InboxMessage");

            migrationBuilder.RenameTable(
                name: "CompanyIndustry",
                schema: "public",
                newName: "CompanyIndustry");

            migrationBuilder.RenameTable(
                name: "Company",
                schema: "public",
                newName: "Company");

            migrationBuilder.RenameTable(
                name: "BusinessRegistrationHistory",
                schema: "public",
                newName: "BusinessRegistrationHistory");

            migrationBuilder.RenameTable(
                name: "BusinessRegistrationDocument",
                schema: "public",
                newName: "BusinessRegistrationDocument");

            migrationBuilder.RenameTable(
                name: "BusinessRegistration",
                schema: "public",
                newName: "BusinessRegistration");

            migrationBuilder.RenameTable(
                name: "AssociationAiPolicy",
                schema: "public",
                newName: "AssociationAiPolicy");
        }
    }
}
