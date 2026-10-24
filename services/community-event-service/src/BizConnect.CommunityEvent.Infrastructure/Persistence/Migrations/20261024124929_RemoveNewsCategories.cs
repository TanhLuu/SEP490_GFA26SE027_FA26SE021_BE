using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveNewsCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_articles_content_categories_category_id",
                table: "articles");

            migrationBuilder.DropTable(
                name: "content_categories");

            migrationBuilder.DropIndex(
                name: "IX_articles_category_id",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "category_id",
                table: "articles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Schema rollback only: removed categories/assignments cannot be recovered.
            migrationBuilder.AddColumn<Guid>(
                name: "category_id",
                table: "articles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "content_categories",
                columns: table => new
                {
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_categories", x => x.category_id);
                    table.CheckConstraint("ck_content_categories_status", "status IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_articles_category_id",
                table: "articles",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ux_content_categories_tenant_name",
                table: "content_categories",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_articles_content_categories_category_id",
                table: "articles",
                column: "category_id",
                principalTable: "content_categories",
                principalColumn: "category_id",
                onDelete: ReferentialAction.Restrict);

            // This table existed when EnableTenantRowSecurity ran. Preserve that protection
            // when rolling back, including when the migration runs in an association schema.
            migrationBuilder.Sql("""
                ALTER TABLE content_categories ENABLE ROW LEVEL SECURITY;
                ALTER TABLE content_categories FORCE ROW LEVEL SECURITY;
                CREATE POLICY bizconnect_tenant_isolation ON content_categories
                    USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant'
                        OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant'
                        OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                """);
        }
    }
}
