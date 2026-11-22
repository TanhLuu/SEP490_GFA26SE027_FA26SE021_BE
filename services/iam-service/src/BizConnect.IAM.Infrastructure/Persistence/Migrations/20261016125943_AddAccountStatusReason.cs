using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountStatusReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "status_changed_by_account_id",
                table: "account",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_reason",
                table: "account",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_account_status_changed_by_account_id",
                table: "account",
                column: "status_changed_by_account_id");

            migrationBuilder.AddForeignKey(
                name: "fk_account_status_changed_by_account_id",
                table: "account",
                column: "status_changed_by_account_id",
                principalTable: "account",
                principalColumn: "account_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_account_status_changed_by_account_id",
                table: "account");

            migrationBuilder.DropIndex(
                name: "IX_account_status_changed_by_account_id",
                table: "account");

            migrationBuilder.DropColumn(
                name: "status_changed_by_account_id",
                table: "account");

            migrationBuilder.DropColumn(
                name: "status_reason",
                table: "account");
        }
    }
}
