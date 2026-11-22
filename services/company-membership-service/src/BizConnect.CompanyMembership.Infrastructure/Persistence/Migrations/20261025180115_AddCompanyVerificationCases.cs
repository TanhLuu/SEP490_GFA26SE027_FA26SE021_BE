using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyVerificationCases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompanyProfileChange",
                schema: "public",
                columns: table => new
                {
                    change_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    old_value = table.Column<string>(type: "text", nullable: true),
                    new_value = table.Column<string>(type: "text", nullable: true),
                    source = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyProfileChange", x => x.change_id);
                    table.CheckConstraint("CK_CompanyProfileChange_source", "\"source\" IN ('OWNER_EDIT', 'CASE_APPROVED')");
                    table.ForeignKey(
                        name: "FK_CompanyProfileChange_Company_company_id",
                        column: x => x.company_id,
                        principalSchema: "public",
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyVerificationCase",
                schema: "public",
                columns: table => new
                {
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    severity = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    reason = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    requested_document_types = table.Column<string[]>(type: "text[]", nullable: false),
                    due_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    proposed_legal_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    proposed_tax_id = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true),
                    proposed_display_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    proposed_email = table.Column<string>(type: "varchar(1024)", maxLength: 1024, nullable: true),
                    proposed_phone = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true),
                    proposed_address = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    proposed_founded_date = table.Column<DateOnly>(type: "date", nullable: true),
                    suspended_by_case = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    opened_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    decided_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    decision_reason = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyVerificationCase", x => x.case_id);
                    table.CheckConstraint("CK_CompanyVerificationCase_kind", "\"kind\" IN ('CHANGE_REQUEST', 'REVERIFICATION')");
                    table.CheckConstraint("CK_CompanyVerificationCase_severity", "(\"kind\" = 'REVERIFICATION' AND \"severity\" IN ('NOTICE', 'SUSPEND') AND \"due_at\" IS NOT NULL) OR (\"kind\" = 'CHANGE_REQUEST' AND \"severity\" IS NULL)");
                    table.CheckConstraint("CK_CompanyVerificationCase_status", "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_CompanyVerificationCase_Company_company_id",
                        column: x => x.company_id,
                        principalSchema: "public",
                        principalTable: "Company",
                        principalColumn: "company_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyVerificationDocument",
                schema: "public",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    checksum_sha256 = table.Column<string>(type: "char(64)", maxLength: 64, nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyVerificationDocument", x => x.document_id);
                    table.ForeignKey(
                        name: "FK_CompanyVerificationDocument_CompanyVerificationCase_case_id",
                        column: x => x.case_id,
                        principalSchema: "public",
                        principalTable: "CompanyVerificationCase",
                        principalColumn: "case_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyVerificationHistory",
                schema: "public",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    to_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyVerificationHistory", x => x.history_id);
                    table.CheckConstraint("CK_CompanyVerificationHistory_from_status", "\"from_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.CheckConstraint("CK_CompanyVerificationHistory_to_status", "\"to_status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_CompanyVerificationHistory_CompanyVerificationCase_case_id",
                        column: x => x.case_id,
                        principalSchema: "public",
                        principalTable: "CompanyVerificationCase",
                        principalColumn: "case_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyProfileChange_company_id_changed_at",
                schema: "public",
                table: "CompanyProfileChange",
                columns: new[] { "company_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyVerificationCase_status_updated_at",
                schema: "public",
                table: "CompanyVerificationCase",
                columns: new[] { "status", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "UX_CompanyVerificationCase_open",
                schema: "public",
                table: "CompanyVerificationCase",
                columns: new[] { "company_id", "kind" },
                unique: true,
                filter: "\"status\" IN ('AWAITING_OWNER', 'SUBMITTED', 'UNDER_REVIEW')");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyVerificationDocument_case_id_uploaded_at",
                schema: "public",
                table: "CompanyVerificationDocument",
                columns: new[] { "case_id", "uploaded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyVerificationHistory_case_id_changed_at",
                schema: "public",
                table: "CompanyVerificationHistory",
                columns: new[] { "case_id", "changed_at" });

            // The profile history is evidence: it can be appended to, never changed or removed.
            migrationBuilder.Sql(@"CREATE FUNCTION public.company_profile_change_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'Company profile history is append-only' USING ERRCODE = '55000'; END $$;
                CREATE TRIGGER company_profile_change_no_update_delete BEFORE UPDATE OR DELETE ON public.""CompanyProfileChange""
                FOR EACH ROW EXECUTE FUNCTION public.company_profile_change_append_only();
                CREATE TRIGGER company_profile_change_no_truncate BEFORE TRUNCATE ON public.""CompanyProfileChange""
                FOR EACH STATEMENT EXECUTE FUNCTION public.company_profile_change_append_only();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP TRIGGER company_profile_change_no_update_delete ON public.""CompanyProfileChange"";
                DROP TRIGGER company_profile_change_no_truncate ON public.""CompanyProfileChange"";
                DROP FUNCTION public.company_profile_change_append_only();");

            migrationBuilder.DropTable(
                name: "CompanyProfileChange",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CompanyVerificationDocument",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CompanyVerificationHistory",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CompanyVerificationCase",
                schema: "public");
        }
    }
}
