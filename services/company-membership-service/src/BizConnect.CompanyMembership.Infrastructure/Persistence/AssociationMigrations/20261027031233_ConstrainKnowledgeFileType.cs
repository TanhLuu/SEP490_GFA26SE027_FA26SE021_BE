using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    public partial class ConstrainKnowledgeFileType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_KnowledgeDocument_file_type",
                table: "AssociationKnowledgeDocument",
                sql: "detected_file_type IS NULL OR detected_file_type IN ('TXT','PDF','DOCX','DOC')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_KnowledgeDocument_file_type",
                table: "AssociationKnowledgeDocument");
        }
    }
}
