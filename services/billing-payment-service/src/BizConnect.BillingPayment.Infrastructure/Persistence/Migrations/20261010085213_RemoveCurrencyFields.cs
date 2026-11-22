using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCurrencyFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "ChargeRule", "Invoice", "PaymentIntent", "PaymentTransaction" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "ChargeRule" WHERE currency IS DISTINCT FROM 'VND')
                    OR EXISTS (SELECT 1 FROM "Invoice" WHERE currency IS DISTINCT FROM 'VND')
                    OR EXISTS (SELECT 1 FROM "PaymentIntent" WHERE currency IS DISTINCT FROM 'VND')
                    OR EXISTS (SELECT 1 FROM "PaymentTransaction" WHERE currency IS DISTINCT FROM 'VND') THEN
                        RAISE EXCEPTION 'Cannot remove financial currency while non-VND rows exist.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropColumn(
                name: "currency",
                table: "PaymentTransaction");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "PaymentIntent");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "Invoice");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "ChargeRule");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "PaymentTransaction",
                type: "character(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "VND");

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "PaymentIntent",
                type: "character(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "VND");

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "Invoice",
                type: "character(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "VND");

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "ChargeRule",
                type: "character(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "VND");
        }
    }
}
