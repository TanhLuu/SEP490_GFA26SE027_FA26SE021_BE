-- B2B BUY/SELL posts for the 20 [DEMO G2] companies (tools/development/seed_g2_demo.py) in the
-- HBBA association, replacing the uniform "100 Tấn, total price" posts that seed used to write.
--
-- Every post states price, quantity, unit and a delivery window relative to the day it runs, so
-- recommendations show each trade outcome: met, over budget, partial quantity, windows that do
-- not overlap, a ton/kg conversion and a packaged unit (1 thùng = 500 cái).
--
-- Development data only. Old [DEMO G2] and [DEMO LOCAL …] posts are deleted with their scopes,
-- recommendation sets and feedback; stored recommendations that pointed at them are dropped and
-- every set of the association is marked dirty so the worker recomputes it. Ids are
-- md5('g2-trade:<key>')::uuid: re-running inserts nothing new.
--
--   docker exec -i postgres-pgvector psql -U postgres -d b2b_networking_db -v ON_ERROR_STOP=1 < tools/development/seed_g2_trade_posts.sql
BEGIN;

CREATE TEMP TABLE old_post ON COMMIT DROP AS
  SELECT "BusinessNeedId" AS id FROM "BusinessNeed"
  WHERE "Title" LIKE '%[DEMO G2]%' OR "Title" LIKE '[DEMO LOCAL %';

-- Introductions keep their post (RESTRICT); stop instead of deleting someone's introduction.
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM "BusinessIntroduction" WHERE "BusinessNeedId" IN (SELECT id FROM old_post)) THEN
    RAISE EXCEPTION 'An introduction references an old demo post; nothing deleted.';
  END IF;
END $$;

DELETE FROM "NeedRecommendationItem" WHERE "MatchedPostId" IN (SELECT id FROM old_post);
DELETE FROM "BusinessNeedScope" WHERE "BusinessNeedId" IN (SELECT id FROM old_post);  -- cascades sets and items
DELETE FROM "BusinessNeed" WHERE "BusinessNeedId" IN (SELECT id FROM old_post);       -- cascades feedback

WITH company(no, company_id, owner_id) AS (VALUES
  (1, '39330ca6-cd3f-58ed-b883-51628721f1d6'::uuid, '8dd8304f-3a22-51bd-99f8-e34425a70e3a'::uuid),
  (2, 'e9ae22dd-faa1-5cce-84b8-7979ff13d526', '8fe582b5-6cea-587c-a51d-173b72091519'),
  (3, 'b68919cc-e872-5aa7-8617-463f2a84680d', '5f849ed0-2c11-51ad-a972-75719f12b335'),
  (4, '4317221c-86ce-5c7c-82dc-c5eb28450dd2', '86fa9c71-d3d8-59cb-bc94-8db0cad71346'),
  (5, '3e5feba5-9d52-516b-8d93-2d9e15e11137', '8b02a13b-3523-5a60-b58b-0535e977d721'),
  (6, '04eaaf2a-30ae-571e-9155-ac0d69e9b57a', 'a04dd48c-6679-54a8-b09a-0af6ccb11cce'),
  (7, 'b337f370-553b-5593-8a71-85f6cce390e2', 'f1d39e77-3ecd-5ac7-a8fa-f4c0316c412f'),
  (8, '06f5f6be-0cf3-50a3-9aef-48769b70f1b1', '0e5fe3f3-7660-58e7-87ed-5cbc43ed5d96'),
  (9, '5720767c-2ed6-596f-bc5a-cb3956b16718', '5bb0f32c-84a5-5807-af24-faa0325eb848'),
  (10, '821d8c9c-1a07-5e1c-b3e9-568b61ca238f', '982f3c49-56e6-5464-b7ec-b44590022afd'),
  (11, '07811ccf-8348-5110-84c4-943cbff60b8b', '18e948af-4077-50a6-900e-cc979fdfa20f'),
  (12, '9339de2a-25e7-5c9a-8b9c-5d0426c19d9e', '6844c028-5ff8-53ef-ba5f-0b88401e9bd0'),
  (13, '55b475aa-a5fd-5ac1-8c0c-a9104331eb0c', '73043f31-f31f-5f92-a0e3-4946239d4375'),
  (14, 'fe299bb3-117b-5a32-8b65-529a41e67564', 'a6730a34-316e-58f2-aef3-28fb6aa07db8'),
  (15, 'ca855321-17b3-5fe6-ab22-c3888bead7cb', 'a4538af0-a76b-5e97-b93d-f29c100832e0'),
  (16, 'ec005e92-ed22-5d15-8854-16ca992a8289', 'ed22925c-3c71-5127-9217-36395dd2f7de'),
  (17, '9fd04027-6268-574c-8d50-4722cf6678b9', '74b7d092-f5fa-5b71-9cef-01e7aa8b5b68'),
  (18, '97801e99-b2cf-5b8d-8f43-e68da621f029', 'f7c5e280-6b07-5a90-9bf8-db84bd484a32'),
  (19, 'b581c9fb-eef7-565c-bbeb-d36306d7a176', '16b6fcf6-a2f6-51db-842f-598a8da5711f'),
  (20, '2a622f93-d487-528f-b095-ed4a411a6c9e', '48b5a771-3eb6-5b83-9a19-7d7aa376270e')),
-- key, company, type, title, description, category, quantity, unit, price, basis, minimum order,
-- packaging (quantity, unit), specification, location, window from/until and display end (days from today).
post(key, no, need_type, title, description, category, quantity, unit, price, basis, min_order, pack_qty, pack_unit,
     spec, location, from_day, until_day, expires_day) AS (VALUES
  ('c01-carton3', 1, 'BUY', 'Cần mua thùng carton 3 lớp đóng gói thực phẩm khô',
   'Xưởng thực phẩm khô cần nhà cung cấp thùng carton 3 lớp giao định kỳ hai tuần một lần, ưu tiên đối tác trong tỉnh.',
   'PACKAGING_CARTON', 8000::numeric, 'DVT-STD-CARTON', 6500::numeric, 'PER_UNIT', NULL::numeric, NULL::numeric, NULL,
   'Carton 3 lớp sóng B, 40x30x25 cm, không in', 'KCN Bờ Trái Sông Đà, Hòa Bình', 5, 40, 45),
  ('c02-carton5', 2, 'SELL', 'Sản xuất thùng carton 5 lớp sóng BC theo kích thước',
   'Nhà máy bao bì nhận sản xuất thùng carton 5 lớp cho hàng xuất khẩu và nông sản, in flexo, giao bằng xe của nhà máy.',
   'PACKAGING_CARTON', 30000, 'DVT-STD-CARTON', 11500, 'PER_UNIT', 1000, NULL, NULL,
   'Carton 5 lớp sóng BC, in flexo 1–2 màu, cắt theo kích thước khách', 'KCN Lương Sơn, Hòa Bình', 2, 75, 60),
  ('c03-kraft-bread', 3, 'BUY', 'Cần mua túi giấy kraft đựng bánh mì',
   'Chuỗi tiệm bánh cần túi giấy kraft trắng đáy vuông, lấy hằng tháng cho 6 cửa hàng.',
   'PACKAGING_PAPER', 10000, 'DVT-STD-CAI', 1800, 'PER_UNIT', NULL, NULL, NULL,
   'Kraft trắng 70gsm, đáy vuông, 18x28 cm', 'TP. Hòa Bình', 4, 30, 40),
  ('c04-kraft-carton', 4, 'SELL', 'Xưởng túi giấy kraft quai xoắn in logo',
   'Xưởng sản xuất túi giấy kraft quai xoắn, in logo theo yêu cầu, đóng thùng 500 túi, nhận đơn từ 5 thùng.',
   'PACKAGING_PAPER', 30, 'DVT-STD-CARTON', 1150000, 'PER_UNIT', 5, 500, 'DVT-STD-CAI',
   'Kraft nâu 120gsm, quai xoắn, 25x32x12 cm, in 1–2 màu; 500 túi/thùng', 'Hà Nội', 3, 50, 50),
  ('c05-decal-sauce', 5, 'BUY', 'Cần in nhãn decal dán chai nước mắm',
   'Cơ sở sản xuất nước mắm cần in nhãn decal chống nước cho dòng chai 500 ml, giao trước đợt hàng Tết.',
   'PACKAGING_PRINTING', 20000, 'DVT-STD-CAI', 350, 'PER_UNIT', NULL, NULL, NULL,
   'Decal nhựa PVC chống nước, 6x9 cm, in 4 màu', 'TP. Hòa Bình', 5, 25, 35),
  ('c06-decal-paper', 6, 'SELL', 'In tem nhãn decal giấy cho hàng thực phẩm',
   'Xưởng in nhận in tem nhãn decal giấy cán màng cho bao bì thực phẩm, bế theo khuôn, giao trong 4 ngày.',
   'PACKAGING_PRINTING', 200000, 'DVT-STD-CAI', 280, 'PER_UNIT', 10000, NULL, NULL,
   'Decal giấy couche, cán màng bóng, bế theo khuôn', 'TP. Hòa Bình', 2, 60, 55),
  ('c07-truck-hanoi', 7, 'BUY', 'Thuê xe tải chở hàng Hòa Bình – Hà Nội hằng tuần',
   'Doanh nghiệp cần đơn vị vận tải chở hàng từ kho Hòa Bình về Hà Nội mỗi tuần một chuyến, hợp đồng 6 tháng.',
   'LOGISTICS_TRANSPORT', 24, 'DVT-STD-TRIP', 2500000, 'PER_UNIT', NULL, NULL, NULL,
   'Xe 3,5 tấn thùng kín, 1 chuyến/tuần', 'Hòa Bình – Hà Nội', 7, 180, 60),
  ('c08-truck-city', 8, 'SELL', 'Dịch vụ xe tải 1,5 tấn giao hàng nội thành',
   'Đội xe tải nhỏ nhận giao hàng nội thành theo chuyến, tài xế cố định, có báo cáo giao nhận trong ngày.',
   'LOGISTICS_TRANSPORT', 100, 'DVT-STD-TRIP', 420000, 'PER_UNIT', 10, NULL, NULL,
   'Xe tải 1,5 tấn, giao 7h–18h, tối đa 12 điểm mỗi chuyến', 'Nội thành TP. Hòa Bình', 1, 120, 60),
  ('c09-wms', 9, 'BUY', 'Cần phần mềm quản lý kho cho 2 chi nhánh',
   'Công ty phân phối cần phần mềm quản lý nhập – xuất – tồn cho 2 kho, dùng được trên điện thoại, thuê theo tháng.',
   'BUSINESS_SERVICE_SOFTWARE', 12, 'DVT-STD-MONTH', 1200000, 'PER_UNIT', NULL, NULL, NULL,
   'Quản lý nhập–xuất–tồn, mã vạch, 2 kho, 5 người dùng', 'Hà Nội', 3, 45, 45),
  ('c09-accounting', 9, 'BUY', 'Thuê kế toán thuế trọn gói 6 tháng',
   'Doanh nghiệp mới thành lập cần đơn vị làm kế toán, báo cáo thuế tháng/quý và xử lý hóa đơn điện tử trong 6 tháng đầu.',
   'BUSINESS_SERVICE_ACCOUNTING', 6, 'DVT-STD-MONTH', 3200000, 'PER_UNIT', NULL, NULL, NULL,
   'Báo cáo thuế tháng/quý, sổ sách kế toán, hóa đơn điện tử', 'Hà Nội', 2, 200, 60),
  ('c10-wms', 10, 'SELL', 'Phần mềm quản lý kho trên điện thoại, thuê theo tháng',
   'Phần mềm quản lý kho chạy trên web và điện thoại, quét mã vạch, cảnh báo tồn kho, hỗ trợ cài đặt miễn phí.',
   'BUSINESS_SERVICE_SOFTWARE', 24, 'DVT-STD-MONTH', 1500000, 'PER_UNIT', 6, NULL, NULL,
   'Không giới hạn kho, 10 người dùng, quét mã vạch bằng điện thoại', 'Trực tuyến', 1, 365, 60),
  ('c11-pp-resin', 11, 'BUY', 'Cần mua hạt nhựa PP nguyên sinh làm khay thực phẩm',
   'Xưởng ép khay cần hạt nhựa PP nguyên sinh đạt chuẩn tiếp xúc thực phẩm, giao một lần tại xưởng.',
   'CHEMICAL_PLASTIC_RESIN', 2, 'DVT-30F0D8F754A94C43B5CE40A24777C5A5', 32000000, 'PER_UNIT', NULL, NULL, NULL,
   'PP nguyên sinh, chỉ số chảy 10–12 g/10 phút, chuẩn tiếp xúc thực phẩm', 'KCN Lương Sơn, Hòa Bình', 5, 40, 45),
  ('c12-pet-tray', 12, 'SELL', 'Khay nhựa PET đựng thực phẩm nhiều kích cỡ',
   'Nhà máy sản xuất khay nhựa PET trong suốt cho siêu thị và bếp ăn, có sẵn 6 kích cỡ, nhận in logo nắp.',
   'CHEMICAL_PLASTIC_PLASTIC', 50000, 'DVT-STD-CAI', 900, 'PER_UNIT', 2000, NULL, NULL,
   'PET trong suốt, 6 kích cỡ từ 250 ml đến 1.000 ml', 'Hà Nội', 2, 90, 60),
  ('c12-pp-resin', 12, 'SELL', 'Bán hạt nhựa PP nguyên sinh dư từ sản xuất',
   'Bán lại hạt nhựa PP nguyên sinh còn dư sau đợt sản xuất, bao 25 kg nguyên đai, giao trong 30 ngày.',
   'CHEMICAL_PLASTIC_RESIN', 5000, 'DVT-STD-KG', 30000, 'PER_UNIT', 500, NULL, NULL,
   'PP nguyên sinh, chỉ số chảy 11 g/10 phút, bao 25 kg', 'Hà Nội', 1, 30, 30),
  ('c13-flyer', 13, 'BUY', 'Cần in tờ rơi khuyến mãi khổ A5 gấp trong tuần',
   'Cửa hàng cần in tờ rơi khuyến mãi khổ A5 để phát trong tuần khai trương, cần giao gấp.',
   'PACKAGING_PRINTING', 30000, 'DVT-STD-SHEET', 800, 'PER_UNIT', NULL, NULL, NULL,
   'Couche 150gsm, A5, in 2 mặt 4 màu', 'TP. Hòa Bình', 1, 6, 10),
  -- Company 14's membership was cancelled during testing; the print shop (06) carries this post.
  ('c14-catalogue', 6, 'SELL', 'In catalogue và tờ rơi offset số lượng lớn',
   'Xưởng in offset nhận in catalogue, tờ rơi số lượng lớn; lịch máy kín đến giữa tháng sau.',
   'PACKAGING_PRINTING', 100000, 'DVT-STD-SHEET', 700, 'PER_UNIT', 5000, NULL, NULL,
   'Offset 4 màu, giấy couche 120–250gsm, cán màng theo yêu cầu', 'Hà Nội', 10, 90, 60),
  ('c15-workwear', 15, 'BUY', 'Đặt may đồng phục công nhân nhà máy',
   'Nhà máy cần may đồng phục bảo hộ cho công nhân, áo và quần kaki, thêu logo, chia hai đợt giao.',
   'TEXTILE_GARMENT', 1500, 'DVT-STD-SET', 200000, 'PER_UNIT', NULL, NULL, NULL,
   'Vải kaki 65/35, áo + quần, thêu logo ngực trái', 'KCN Lương Sơn, Hòa Bình', 10, 50, 50),
  ('c16-office-wear', 16, 'SELL', 'May đồng phục văn phòng theo số đo',
   'Xưởng may nhận may đồng phục văn phòng theo số đo từng người, có mẫu vải sẵn, giao trong 15 ngày.',
   'TEXTILE_GARMENT', 3000, 'DVT-STD-SET', 250000, 'PER_UNIT', 50, NULL, NULL,
   'Sơ mi + quần/chân váy, vải kate Hàn Quốc', 'Hà Nội', 3, 120, 60),
  ('c17-shrink', 17, 'BUY', 'Cần mua máy co màng nhiệt cho dây chuyền đóng chai',
   'Xưởng nước uống cần một máy co màng nhiệt dạng đường hầm, có lắp đặt và bảo hành tại xưởng.',
   'MECHANICAL_MACHINES', 1, 'DVT-STD-SET', 90000000, 'TOTAL', NULL, NULL, NULL,
   'Máy co màng POF/PE dạng đường hầm, băng tải 2 m', 'TP. Hòa Bình', 14, 60, 45),
  ('c18-flow-wrap', 18, 'SELL', 'Máy đóng gói dạng gối tự động 60 gói/phút',
   'Cung cấp máy đóng gói dạng gối cho bánh kẹo và thực phẩm khô, lắp đặt, hướng dẫn vận hành và bảo hành 12 tháng.',
   'MECHANICAL_MACHINES', 5, 'DVT-STD-SET', 160000000, 'PER_UNIT', NULL, NULL, NULL,
   '40–60 gói/phút, màng OPP/CPP, bảo hành 12 tháng, lắp đặt tận nơi', 'Hà Nội', 7, 90, 60),
  ('c19-accounting', 19, 'BUY', 'Thuê dịch vụ kế toán thuế hằng tháng',
   'Công ty thương mại cần đơn vị kế toán dịch vụ làm báo cáo thuế, sổ sách và quyết toán cho năm tới.',
   'BUSINESS_SERVICE_ACCOUNTING', 12, 'DVT-STD-MONTH', 2500000, 'PER_UNIT', NULL, NULL, NULL,
   'Báo cáo thuế tháng/quý, quyết toán năm, dưới 100 hóa đơn/tháng', 'TP. Hòa Bình', 1, 365, 60),
  ('c20-year-end', 20, 'SELL', 'Dịch vụ quyết toán thuế và báo cáo tài chính cuối năm',
   'Nhận quyết toán thuế thu nhập doanh nghiệp và lập báo cáo tài chính năm, rà soát sổ sách trước quyết toán.',
   'BUSINESS_SERVICE_ACCOUNTING', 1, 'DVT-STD-LOT', 15000000, 'TOTAL', NULL, NULL, NULL,
   'Quyết toán TNDN, báo cáo tài chính năm, rà soát sổ sách', 'TP. Hòa Bình', 20, 120, 60)),
today AS (SELECT date_trunc('day', now()) AS d, now() AS t),
inserted AS (
  INSERT INTO "BusinessNeed" ("BusinessNeedId", "CompanyId", "CreatedByAccountId", "Title", "Description", "NeedType", "Status",
    "CreatedAt", "UpdatedAt", "PublishedAt", "Version", "Location", "PriceBasis", "Price", "Quantity", "UnitId",
    "MinOrderQuantity", "PackContentQuantity", "PackContentUnitId", "Specification", "ProductCategoryId",
    "RequiredFrom", "RequiredUntil", "ExpiresAt")
  SELECT md5('g2-trade:' || p.key)::uuid, c.company_id, c.owner_id, p.title, p.description, p.need_type, 'ACTIVE',
    today.t - make_interval(days => p.no % 5 + 1), today.t - make_interval(days => p.no % 5 + 1),
    today.t - make_interval(days => p.no % 5 + 1), 1, p.location, p.basis, p.price, p.quantity, unit."MeasurementUnitId",
    p.min_order, p.pack_qty, pack."MeasurementUnitId", p.spec, category."ProductCategoryId",
    today.d + make_interval(days => p.from_day), today.d + make_interval(days => p.until_day),
    today.d + make_interval(days => p.expires_day)
  FROM post p CROSS JOIN today
  JOIN company c ON c.no = p.no
  JOIN "MeasurementUnit" unit ON unit."Code" = p.unit
  LEFT JOIN "MeasurementUnit" pack ON pack."Code" = p.pack_unit
  JOIN "ProductCategory" category ON category."Code" = p.category
  ON CONFLICT ("BusinessNeedId") DO NOTHING
  RETURNING "BusinessNeedId", "CreatedAt")
INSERT INTO "BusinessNeedScope" ("BusinessNeedId", "TenantId", "AddedAt")
SELECT "BusinessNeedId", 'b4028978-5aa9-5815-b9ea-b247f4d583f3', "CreatedAt" FROM inserted
ON CONFLICT DO NOTHING;

-- Every list of the association is recomputed against the new posts.
UPDATE "NeedRecommendationSet" SET "DirtySince" = now(), "Attempts" = 0, "NextAttemptAt" = NULL, "LastErrorCode" = NULL
WHERE "TenantId" = 'b4028978-5aa9-5815-b9ea-b247f4d583f3';

SELECT count(*) FILTER (WHERE "BusinessNeedId" = md5('g2-trade:' || key)::uuid) AS seeded_posts
FROM "BusinessNeed", (SELECT unnest(ARRAY['c01-carton3','c02-carton5','c03-kraft-bread','c04-kraft-carton','c05-decal-sauce',
  'c06-decal-paper','c07-truck-hanoi','c08-truck-city','c09-wms','c09-accounting','c10-wms','c11-pp-resin','c12-pet-tray',
  'c12-pp-resin','c13-flyer','c14-catalogue','c15-workwear','c16-office-wear','c17-shrink','c18-flow-wrap','c19-accounting',
  'c20-year-end']) AS key) keys;

COMMIT;
