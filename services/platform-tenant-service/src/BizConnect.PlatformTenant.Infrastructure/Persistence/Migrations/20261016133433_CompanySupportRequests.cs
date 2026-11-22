using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompanySupportRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "support_requests",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "requester_company_id",
                table: "support_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_support_requests_company_created_at",
                table: "support_requests",
                columns: new[] { "requester_company_id", "created_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests",
                sql: "(tenant_id IS NULL) <> (requester_company_id IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_support_requests_company_created_at",
                table: "support_requests");

            migrationBuilder.DropCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "requester_company_id",
                table: "support_requests");

            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "support_requests",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
