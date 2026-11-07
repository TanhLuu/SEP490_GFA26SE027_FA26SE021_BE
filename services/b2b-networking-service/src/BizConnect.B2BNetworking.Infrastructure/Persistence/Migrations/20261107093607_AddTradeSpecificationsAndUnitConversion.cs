using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeSpecificationsAndUnitConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BaseUnitId",
                table: "MeasurementUnit",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FactorToBase",
                table: "MeasurementUnit",
                type: "numeric(24,10)",
                precision: 24,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinOrderQuantity",
                table: "BusinessNeed",
                type: "numeric(15,3)",
                precision: 15,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackContentQuantity",
                table: "BusinessNeed",
                type: "numeric(15,3)",
                precision: 15,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PackContentUnitId",
                table: "BusinessNeed",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Specification",
                table: "BusinessNeed",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MeasurementUnit_BaseUnitId",
                table: "MeasurementUnit",
                column: "BaseUnitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MeasurementUnit_Conversion",
                table: "MeasurementUnit",
                sql: "(\"BaseUnitId\" IS NULL AND \"FactorToBase\" IS NULL) OR (\"BaseUnitId\" IS NOT NULL AND \"FactorToBase\" IS NOT NULL AND \"FactorToBase\" > 0 AND \"BaseUnitId\" <> \"MeasurementUnitId\")");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessNeed_PackContentUnitId",
                table: "BusinessNeed",
                column: "PackContentUnitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_MinOrder",
                table: "BusinessNeed",
                sql: "\"MinOrderQuantity\" IS NULL OR (\"Quantity\" IS NOT NULL AND \"MinOrderQuantity\" > 0 AND \"MinOrderQuantity\" <= \"Quantity\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_Pack",
                table: "BusinessNeed",
                sql: "(\"PackContentQuantity\" IS NULL AND \"PackContentUnitId\" IS NULL) OR (\"PackContentQuantity\" IS NOT NULL AND \"PackContentQuantity\" > 0 AND \"PackContentUnitId\" IS NOT NULL AND \"UnitId\" IS NOT NULL AND \"PackContentUnitId\" <> \"UnitId\")");

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessNeed_MeasurementUnit_PackContentUnitId",
                table: "BusinessNeed",
                column: "PackContentUnitId",
                principalTable: "MeasurementUnit",
                principalColumn: "MeasurementUnitId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MeasurementUnit_MeasurementUnit_BaseUnitId",
                table: "MeasurementUnit",
                column: "BaseUnitId",
                principalTable: "MeasurementUnit",
                principalColumn: "MeasurementUnitId",
                onDelete: ReferentialAction.Restrict);

            // Standard unit catalog. A unit already present (same code, name or alias) is reused, never duplicated;
            // a conversion is only set where none exists, so values the Super Admin chose are kept. Safe to re-run.
            // Deliberately absent: chục, sào, mẫu, công, lạng, cân ta, giạ, thúng ("ton"), mass↔volume, time units.
            migrationBuilder.Sql("""
CREATE TEMP TABLE bc_unit_seed (ord int, code text, name text, aliases text[], base_code text, factor numeric(24,10), unit_id uuid);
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
      found := gen_random_uuid();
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
 WHERE u."MeasurementUnitId" = s.unit_id
   AND u."BaseUnitId" IS NULL AND u."FactorToBase" IS NULL
   AND NOT EXISTS (SELECT 1 FROM "MeasurementUnit" d WHERE d."BaseUnitId" = u."MeasurementUnitId")
   AND NOT EXISTS (SELECT 1 FROM "MeasurementUnit" bb WHERE bb."MeasurementUnitId" = b.unit_id AND bb."BaseUnitId" IS NOT NULL);

DROP TABLE bc_unit_seed;
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessNeed_MeasurementUnit_PackContentUnitId",
                table: "BusinessNeed");

            migrationBuilder.DropForeignKey(
                name: "FK_MeasurementUnit_MeasurementUnit_BaseUnitId",
                table: "MeasurementUnit");

            migrationBuilder.DropIndex(
                name: "IX_MeasurementUnit_BaseUnitId",
                table: "MeasurementUnit");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MeasurementUnit_Conversion",
                table: "MeasurementUnit");

            migrationBuilder.DropIndex(
                name: "IX_BusinessNeed_PackContentUnitId",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_MinOrder",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_Pack",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "BaseUnitId",
                table: "MeasurementUnit");

            migrationBuilder.DropColumn(
                name: "FactorToBase",
                table: "MeasurementUnit");

            migrationBuilder.DropColumn(
                name: "MinOrderQuantity",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PackContentQuantity",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PackContentUnitId",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "Specification",
                table: "BusinessNeed");
        }
    }
}
