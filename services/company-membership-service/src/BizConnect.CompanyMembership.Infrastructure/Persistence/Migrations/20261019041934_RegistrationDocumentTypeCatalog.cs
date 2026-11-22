using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegistrationDocumentTypeCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrationDocumentType",
                columns: table => new
                {
                    document_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationDocumentType", x => x.document_type_id);
                    table.UniqueConstraint("AK_RegistrationDocumentType_code", x => x.code);
                    table.CheckConstraint("CK_RegistrationDocumentType_name", "length(trim(\"name\")) > 0");
                    table.CheckConstraint("CK_RegistrationDocumentType_required", "NOT \"is_required\" OR \"status\" = 'ACTIVE'");
                    table.CheckConstraint("CK_RegistrationDocumentType_status", "\"status\" IN ('ACTIVE','INACTIVE')");
                });


            // Preserve existing dossier classifications; unused defaults are provided by the service seed.
            migrationBuilder.Sql(BizConnect.CompanyMembership.Infrastructure.Persistence.Seeding.CompanyMembershipSeed.LegacyDocumentTypesSql);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRegistrationDocument_document_type",
                table: "BusinessRegistrationDocument",
                column: "document_type");

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessRegistrationDocument_RegistrationDocumentType_docum~",
                table: "BusinessRegistrationDocument",
                column: "document_type",
                principalTable: "RegistrationDocumentType",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessRegistrationDocument_RegistrationDocumentType_docum~",
                table: "BusinessRegistrationDocument");

            migrationBuilder.DropTable(
                name: "RegistrationDocumentType");

            migrationBuilder.DropIndex(
                name: "IX_BusinessRegistrationDocument_document_type",
                table: "BusinessRegistrationDocument");
        }
    }
}
