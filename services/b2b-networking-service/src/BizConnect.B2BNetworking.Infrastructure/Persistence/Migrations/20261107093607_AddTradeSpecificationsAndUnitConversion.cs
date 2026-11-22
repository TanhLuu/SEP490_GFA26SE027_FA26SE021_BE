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
