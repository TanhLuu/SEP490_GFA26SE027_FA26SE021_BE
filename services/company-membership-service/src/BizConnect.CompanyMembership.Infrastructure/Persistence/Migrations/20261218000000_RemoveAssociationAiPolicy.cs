using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>The assistant's disclaimer and no-evidence reply are fixed in code (AssistantNotices), so the
    /// table that let each association edit them goes away.</summary>
    public partial class RemoveAssociationAiPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssociationAiPolicy",
                schema: "public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssociationAiPolicy",
                schema: "public",
                columns: table => new
                {
                    scope_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    disclaimer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    no_evidence_message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssociationAiPolicy", x => x.scope_key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssociationAiPolicy_tenant_id",
                schema: "public",
                table: "AssociationAiPolicy",
                column: "tenant_id",
                unique: true);
        }
    }
}
