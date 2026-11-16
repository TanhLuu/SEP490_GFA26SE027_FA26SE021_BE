using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using BizConnect.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Seeding;

/// <summary>Starting trade catalogs. Existing labels, status and conversions are preserved.</summary>
public sealed class B2BNetworkingSeed(B2BNetworkingDbContext db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732819, 1)", ct);
        var initialized = await SystemSeedState.IsCompleteAsync(db, ct);
        if (initialized) return;
        await db.Database.ExecuteSqlRawAsync(ReferenceSql, ct);
        await SystemSeedState.CompleteAsync(db, ct);
        await tx.CommitAsync(ct);
    }

    private const string ReferenceSql = """
CREATE TEMP TABLE bc_unit_seed (ord int, code text, name text, aliases text[], base_code text, factor numeric(24,10), unit_id uuid, created boolean NOT NULL DEFAULT false) ON COMMIT DROP;
INSERT INTO bc_unit_seed (ord, code, name, aliases, base_code, factor) VALUES
 (1, 'KG', 'kg', ARRAY['kilogram','ki-lô-gam','kilôgam','ký','kí'], NULL, NULL),
 (2, 'G', 'g', ARRAY['gam','gram'], 'KG', 0.001),
 (3, 'MG', 'mg', ARRAY['miligam','milligram'], 'KG', 0.000001),
 (4, 'YEN', 'yến', ARRAY[]::text[], 'KG', 10),
 (5, 'TA', 'tạ', ARRAY[]::text[], 'KG', 100),
 (6, 'TAN', 'tấn', ARRAY[]::text[], 'KG', 1000),
 (7, 'LB', 'pound (lb)', ARRAY['lb','pound'], 'KG', 0.45359237),
 (8, 'OZ', 'ounce khối lượng (oz)', ARRAY[]::text[], 'KG', 0.0283495231),
 (10, 'L', 'lít', ARRAY['lit','l','liter','litre'], NULL, NULL),
 (11, 'ML', 'ml', ARRAY['mililit','mililít','milliliter'], 'L', 0.001),
 (12, 'M3', 'm³', ARRAY['m3','khối','mét khối'], 'L', 1000),
 (13, 'FLOZ', 'fl oz (Mỹ)', ARRAY['fl oz'], 'L', 0.0295735296),
 (14, 'GAL', 'gallon (Mỹ)', ARRAY['gallon'], 'L', 3.785411784),
 (15, 'BBL', 'thùng dầu (bbl)', ARRAY['bbl','barrel'], 'L', 158.987294928),
 (20, 'M', 'm', ARRAY['mét','mét dài','md'], NULL, NULL),
 (21, 'MM', 'mm', ARRAY['milimét','milimet'], 'M', 0.001),
 (22, 'CM', 'cm', ARRAY['xentimét','centimet','centimét'], 'M', 0.01),
 (23, 'KM', 'km', ARRAY['kilômét','kilomet'], 'M', 1000),
 (24, 'IN', 'inch', ARRAY[]::text[], 'M', 0.0254),
 (25, 'FT', 'foot (ft)', ARRAY['ft','feet'], 'M', 0.3048),
 (26, 'YD', 'yard', ARRAY['yd'], 'M', 0.9144),
 (30, 'M2', 'm²', ARRAY['m2','mét vuông'], NULL, NULL),
 (31, 'CM2', 'cm²', ARRAY['cm2'], 'M2', 0.0001),
 (32, 'HA', 'ha', ARRAY['hecta','héc-ta','hécta'], 'M2', 10000),
 (33, 'KM2', 'km²', ARRAY['km2'], 'M2', 1000000),
 (34, 'FT2', 'ft²', ARRAY['ft2','sq ft'], 'M2', 0.09290304),
 (40, 'CAI', 'cái', ARRAY[]::text[], NULL, NULL),
 (41, 'TA12', 'tá', ARRAY[]::text[], 'CAI', 12),
 (42, 'QUA', 'quả', ARRAY[]::text[], NULL, NULL),
 (43, 'TRAI', 'trái', ARRAY[]::text[], 'QUA', 1),
 (50, 'KWH', 'kWh', ARRAY['số điện'], NULL, NULL),
 (51, 'WH', 'Wh', ARRAY[]::text[], 'KWH', 0.001),
 (52, 'MWH', 'MWh', ARRAY[]::text[], 'KWH', 1000),
 (60, 'TEU', 'TEU', ARRAY[]::text[], NULL, NULL),
 (61, 'C20', 'container 20 feet', ARRAY['cont 20','container 20ft'], 'TEU', 1),
 (62, 'C40', 'container 40 feet', ARRAY['cont 40','container 40ft'], 'TEU', 2),
 (70, 'PIECE', 'chiếc', ARRAY[]::text[], NULL, NULL),
 (71, 'ANIMAL', 'con', ARRAY[]::text[], NULL, NULL),
 (72, 'TREE', 'cây', ARRAY[]::text[], NULL, NULL),
 (73, 'TABLET', 'viên', ARRAY[]::text[], NULL, NULL),
 (74, 'SHEET', 'tờ', ARRAY[]::text[], NULL, NULL),
 (75, 'SET', 'bộ', ARRAY[]::text[], NULL, NULL),
 (76, 'PAIR', 'đôi', ARRAY[]::text[], NULL, NULL),
 (77, 'COUPLE', 'cặp', ARRAY[]::text[], NULL, NULL),
 (78, 'BUNDLE', 'bó', ARRAY[]::text[], NULL, NULL),
 (79, 'PANEL', 'tấm', ARRAY[]::text[], NULL, NULL),
 (80, 'BAR', 'thanh', ARRAY[]::text[], NULL, NULL),
 (81, 'CARTON', 'thùng', ARRAY[]::text[], NULL, NULL),
 (82, 'BOX', 'hộp', ARRAY[]::text[], NULL, NULL),
 (83, 'SACK', 'bao', ARRAY[]::text[], NULL, NULL),
 (84, 'PACK', 'gói', ARRAY[]::text[], NULL, NULL),
 (85, 'BAG', 'túi', ARRAY[]::text[], NULL, NULL),
 (86, 'BALE', 'kiện', ARRAY[]::text[], NULL, NULL),
 (87, 'BOTTLE', 'chai', ARRAY[]::text[], NULL, NULL),
 (88, 'TIN', 'lon', ARRAY[]::text[], NULL, NULL),
 (89, 'JERRYCAN', 'can', ARRAY[]::text[], NULL, NULL),
 (90, 'DRUM', 'phuy', ARRAY[]::text[], NULL, NULL),
 (91, 'CRATE', 'két', ARRAY[]::text[], NULL, NULL),
 (92, 'TRAY', 'khay', ARRAY[]::text[], NULL, NULL),
 (93, 'BLISTER', 'vỉ', ARRAY[]::text[], NULL, NULL),
 (94, 'JAR', 'lọ', ARRAY[]::text[], NULL, NULL),
 (95, 'TUBE', 'ống', ARRAY[]::text[], NULL, NULL),
 (96, 'ROLL', 'cuộn', ARRAY[]::text[], NULL, NULL),
 (97, 'REAM', 'ram', ARRAY[]::text[], NULL, NULL),
 (98, 'BASKET', 'sọt', ARRAY[]::text[], NULL, NULL),
 (99, 'PALLET', 'pallet', ARRAY[]::text[], NULL, NULL),
 (100, 'LOT', 'lô', ARRAY[]::text[], NULL, NULL),
 (110, 'HOUR', 'giờ', ARRAY[]::text[], NULL, NULL),
 (111, 'DAY', 'ngày', ARRAY[]::text[], NULL, NULL),
 (112, 'WEEK', 'tuần', ARRAY[]::text[], NULL, NULL),
 (113, 'MONTH', 'tháng', ARRAY[]::text[], NULL, NULL),
 (114, 'YEAR', 'năm', ARRAY[]::text[], NULL, NULL),
 (115, 'TIMES', 'lượt', ARRAY[]::text[], NULL, NULL),
 (116, 'TRIP', 'chuyến', ARRAY[]::text[], NULL, NULL),
 (117, 'PORTION', 'suất', ARRAY[]::text[], NULL, NULL);

DO $seed$
DECLARE r record; found uuid;
BEGIN
  FOR r IN SELECT * FROM bc_unit_seed ORDER BY ord LOOP
    found := NULL;
    SELECT u."MeasurementUnitId" INTO found FROM "MeasurementUnit" u
     WHERE (u."Code" = 'DVT-STD-' || r.code OR lower(btrim(u."Name")) = ANY (r.aliases || lower(r.name)))
       AND NOT EXISTS (SELECT 1 FROM bc_unit_seed s WHERE s.unit_id = u."MeasurementUnitId")
     ORDER BY (u."Code" = 'DVT-STD-' || r.code) DESC, u."CreatedAt", u."MeasurementUnitId"
     LIMIT 1;
    IF found IS NULL THEN
      found := md5('bizconnect:unit:' || r.code)::uuid;
      UPDATE bc_unit_seed SET created = true WHERE code = r.code;
      INSERT INTO "MeasurementUnit" ("MeasurementUnitId", "Code", "Name", "IsActive", "Version", "CreatedAt", "UpdatedAt")
      VALUES (found, 'DVT-STD-' || r.code, r.name, TRUE, 0, now(), now());
    END IF;
    UPDATE bc_unit_seed SET unit_id = found WHERE code = r.code;
  END LOOP;
END
$seed$;

UPDATE "MeasurementUnit" u
   SET "BaseUnitId" = b.unit_id, "FactorToBase" = s.factor, "Version" = u."Version" + 1, "UpdatedAt" = now()
  FROM bc_unit_seed s JOIN bc_unit_seed b ON b.code = s.base_code
 WHERE u."MeasurementUnitId" = s.unit_id AND s.created
   AND u."BaseUnitId" IS NULL AND u."FactorToBase" IS NULL
   AND NOT EXISTS (SELECT 1 FROM "MeasurementUnit" d WHERE d."BaseUnitId" = u."MeasurementUnitId")
   AND NOT EXISTS (SELECT 1 FROM "MeasurementUnit" bb WHERE bb."MeasurementUnitId" = b.unit_id AND bb."BaseUnitId" IS NOT NULL);

DROP TABLE bc_unit_seed;

CREATE TEMP TABLE bc_category_seed (id uuid, parent_id uuid, code text, name text, sort_order int) ON COMMIT DROP;
INSERT INTO bc_category_seed VALUES
('5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', NULL, 'FOOD', 'Nông sản và thực phẩm', 10),
('31ca89a5-0d46-5056-80ef-eb9cf734f548', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_COFFEE', 'Cà phê', 10),
('fa6fad88-0f0e-5731-9d92-ab7bf258a6e1', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_GRAIN', 'Gạo và ngũ cốc', 20),
('f100ac8e-3a6e-50a9-bc43-451e26b3b8db', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_FRUIT', 'Rau củ và trái cây', 30),
('d99bb0b2-eb19-5490-970e-7ffff6754245', '5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc', 'FOOD_PROCESSED', 'Thực phẩm chế biến', 40),
('154d56fa-a94e-570a-b1ea-91f2a79a0bab', NULL, 'TEXTILE', 'Dệt may và da giày', 20),
('7b84a108-53ad-5dab-89f2-da0c43d302d9', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_FABRIC', 'Vải và nguyên liệu', 10),
('882d1367-a922-50ef-8525-761d87f96c11', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_GARMENT', 'Quần áo', 20),
('0c0db46a-b953-58bf-88d9-e60a453a3d29', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_SHOES', 'Giày dép', 30),
('0a9ef409-5247-5a7f-9b04-f7e5caa5b88c', '154d56fa-a94e-570a-b1ea-91f2a79a0bab', 'TEXTILE_BAGS', 'Túi xách và phụ kiện', 40),
('9774ab23-d657-55e2-bbf0-6df8110ab721', NULL, 'CONSTRUCTION', 'Vật liệu xây dựng', 30),
('245b5626-79bf-5647-9f6c-b0c8fa5b9139', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_STEEL', 'Sắt thép', 10),
('39b02a5d-c4f3-5e6a-8483-e656c412aa39', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_CEMENT', 'Xi măng', 20),
('ce894491-d781-52be-af0b-9cf9ea48ffbd', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_BRICKS', 'Gạch và đá', 30),
('3b4d7d23-a61f-5833-920c-d7fd69ab3d13', '9774ab23-d657-55e2-bbf0-6df8110ab721', 'CONSTRUCTION_FINISHING', 'Vật liệu hoàn thiện', 40),
('431ff4c9-d004-5277-94b7-7c2c8afb495b', NULL, 'MECHANICAL', 'Cơ khí và máy móc', 40),
('27e78ee0-7b0d-5833-a7f6-f28f519a3010', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_METAL', 'Sản phẩm cơ khí', 10),
('5a5651dd-a5c8-5153-8246-d1c733c9b7df', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_MACHINES', 'Máy móc thiết bị', 20),
('020e4773-4e8c-5091-a4bd-f0c1151943d7', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_TOOLS', 'Dụng cụ', 30),
('a56f743b-c533-5d74-a7a3-5f6047aad223', '431ff4c9-d004-5277-94b7-7c2c8afb495b', 'MECHANICAL_PARTS', 'Phụ tùng', 40),
('e29e4b5f-1aa6-5c26-82be-acafdc553980', NULL, 'ELECTRONICS', 'Điện, điện tử', 50),
('c2c7c9d9-b63c-550b-99b1-ae848333e582', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_COMPONENTS', 'Linh kiện điện tử', 10),
('8f03a4d2-df1f-5fe8-8579-404fd39b5799', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_CABLES', 'Dây và cáp điện', 20),
('510740a6-a4e2-570a-af38-07a9058c6e4b', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_AUTOMATION', 'Thiết bị tự động hóa', 30),
('99d0811b-cbf8-5eea-a19a-ec6d815a1843', 'e29e4b5f-1aa6-5c26-82be-acafdc553980', 'ELECTRONICS_APPLIANCES', 'Thiết bị điện', 40),
('0b26fadc-deea-5c05-8903-fad3a5e22fd0', NULL, 'CHEMICAL_PLASTIC', 'Hóa chất và nhựa', 60),
('f4205fe1-29f5-534d-bb21-a14b86054f33', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_RESIN', 'Hạt nhựa', 10),
('9a079fa6-e74d-5b8b-a13a-ca67b2a8be11', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_PLASTIC', 'Sản phẩm nhựa', 20),
('55e98289-4de7-519d-af81-35450097ac69', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_CHEMICALS', 'Hóa chất công nghiệp', 30),
('e57d2a23-4ec7-5a1c-bf38-0fafb552e3ce', '0b26fadc-deea-5c05-8903-fad3a5e22fd0', 'CHEMICAL_PLASTIC_CLEANING', 'Hóa phẩm tẩy rửa', 40),
('9fbada28-c547-5dea-a371-befc5f6f1bf1', NULL, 'PACKAGING', 'Bao bì và in ấn', 70),
('be2da214-397c-52c2-84cf-886eac4d7134', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_CARTON', 'Bao bì carton', 10),
('618b7bb8-1454-516c-8e97-0595a30a0ed7', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PAPER', 'Bao bì giấy', 20),
('e96ae91b-d8b6-575c-ad36-8bff8723cbbb', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PLASTIC', 'Bao bì nhựa', 30),
('d3f8562d-8463-5b88-91d7-90e266c183cd', '9fbada28-c547-5dea-a371-befc5f6f1bf1', 'PACKAGING_PRINTING', 'Dịch vụ in ấn', 40),
('cfa4e117-1882-5b55-a0a1-939f61c7fc39', NULL, 'LOGISTICS', 'Logistics và kho bãi', 80),
('f8a05f15-402e-5042-840a-fa37d259abeb', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_TRANSPORT', 'Vận tải', 10),
('aad6b40c-6f5a-510f-a4f2-385d7533004d', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_WAREHOUSE', 'Kho bãi', 20),
('13f81210-9a36-561f-9e9f-f3775584e9bd', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_CUSTOMS', 'Dịch vụ hải quan', 30),
('76bcb7b2-ea82-5b9e-b48f-7f08c2f8a675', 'cfa4e117-1882-5b55-a0a1-939f61c7fc39', 'LOGISTICS_FULFILLMENT', 'Đóng gói và hoàn tất đơn hàng', 40),
('8adafbd2-9026-5a05-8af8-ff8cc6bf421d', NULL, 'BUSINESS_SERVICE', 'Dịch vụ doanh nghiệp', 90),
('4fa6c536-b55d-5f9b-994f-3a9d53eb097f', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_SOFTWARE', 'Phần mềm và công nghệ', 10),
('8ee5f2ad-7696-5a29-8e40-418e375ce5f9', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_ACCOUNTING', 'Kế toán và thuế', 20),
('13bf6115-0d13-5832-901f-8a7a3a0fb36a', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_MARKETING', 'Truyền thông và tiếp thị', 30),
('9f08a234-2e94-5033-9796-be47b759ed67', '8adafbd2-9026-5a05-8af8-ff8cc6bf421d', 'BUSINESS_SERVICE_CONSULTING', 'Tư vấn doanh nghiệp', 40),
('23dc75aa-2e0c-5773-8a5e-266f9416ed75', NULL, 'OTHER', 'Khác', 100),
('2a82502d-bd6a-58ff-9087-171b995522ef', '23dc75aa-2e0c-5773-8a5e-266f9416ed75', 'OTHER_OTHER', 'Khác', 10);
INSERT INTO public."ProductCategory" ("ProductCategoryId","ParentId","Code","Name","SortOrder","IsActive","Version","CreatedAt","UpdatedAt")
SELECT id,NULL,code,name,sort_order,true,0,now(),now() FROM bc_category_seed WHERE parent_id IS NULL
ON CONFLICT DO NOTHING;
INSERT INTO public."ProductCategory" ("ProductCategoryId","ParentId","Code","Name","SortOrder","IsActive","Version","CreatedAt","UpdatedAt")
SELECT child.id,parent."ProductCategoryId",child.code,child.name,NULL,parent."IsActive",0,now(),now()
FROM bc_category_seed child JOIN bc_category_seed root ON root.id=child.parent_id
JOIN public."ProductCategory" parent ON parent."Code"=root.code AND parent."ParentId" IS NULL
ON CONFLICT DO NOTHING;
""";
}

public sealed class B2BNetworkingSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<B2BNetworkingSeed>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
