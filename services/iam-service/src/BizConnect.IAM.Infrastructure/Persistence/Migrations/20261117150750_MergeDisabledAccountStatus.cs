using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MergeDisabledAccountStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_account_status",
                table: "account");

            // Both old disabled states deny access. Preserve reasons/history and invalidate stale admin forms.
            migrationBuilder.Sql("UPDATE account SET status = 'SUSPENDED', version = version + 1 WHERE status = 'DEACTIVATED';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_status",
                table: "account",
                sql: "status IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old distinction cannot be inferred after merging. Converted accounts remain locked;
            // recovering their exact pre-migration state requires the deployment backup.
            migrationBuilder.DropCheckConstraint(
                name: "ck_account_status",
                table: "account");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_status",
                table: "account",
                sql: "status IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED', 'DEACTIVATED')");
        }
    }
}
