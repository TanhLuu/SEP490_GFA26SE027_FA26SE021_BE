using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ProductCategoryId",
                table: "BusinessNeed",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductCategory",
                columns: table => new
                {
                    ProductCategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCategory", x => x.ProductCategoryId);
                    table.CheckConstraint("CK_ProductCategory_Code", "length(\"Code\") BETWEEN 1 AND 50");
                    table.CheckConstraint("CK_ProductCategory_Name", "length(trim(\"Name\")) BETWEEN 1 AND 150");
                    table.CheckConstraint("CK_ProductCategory_Parent", "\"ParentId\" IS NULL OR \"ParentId\" <> \"ProductCategoryId\"");
                    table.CheckConstraint("CK_ProductCategory_SortOrder", "\"SortOrder\" >= 0");
                    table.ForeignKey(
                        name: "FK_ProductCategory_ProductCategory_ParentId",
                        column: x => x.ParentId,
                        principalTable: "ProductCategory",
                        principalColumn: "ProductCategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessNeed_ProductCategoryId_Status",
                table: "BusinessNeed",
                columns: new[] { "ProductCategoryId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategory_Code",
                table: "ProductCategory",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategory_ParentId_Name",
                table: "ProductCategory",
                columns: new[] { "ParentId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessNeed_ProductCategory_ProductCategoryId",
                table: "BusinessNeed",
                column: "ProductCategoryId",
                principalTable: "ProductCategory",
                principalColumn: "ProductCategoryId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION public.product_category_depth_guard() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW."ParentId" IS NOT NULL THEN
                        PERFORM 1 FROM public."ProductCategory" p
                            WHERE p."ProductCategoryId" = NEW."ParentId" AND p."ParentId" IS NULL FOR SHARE;
                        IF NOT FOUND OR EXISTS (SELECT 1 FROM public."ProductCategory" c WHERE c."ParentId" = NEW."ProductCategoryId") THEN
                            RAISE EXCEPTION 'Product categories allow only a root and its leaves'
                                USING ERRCODE = '23514', CONSTRAINT = 'CK_ProductCategory_Depth';
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$;
                DROP TRIGGER IF EXISTS product_category_depth_guard ON public."ProductCategory";
                CREATE TRIGGER product_category_depth_guard BEFORE INSERT OR UPDATE OF "ParentId" ON public."ProductCategory"
                    FOR EACH ROW EXECUTE FUNCTION public.product_category_depth_guard();
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_ProductCategory_ParentNormalizedName"
                    ON public."ProductCategory" ("ParentId", lower("Name")) NULLS NOT DISTINCT;
                -- Reference categories are initialized by B2BNetworkingSeed.

                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS product_category_depth_guard ON public.\"ProductCategory\"; DROP FUNCTION IF EXISTS public.product_category_depth_guard();");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessNeed_ProductCategory_ProductCategoryId",
                table: "BusinessNeed");

            migrationBuilder.DropTable(
                name: "ProductCategory");

            migrationBuilder.DropIndex(
                name: "IX_BusinessNeed_ProductCategoryId_Status",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "ProductCategoryId",
                table: "BusinessNeed");
        }
    }
}
