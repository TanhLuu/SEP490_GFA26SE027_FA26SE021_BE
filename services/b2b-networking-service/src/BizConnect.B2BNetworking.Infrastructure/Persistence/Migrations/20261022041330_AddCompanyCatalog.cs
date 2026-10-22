using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "public");

            migrationBuilder.CreateTable(
                name: "CompanyCatalogItem",
                schema: "public",
                columns: table => new
                {
                    CatalogItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyCatalogItem", x => x.CatalogItemId);
                    table.CheckConstraint("CK_CompanyCatalogItem_Kind", "\"Kind\" IN ('PRODUCT','SERVICE')");
                    table.CheckConstraint("CK_CompanyCatalogItem_Name", "length(trim(\"Name\")) > 0");
                    table.CheckConstraint("CK_CompanyCatalogItem_Price", "\"Price\" IS NULL OR \"Price\" >= 0");
                    table.CheckConstraint("CK_CompanyCatalogItem_Status", "\"Status\" IN ('ACTIVE','HIDDEN')");
                    table.CheckConstraint("CK_CompanyCatalogItem_Version", "\"Version\" > 0");
                    table.ForeignKey(
                        name: "FK_CompanyCatalogItem_MeasurementUnit_UnitId",
                        column: x => x.UnitId,
                        principalTable: "MeasurementUnit",
                        principalColumn: "MeasurementUnitId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCatalogItem_CompanyId_Status",
                schema: "public",
                table: "CompanyCatalogItem",
                columns: new[] { "CompanyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCatalogItem_UnitId",
                schema: "public",
                table: "CompanyCatalogItem",
                column: "UnitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyCatalogItem",
                schema: "public");
        }
    }
}
