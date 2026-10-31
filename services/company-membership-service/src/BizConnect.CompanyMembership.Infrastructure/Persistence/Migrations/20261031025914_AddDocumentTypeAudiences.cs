using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentTypeAudiences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationDocumentType_required",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.AddColumn<bool>(
                name: "for_association",
                schema: "public",
                table: "RegistrationDocumentType",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "for_business",
                schema: "public",
                table: "RegistrationDocumentType",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "required_for_association",
                schema: "public",
                table: "RegistrationDocumentType",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                schema: "public",
                table: "RegistrationDocumentType",
                keyColumn: "document_type_id",
                keyValue: new Guid("b836c745-9d49-4a54-8578-02f5d1ad0001"),
                column: "for_business",
                value: true);

            migrationBuilder.UpdateData(
                schema: "public",
                table: "RegistrationDocumentType",
                keyColumn: "document_type_id",
                keyValue: new Guid("b836c745-9d49-4a54-8578-02f5d1ad0002"),
                column: "for_business",
                value: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationDocumentType_audience",
                schema: "public",
                table: "RegistrationDocumentType",
                sql: "\"status\" <> 'ACTIVE' OR \"for_business\" OR \"for_association\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationDocumentType_required",
                schema: "public",
                table: "RegistrationDocumentType",
                sql: "(NOT \"is_required\" OR (\"status\" = 'ACTIVE' AND \"for_business\")) AND (NOT \"required_for_association\" OR (\"status\" = 'ACTIVE' AND \"for_association\"))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationDocumentType_audience",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RegistrationDocumentType_required",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.DropColumn(
                name: "for_association",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.DropColumn(
                name: "for_business",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.DropColumn(
                name: "required_for_association",
                schema: "public",
                table: "RegistrationDocumentType");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RegistrationDocumentType_required",
                schema: "public",
                table: "RegistrationDocumentType",
                sql: "NOT \"is_required\" OR \"status\" = 'ACTIVE'");
        }
    }
}
