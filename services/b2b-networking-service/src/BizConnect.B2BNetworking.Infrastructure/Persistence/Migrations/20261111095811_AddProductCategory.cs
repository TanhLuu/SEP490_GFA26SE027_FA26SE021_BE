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
                INSERT INTO public."ProductCategory" ("ProductCategoryId", "ParentId", "Code", "Name", "SortOrder", "IsActive", "Version", "CreatedAt", "UpdatedAt") VALUES
                ('5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', NULL, 'FOOD', 'Nông sản và thực phẩm', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('31ca89a5-0d46-5056-80ef-eb9cf734f548', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_COFFEE', 'Cà phê', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('fa6fad88-0f0e-5731-9d92-ab7bf258a6e1', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_GRAIN', 'Gạo và ngũ cốc', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('f100ac8e-3a6e-50a9-bc43-451e26b3b8db', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_FRUIT', 'Rau củ và trái cây', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('d99bb0b2-eb19-5490-970e-7ffff6754245', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_PROCESSED', 'Thực phẩm chế biến', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('154d56fa-a94e-570a-b1ea-91f2a79a0bab', NULL, 'TEXTILE', 'Dệt may và da giày', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('7b84a108-53ad-5dab-89f2-da0c43d302d9', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_FABRIC', 'Vải và nguyên liệu', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('882d1367-a922-50ef-8525-761d87f96c11', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_GARMENT', 'Quần áo', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('0c0db46a-b953-58bf-88d9-e60a453a3d29', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_SHOES', 'Giày dép', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('0a9ef409-5247-5a7f-9b04-f7e5caa5b88c', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_BAGS', 'Túi xách và phụ kiện', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('9774ab23-d657-55e2-bbf0-6df8110ab721', NULL, 'CONSTRUCTION', 'Vật liệu xây dựng', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('245b5626-79bf-5647-9f6c-b0c8fa5b9139', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_STEEL', 'Sắt thép', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('39b02a5d-c4f3-5e6a-8483-e656c412aa39', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_CEMENT', 'Xi măng', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('ce894491-d781-52be-af0b-9cf9ea48ffbd', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_BRICKS', 'Gạch và đá', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('3b4d7d23-a61f-5833-920c-d7fd69ab3d13', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_FINISHING', 'Vật liệu hoàn thiện', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('431ff4c9-d004-5277-94b7-7c2c8afb495b', NULL, 'MECHANICAL', 'Cơ khí và máy móc', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('27e78ee0-7b0d-5833-a7f6-f28f519a3010', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_METAL', 'Sản phẩm cơ khí', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('5a5651dd-a5c8-5153-8246-d1c733c9b7df', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_MACHINES', 'Máy móc thiết bị', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('020e4773-4e8c-5091-a4bd-f0c1151943d7', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_TOOLS', 'Dụng cụ', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('a56f743b-c533-5d74-a7a3-5f6047aad223', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_PARTS', 'Phụ tùng', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('e29e4b5f-1aa6-5c26-82be-acafdc553980', NULL, 'ELECTRONICS', 'Điện, điện tử', 50, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('c2c7c9d9-b63c-550b-99b1-ae848333e582', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_COMPONENTS', 'Linh kiện điện tử', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('8f03a4d2-df1f-5fe8-8579-404fd39b5799', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_CABLES', 'Dây và cáp điện', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('510740a6-a4e2-570a-af38-07a9058c6e4b', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_AUTOMATION', 'Thiết bị tự động hóa', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('99d0811b-cbf8-5eea-a19a-ec6d815a1843', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_APPLIANCES', 'Thiết bị điện', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('0b26fadc-deea-5c05-8903-fad3a5e22fd0', NULL, 'CHEMICAL_PLASTIC', 'Hóa chất và nhựa', 60, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('f4205fe1-29f5-534d-bb21-a14b86054f33', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_RESIN', 'Hạt nhựa', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('9a079fa6-e74d-5b8b-a13a-ca67b2a8be11', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_PLASTIC', 'Sản phẩm nhựa', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('55e98289-4de7-519d-af81-35450097ac69', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_CHEMICALS', 'Hóa chất công nghiệp', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('e57d2a23-4ec7-5a1c-bf38-0fafb552e3ce', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_CLEANING', 'Hóa phẩm tẩy rửa', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('9fbada28-c547-5dea-a371-befc5f6f1bf1', NULL, 'PACKAGING', 'Bao bì và in ấn', 70, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('be2da214-397c-52c2-84cf-886eac4d7134', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_CARTON', 'Bao bì carton', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('618b7bb8-1454-516c-8e97-0595a30a0ed7', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PAPER', 'Bao bì giấy', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('e96ae91b-d8b6-575c-ad36-8bff8723cbbb', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PLASTIC', 'Bao bì nhựa', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('d3f8562d-8463-5b88-91d7-90e266c183cd', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PRINTING', 'Dịch vụ in ấn', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('cfa4e117-1882-5b55-a0a1-939f61c7fc39', NULL, 'LOGISTICS', 'Logistics và kho bãi', 80, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('f8a05f15-402e-5042-840a-fa37d259abeb', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_TRANSPORT', 'Vận tải', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('aad6b40c-6f5a-510f-a4f2-385d7533004d', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_WAREHOUSE', 'Kho bãi', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('13f81210-9a36-561f-9e9f-f3775584e9bd', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_CUSTOMS', 'Dịch vụ hải quan', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('76bcb7b2-ea82-5b9e-b48f-7f08c2f8a675', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_FULFILLMENT', 'Đóng gói và hoàn tất đơn hàng', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('8adafbd2-9026-5a05-8af8-ff8cc6bf421d', NULL, 'BUSINESS_SERVICE', 'Dịch vụ doanh nghiệp', 90, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('4fa6c536-b55d-5f9b-994f-3a9d53eb097f', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_SOFTWARE', 'Phần mềm và công nghệ', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('8ee5f2ad-7696-5a29-8e40-418e375ce5f9', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_ACCOUNTING', 'Kế toán và thuế', 20, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('13bf6115-0d13-5832-901f-8a7a3a0fb36a', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_MARKETING', 'Truyền thông và tiếp thị', 30, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('9f08a234-2e94-5033-9796-be47b759ed67', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_CONSULTING', 'Tư vấn doanh nghiệp', 40, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('23dc75aa-2e0c-5773-8a5e-266f9416ed75', NULL, 'OTHER', 'Khác', 100, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z'),
                ('2a82502d-bd6a-58ff-9087-171b995522ef', '23dc75aa-2e0c-5773-8a5e-266f9416ed75', 'OTHER_OTHER', 'Khác', 10, true, 0, '2026-11-11T00:00:00Z', '2026-11-11T00:00:00Z')
                ON CONFLICT ("Code") DO NOTHING;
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
