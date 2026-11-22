using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePackageBenefitsText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "benefits",
                table: "MembershipPackageVersion");

            migrationBuilder.DropColumn(
                name: "benefits",
                table: "MembershipPackage");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "benefits",
                table: "MembershipPackageVersion",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "benefits",
                table: "MembershipPackage",
                type: "text",
                nullable: false,
                defaultValue: "");
        }
    }
}
