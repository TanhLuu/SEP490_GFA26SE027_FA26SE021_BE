using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FlattenCompanyContactInformation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "Company",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "email",
                table: "Company",
                type: "varchar(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "Company",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);
            // Stop rather than silently discard ambiguous contact data on other installations.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "CompanyContact"
                        WHERE contact_type IN ('EMAIL', 'PHONE', 'ADDRESS') AND NULLIF(btrim(value), '') IS NOT NULL
                        GROUP BY company_id, contact_type HAVING count(DISTINCT btrim(value)) > 1) THEN
                        RAISE EXCEPTION 'Multiple company contact values require manual consolidation before migration';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "CompanyContact" WHERE
                        (contact_type = 'EMAIL' AND length(btrim(value)) > 320) OR
                        (contact_type = 'PHONE' AND length(btrim(value)) > 50) OR
                        (contact_type = 'ADDRESS' AND length(btrim(value)) > 500) OR
                        (contact_type NOT IN ('EMAIL', 'PHONE', 'ADDRESS') AND NULLIF(btrim(value), '') IS NOT NULL)) THEN
                        RAISE EXCEPTION 'Unsupported company contact data requires manual consolidation before migration';
                    END IF;
                END $$;
                UPDATE "Company" c SET email = v.email, phone = v.phone, address = v.address
                FROM (SELECT company_id,
                    max(NULLIF(btrim(value), '')) FILTER (WHERE contact_type = 'EMAIL') AS email,
                    max(NULLIF(btrim(value), '')) FILTER (WHERE contact_type = 'PHONE') AS phone,
                    max(NULLIF(btrim(value), '')) FILTER (WHERE contact_type = 'ADDRESS') AS address
                    FROM "CompanyContact" GROUP BY company_id) v
                WHERE c.company_id = v.company_id;
                UPDATE "Company" SET version = version + 1, updated_at = CURRENT_TIMESTAMP;
                """);
            migrationBuilder.DropTable(
                name: "CompanyContact");

            migrationBuilder.DropTable(
                name: "CompanyVisibilityPolicy");

            migrationBuilder.DropTable(
                name: "ProductService");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "address",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "email",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "Company");

            migrationBuilder.CreateTable(
                name: "CompanyContact",
                columns: table => new
                {
                    company_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    label = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyContact", x => x.company_contact_id);
                    table.CheckConstraint("CK_CompanyContact_contact_type", "\"contact_type\" IN ('EMAIL', 'PHONE', 'ADDRESS', 'OTHER')");
                    table.CheckConstraint("CK_CompanyContact_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyContact_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyVisibilityPolicy",
                columns: table => new
                {
                    visibility_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyVisibilityPolicy", x => x.visibility_policy_id);
                    table.CheckConstraint("CK_CompanyVisibilityPolicy_resource_type", "\"resource_type\" IN ('PROFILE', 'CONTACT', 'PRODUCT_SERVICE')");
                    table.CheckConstraint("CK_CompanyVisibilityPolicy_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyVisibilityPolicy_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductService",
                columns: table => new
                {
                    product_service_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_text = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductService", x => x.product_service_id);
                    table.CheckConstraint("CK_ProductService_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
                    table.CheckConstraint("CK_ProductService_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_ProductService_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyContact_company_id_contact_type",
                table: "CompanyContact",
                columns: new[] { "company_id", "contact_type" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyVisibilityPolicy_company_id_resource_type",
                table: "CompanyVisibilityPolicy",
                columns: new[] { "company_id", "resource_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductService_company_id",
                table: "ProductService",
                column: "company_id");
        }
    }
}
