using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssociationLegalVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "document_type_code",
                table: "tenant_change_attachments",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_type_name",
                table: "tenant_change_attachments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "association_verifications",
                columns: table => new
                {
                    verification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_document_types = table.Column<string[]>(type: "text[]", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    severity = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    suspended_by_case = table.Column<bool>(type: "boolean", nullable: false),
                    decision_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_verifications", x => x.verification_id);
                    table.CheckConstraint("ck_association_verification_kind", "kind IN ('INITIAL', 'REVERIFICATION')");
                    table.CheckConstraint("ck_association_verification_request", "(kind = 'INITIAL' AND cardinality(requested_document_types) = 0 AND due_at IS NULL AND severity IS NULL AND NOT suspended_by_case) OR (kind = 'REVERIFICATION' AND cardinality(requested_document_types) BETWEEN 1 AND 10 AND due_at IS NOT NULL AND severity IS NOT NULL)");
                    table.CheckConstraint("ck_association_verification_severity", "severity IS NULL OR severity IN ('NOTICE', 'SUSPEND')");
                    table.CheckConstraint("ck_association_verification_status", "status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_association_verifications_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "association_verification_documents",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    verification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    document_type_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    required = table.Column<bool>(type: "boolean", nullable: false),
                    file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    object_key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    checksum_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    size = table.Column<int>(type: "integer", nullable: false),
                    uploaded_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_verification_documents", x => x.document_id);
                    table.CheckConstraint("ck_association_verification_document_file", "size BETWEEN 12 AND 5242880 AND length(object_key) BETWEEN 1 AND 150 AND length(checksum_sha256) = 64 AND checksum_sha256 = lower(checksum_sha256)");
                    table.CheckConstraint("ck_association_verification_document_type", "content_type IN ('application/pdf', 'image/png', 'image/jpeg') AND length(trim(document_type_code)) > 0 AND length(trim(document_type_name)) > 0");
                    table.ForeignKey(
                        name: "FK_association_verification_documents_association_verification~",
                        column: x => x.verification_id,
                        principalTable: "association_verifications",
                        principalColumn: "verification_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "association_verification_history",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    verification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    to_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_verification_history", x => x.history_id);
                    table.CheckConstraint("ck_association_verification_history_from_status_enum", "\"from_status\" IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.CheckConstraint("ck_association_verification_history_status", "to_status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_association_verification_history_association_verifications_~",
                        column: x => x.verification_id,
                        principalTable: "association_verifications",
                        principalColumn: "verification_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_association_verification_documents_verification_id_uploaded~",
                table: "association_verification_documents",
                columns: new[] { "verification_id", "uploaded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_association_verification_history_verification_id_changed_at",
                table: "association_verification_history",
                columns: new[] { "verification_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_association_verifications_status_updated_at",
                table: "association_verifications",
                columns: new[] { "status", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "IX_association_verifications_tenant_id_status_decided_at",
                table: "association_verifications",
                columns: new[] { "tenant_id", "status", "decided_at" });

            migrationBuilder.CreateIndex(
                name: "ux_association_verifications_open",
                table: "association_verifications",
                column: "tenant_id",
                unique: true,
                filter: "status IN ('DRAFT', 'SUBMITTED', 'NEED_MORE_INFO')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "association_verification_documents");

            migrationBuilder.DropTable(
                name: "association_verification_history");

            migrationBuilder.DropTable(
                name: "association_verifications");

            migrationBuilder.DropColumn(
                name: "document_type_code",
                table: "tenant_change_attachments");

            migrationBuilder.DropColumn(
                name: "document_type_name",
                table: "tenant_change_attachments");
        }
    }
}
