using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOrganizationUnitsAndMembershipTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"MembershipHistory\" WHERE event_type IN ('UNIT_JOINED', 'UNIT_LEFT');");

            // Tag tables may already be gone from databases where they were dropped by hand.
            migrationBuilder.Sql("DROP TABLE IF EXISTS \"MembershipTagAssignment\";");

            migrationBuilder.DropTable(
                name: "OrganizationUnitMembership");

            migrationBuilder.Sql("DROP TABLE IF EXISTS \"MembershipTag\";");

            migrationBuilder.DropTable(
                name: "OrganizationUnit");

            migrationBuilder.DropTable(
                name: "OrganizationUnitType");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MembershipTag",
                columns: table => new
                {
                    membership_tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTag", x => x.membership_tag_id);
                    table.CheckConstraint("CK_MembershipTag_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnitType",
                columns: table => new
                {
                    unit_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnitType", x => x.unit_type_id);
                    table.CheckConstraint("CK_OrganizationUnitType_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "MembershipTagAssignment",
                columns: table => new
                {
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    assigned_by_account_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTagAssignment", x => new { x.membership_id, x.membership_tag_id });
                    table.ForeignKey(
                        name: "FK_MembershipTagAssignment_MembershipTag_membership_tag_id",
                        column: x => x.membership_tag_id,
                        principalTable: "MembershipTag",
                        principalColumn: "membership_tag_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MembershipTagAssignment_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnit",
                columns: table => new
                {
                    organization_unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    parent_unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_type_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnit", x => x.organization_unit_id);
                    table.CheckConstraint("CK_OrganizationUnit_status", "\"status\" IN ('ACTIVE', 'INACTIVE', 'ARCHIVED')");
                    table.ForeignKey(
                        name: "FK_OrganizationUnit_OrganizationUnitType_unit_type_id",
                        column: x => x.unit_type_id,
                        principalTable: "OrganizationUnitType",
                        principalColumn: "unit_type_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationUnit_OrganizationUnit_parent_unit_id",
                        column: x => x.parent_unit_id,
                        principalTable: "OrganizationUnit",
                        principalColumn: "organization_unit_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationUnitMembership",
                columns: table => new
                {
                    organization_unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUnitMembership", x => new { x.organization_unit_id, x.membership_id });
                    table.CheckConstraint("CK_OrganizationUnitMembership_status", "\"status\" IN ('ACTIVE', 'LEFT')");
                    table.ForeignKey(
                        name: "FK_OrganizationUnitMembership_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationUnitMembership_OrganizationUnit_organization_un~",
                        column: x => x.organization_unit_id,
                        principalTable: "OrganizationUnit",
                        principalColumn: "organization_unit_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTag_tenant_id_name",
                table: "MembershipTag",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipTagAssignment_membership_tag_id",
                table: "MembershipTagAssignment",
                column: "membership_tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnit_parent_unit_id",
                table: "OrganizationUnit",
                column: "parent_unit_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnit_unit_type_id",
                table: "OrganizationUnit",
                column: "unit_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnitMembership_membership_id",
                table: "OrganizationUnitMembership",
                column: "membership_id");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationUnitType_tenant_id_code",
                table: "OrganizationUnitType",
                columns: new[] { "tenant_id", "code" },
                unique: true);
        }
    }
}
