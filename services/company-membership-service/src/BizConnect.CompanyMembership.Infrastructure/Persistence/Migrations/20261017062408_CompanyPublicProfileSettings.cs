using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompanyPublicProfileSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "public_show_address",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "public_show_description",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "public_show_email",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "public_show_founded_date",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "public_show_phone",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "public_show_address",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "public_show_description",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "public_show_email",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "public_show_founded_date",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "public_show_phone",
                table: "Company");
        }
    }
}
