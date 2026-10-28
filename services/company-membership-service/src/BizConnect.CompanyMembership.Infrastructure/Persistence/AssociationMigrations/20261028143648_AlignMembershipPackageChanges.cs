using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    public partial class AlignMembershipPackageChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "operation",
                table: "MembershipPackageSubscription",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "PURCHASE");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "replaced_at",
                table: "MembershipPackageSubscription",
                type: "timestamp with time zone",
                nullable: true);


            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_operation",
                table: "MembershipPackageSubscription",
                sql: "operation IN ('PURCHASE','RENEW','CHANGE_PLAN')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_replaced",
                table: "MembershipPackageSubscription",
                sql: "replaced_at IS NULL OR (status = 'PAID' AND replaced_at >= starts_at AND replaced_at <= ends_at)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_operation",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_replaced",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "operation",
                table: "MembershipPackageSubscription");

            migrationBuilder.DropColumn(
                name: "replaced_at",
                table: "MembershipPackageSubscription");
        }
    }
}
