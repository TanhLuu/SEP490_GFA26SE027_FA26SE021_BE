using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveKnowledgeDocumentCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AssociationKnowledgeDocument_KnowledgeDocumentCategory_cate~",
                table: "AssociationKnowledgeDocument");

            migrationBuilder.DropTable(
                name: "KnowledgeDocumentCategory");

            migrationBuilder.DropIndex(
                name: "IX_AssociationKnowledgeDocument_category",
                table: "AssociationKnowledgeDocument");

            migrationBuilder.DropColumn(
                name: "category",
                table: "AssociationKnowledgeDocument");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "AssociationKnowledgeDocument",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "KnowledgeDocumentCategory",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KnowledgeDocumentCategory", x => x.code);
                });

            migrationBuilder.InsertData(
                table: "KnowledgeDocumentCategory",
                columns: new[] { "code", "display_order", "name", "status", "version" },
                values: new object[,]
                {
                    { "CHARTER", 10, "Điều lệ", "ACTIVE", 0L },
                    { "GUIDE", 30, "Hướng dẫn", "ACTIVE", 0L },
                    { "REGULATION", 20, "Quy chế", "ACTIVE", 0L }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssociationKnowledgeDocument_category",
                table: "AssociationKnowledgeDocument",
                column: "category");

            migrationBuilder.AddForeignKey(
                name: "FK_AssociationKnowledgeDocument_KnowledgeDocumentCategory_cate~",
                table: "AssociationKnowledgeDocument",
                column: "category",
                principalTable: "KnowledgeDocumentCategory",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
