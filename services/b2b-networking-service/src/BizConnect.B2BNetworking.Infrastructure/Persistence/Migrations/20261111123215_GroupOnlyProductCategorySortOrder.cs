using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GroupOnlyProductCategorySortOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductCategory_SortOrder",
                table: "ProductCategory");

            migrationBuilder.AlterColumn<int>(
                name: "SortOrder",
                table: "ProductCategory",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.Sql("UPDATE public.\"ProductCategory\" SET \"SortOrder\" = NULL WHERE \"ParentId\" IS NOT NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductCategory_SortOrder",
                table: "ProductCategory",
                sql: "(\"ParentId\" IS NULL AND \"SortOrder\" IS NOT NULL AND \"SortOrder\" >= 0) OR (\"ParentId\" IS NOT NULL AND \"SortOrder\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductCategory_SortOrder",
                table: "ProductCategory");

            migrationBuilder.Sql("UPDATE public.\"ProductCategory\" SET \"SortOrder\" = 0 WHERE \"ParentId\" IS NOT NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "SortOrder",
                table: "ProductCategory",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductCategory_SortOrder",
                table: "ProductCategory",
                sql: "\"SortOrder\" >= 0");
        }
    }
}
