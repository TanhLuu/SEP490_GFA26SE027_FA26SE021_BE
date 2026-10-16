using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceDiscount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "Invoice",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "discount_description",
                table: "Invoice",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "discount_source_id",
                table: "Invoice",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_discount",
                table: "Invoice",
                sql: "\"discount_amount\" >= 0 AND \"total_amount\" = \"subtotal\" - \"discount_amount\" AND ((\"discount_amount\" = 0 AND \"discount_description\" IS NULL AND \"discount_source_id\" IS NULL) OR (\"discount_amount\" > 0 AND \"discount_description\" IS NOT NULL AND \"discount_source_id\" IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_discount",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "discount_description",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "discount_source_id",
                table: "Invoice");
        }
    }
}
