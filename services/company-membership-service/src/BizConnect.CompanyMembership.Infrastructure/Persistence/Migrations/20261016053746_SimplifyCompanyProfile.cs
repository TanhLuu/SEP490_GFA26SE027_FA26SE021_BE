using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyCompanyProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "CompanyContact" WHERE contact_type = 'WEBSITE';
                DELETE FROM "CompanyVisibilityPolicy" WHERE resource_type = 'CAPABILITY';
                UPDATE "Company" SET version = version + 1, updated_at = CURRENT_TIMESTAMP;
                """);

            migrationBuilder.DropTable(
                name: "CompanyCapability");

            migrationBuilder.DropTable(
                name: "CompanyMarket");

            migrationBuilder.DropTable(
                name: "CompanyRepresentative");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVisibilityPolicy_resource_type",
                table: "CompanyVisibilityPolicy");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyContact_contact_type",
                table: "CompanyContact");

            migrationBuilder.DropColumn(
                name: "is_primary",
                table: "CompanyIndustry");

            migrationBuilder.DropColumn(
                name: "is_primary",
                table: "CompanyContact");

            migrationBuilder.DropColumn(
                name: "company_size",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "website_url",
                table: "Company");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVisibilityPolicy_resource_type",
                table: "CompanyVisibilityPolicy",
                sql: "\"resource_type\" IN ('PROFILE', 'CONTACT', 'PRODUCT_SERVICE')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyContact_contact_type",
                table: "CompanyContact",
                sql: "\"contact_type\" IN ('EMAIL', 'PHONE', 'ADDRESS', 'OTHER')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyVisibilityPolicy_resource_type",
                table: "CompanyVisibilityPolicy");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompanyContact_contact_type",
                table: "CompanyContact");

            migrationBuilder.AddColumn<bool>(
                name: "is_primary",
                table: "CompanyIndustry",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_primary",
                table: "CompanyContact",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "company_size",
                table: "Company",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "website_url",
                table: "Company",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CompanyCapability",
                columns: table => new
                {
                    capability_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    visibility_level = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyCapability", x => x.capability_id);
                    table.CheckConstraint("CK_CompanyCapability_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
                    table.CheckConstraint("CK_CompanyCapability_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
                    table.ForeignKey(
                        name: "FK_CompanyCapability_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyMarket",
                columns: table => new
                {
                    company_market_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    market_code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    market_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    market_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyMarket", x => x.company_market_id);
                    table.CheckConstraint("CK_CompanyMarket_market_type", "\"market_type\" IN ('DOMESTIC_REGION', 'COUNTRY', 'EXPORT_MARKET')");
                    table.ForeignKey(
                        name: "FK_CompanyMarket_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyRepresentative",
                columns: table => new
                {
                    representative_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    full_name_snapshot = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    position_title = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyRepresentative", x => x.representative_id);
                    table.CheckConstraint("CK_CompanyRepresentative_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                    table.ForeignKey(
                        name: "FK_CompanyRepresentative_Company_company_id",
                        column: x => x.company_id,
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyVisibilityPolicy_resource_type",
                table: "CompanyVisibilityPolicy",
                sql: "\"resource_type\" IN ('PROFILE', 'CONTACT', 'PRODUCT_SERVICE', 'CAPABILITY')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompanyContact_contact_type",
                table: "CompanyContact",
                sql: "\"contact_type\" IN ('EMAIL', 'PHONE', 'ADDRESS', 'WEBSITE', 'OTHER')");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCapability_company_id",
                table: "CompanyCapability",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyMarket_company_id_market_type_market_code",
                table: "CompanyMarket",
                columns: new[] { "company_id", "market_type", "market_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyRepresentative_company_id_account_id",
                table: "CompanyRepresentative",
                columns: new[] { "company_id", "account_id" },
                unique: true);
        }
    }
}
