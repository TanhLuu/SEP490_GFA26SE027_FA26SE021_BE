using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RouteBusinessSupportToAssociations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "ck_support_message_role", table: "support_messages");
            migrationBuilder.AddCheckConstraint(name: "ck_support_message_role", table: "support_messages", sql: "author_role IN ('AA','SA','BUSINESS','SYSTEM')");
            migrationBuilder.DropCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests");

            migrationBuilder.AddColumn<Guid>(
                name: "recipient_tenant_id",
                table: "support_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_support_requests_recipient_tenant_id_created_at",
                table: "support_requests",
                columns: new[] { "recipient_tenant_id", "created_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests",
                sql: "((tenant_id IS NULL) <> (requester_company_id IS NULL)) AND (recipient_tenant_id IS NULL OR requester_company_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_support_requests_tenants_recipient_tenant_id",
                table: "support_requests",
                column: "recipient_tenant_id",
                principalTable: "tenants",
                principalColumn: "tenant_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DO $guard$ BEGIN IF EXISTS (SELECT 1 FROM support_requests WHERE recipient_tenant_id IS NOT NULL) THEN RAISE EXCEPTION 'Association inbox requests prevent rollback to platform-only support'; END IF; END $guard$;");
            migrationBuilder.Sql("DO $guard$ BEGIN IF EXISTS (SELECT 1 FROM support_messages WHERE author_role = 'BUSINESS') THEN RAISE EXCEPTION 'Business support messages prevent rollback to association-only messages'; END IF; END $guard$;");
            migrationBuilder.DropCheckConstraint(name: "ck_support_message_role", table: "support_messages");
            migrationBuilder.AddCheckConstraint(name: "ck_support_message_role", table: "support_messages", sql: "author_role IN ('AA','SA','SYSTEM')");
            migrationBuilder.DropForeignKey(
                name: "FK_support_requests_tenants_recipient_tenant_id",
                table: "support_requests");

            migrationBuilder.DropIndex(
                name: "IX_support_requests_recipient_tenant_id_created_at",
                table: "support_requests");

            migrationBuilder.DropCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "recipient_tenant_id",
                table: "support_requests");

            migrationBuilder.AddCheckConstraint(
                name: "ck_support_requests_requester",
                table: "support_requests",
                sql: "(tenant_id IS NULL) <> (requester_company_id IS NULL)");
        }
    }
}
