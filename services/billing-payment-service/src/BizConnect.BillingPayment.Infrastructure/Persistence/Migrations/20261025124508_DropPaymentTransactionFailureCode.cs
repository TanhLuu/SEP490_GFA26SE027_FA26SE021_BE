using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropPaymentTransactionFailureCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "failure_code",
                table: "PaymentTransaction");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "failure_code",
                table: "PaymentTransaction",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }
    }
}
