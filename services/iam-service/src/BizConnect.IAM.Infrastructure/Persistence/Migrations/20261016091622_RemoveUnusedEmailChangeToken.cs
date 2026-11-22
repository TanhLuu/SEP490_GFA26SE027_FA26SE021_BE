using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedEmailChangeToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse to discard unexpected history on other installations.
            migrationBuilder.Sql("""
                LOCK TABLE account_action_token IN ACCESS EXCLUSIVE MODE;
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM account_action_token WHERE target_email IS NOT NULL OR purpose = 'EMAIL_CHANGE_CONFIRMATION') THEN
                        RAISE EXCEPTION 'Cleanup stopped: retired storage contains data requiring explicit review and archival';
                    END IF;
                END $cleanup$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_action_token_purpose",
                table: "account_action_token");

            migrationBuilder.DropColumn(
                name: "target_email",
                table: "account_action_token");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_action_token_purpose",
                table: "account_action_token",
                sql: "purpose IN ('EMAIL_VERIFICATION', 'PASSWORD_RESET', 'INITIAL_PASSWORD_SETUP')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_account_action_token_purpose",
                table: "account_action_token");

            migrationBuilder.AddColumn<string>(
                name: "target_email",
                table: "account_action_token",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_action_token_purpose",
                table: "account_action_token",
                sql: "purpose IN ('EMAIL_VERIFICATION', 'PASSWORD_RESET', 'INITIAL_PASSWORD_SETUP', 'EMAIL_CHANGE_CONFIRMATION')");
        }
    }
}
