using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableRequiredRegistrationDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_system_required",
                table: "RegistrationDocumentType",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "RegistrationDocumentType",
                keyColumn: "document_type_id",
                keyValue: new Guid("b836c745-9d49-4a54-8578-02f5d1ad0001"),
                column: "is_system_required",
                value: true);

            migrationBuilder.UpdateData(
                table: "RegistrationDocumentType",
                keyColumn: "document_type_id",
                keyValue: new Guid("b836c745-9d49-4a54-8578-02f5d1ad0002"),
                column: "is_system_required",
                value: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationDocumentType_system_required",
                table: "RegistrationDocumentType",
                sql: "NOT \"is_system_required\" OR \"is_required\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationDocumentType_system_required",
                table: "RegistrationDocumentType");

            migrationBuilder.DropColumn(
                name: "is_system_required",
                table: "RegistrationDocumentType");
        }
    }
}
