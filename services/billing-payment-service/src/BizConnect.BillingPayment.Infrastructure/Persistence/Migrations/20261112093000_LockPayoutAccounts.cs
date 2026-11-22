using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LockPayoutAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "locked_at",
                table: "PayoutAccount",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "locked_by",
                table: "PayoutAccount",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "unlocked_at",
                table: "PayoutAccount",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "unlocked_by",
                table: "PayoutAccount",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayoutAccount_locked_inactive",
                table: "PayoutAccount",
                sql: "locked_at IS NULL OR status = 'INACTIVE'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PayoutAccount_locked_inactive",
                table: "PayoutAccount");

            migrationBuilder.DropColumn(
                name: "locked_at",
                table: "PayoutAccount");

            migrationBuilder.DropColumn(
                name: "locked_by",
                table: "PayoutAccount");

            migrationBuilder.DropColumn(
                name: "unlocked_at",
                table: "PayoutAccount");

            migrationBuilder.DropColumn(
                name: "unlocked_by",
                table: "PayoutAccount");
        }
    }
}
