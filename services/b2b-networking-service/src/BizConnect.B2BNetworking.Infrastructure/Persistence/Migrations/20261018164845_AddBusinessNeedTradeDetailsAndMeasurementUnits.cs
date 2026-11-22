using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessNeedTradeDetailsAndMeasurementUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "IndustryId",
                table: "BusinessNeed",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IndustryName",
                table: "BusinessNeed",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Location",
                table: "BusinessNeed",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfferingName",
                table: "BusinessNeed",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceBasis",
                table: "BusinessNeed",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "TOTAL");

            migrationBuilder.AddColumn<decimal>(
                name: "PriceFrom",
                table: "BusinessNeed",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceMode",
                table: "BusinessNeed",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "UNSPECIFIED");

            migrationBuilder.AddColumn<decimal>(
                name: "PriceTo",
                table: "BusinessNeed",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Quantity",
                table: "BusinessNeed",
                type: "numeric(15,3)",
                precision: 15,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RequiredFrom",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RequiredUntil",
                table: "BusinessNeed",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Requirements",
                table: "BusinessNeed",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitId",
                table: "BusinessNeed",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MeasurementUnit",
                columns: table => new
                {
                    MeasurementUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeasurementUnit", x => x.MeasurementUnitId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessNeed_UnitId",
                table: "BusinessNeed",
                column: "UnitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeDates",
                table: "BusinessNeed",
                sql: "\"RequiredFrom\" IS NULL OR \"RequiredUntil\" IS NULL OR \"RequiredFrom\" <= \"RequiredUntil\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed",
                sql: "(\"PriceFrom\" IS NULL OR \"PriceFrom\" > 0) AND (\"PriceTo\" IS NULL OR \"PriceTo\" > 0) AND (\"Quantity\" IS NULL OR \"Quantity\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed",
                sql: "\"PriceBasis\" IN ('TOTAL','PER_UNIT') AND ((\"PriceMode\" IN ('UNSPECIFIED','NEGOTIABLE') AND \"PriceFrom\" IS NULL AND \"PriceTo\" IS NULL) OR (\"PriceMode\" = 'FIXED' AND \"PriceFrom\" IS NOT NULL AND \"PriceTo\" IS NULL) OR (\"PriceMode\" = 'RANGE' AND \"PriceFrom\" IS NOT NULL AND \"PriceTo\" IS NOT NULL AND \"PriceFrom\" <= \"PriceTo\"))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed",
                sql: "(\"Quantity\" IS NULL AND NOT (\"PriceBasis\" = 'PER_UNIT' AND \"PriceMode\" IN ('FIXED','RANGE'))) OR \"UnitId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MeasurementUnit_Code",
                table: "MeasurementUnit",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessNeed_MeasurementUnit_UnitId",
                table: "BusinessNeed",
                column: "UnitId",
                principalTable: "MeasurementUnit",
                principalColumn: "MeasurementUnitId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessNeed_MeasurementUnit_UnitId",
                table: "BusinessNeed");

            migrationBuilder.DropTable(
                name: "MeasurementUnit");

            migrationBuilder.DropIndex(
                name: "IX_BusinessNeed_UnitId",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeDates",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeNumbers",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradePrice",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BusinessNeed_TradeUnit",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "IndustryId",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "IndustryName",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "Location",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "OfferingName",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceBasis",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceFrom",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceMode",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "PriceTo",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "RequiredFrom",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "RequiredUntil",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "Requirements",
                table: "BusinessNeed");

            migrationBuilder.DropColumn(
                name: "UnitId",
                table: "BusinessNeed");
        }
    }
}
