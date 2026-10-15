using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetireAssociationReviewArtifacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve the linked tenant, administrator and historical evidence. Normalize
            // only the allocation state; old review states remain readable in history strings.
            migrationBuilder.Sql("""
                UPDATE association_registrations
                SET status = CASE WHEN approved_tenant_id IS NOT NULL
                    THEN 'ESTABLISHED' ELSE 'PENDING_CREATION' END;
                """);
            migrationBuilder.DropTable(
                name: "association_registration_documents");

            migrationBuilder.DropTable(
                name: "association_registration_information_requests");

            migrationBuilder.DropIndex(
                name: "ix_association_registrations_status_submitted_at",
                table: "association_registrations");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "association_registrations");

            migrationBuilder.DropColumn(
                name: "submitted_at",
                table: "association_registrations");

            migrationBuilder.RenameColumn(
                name: "reviewed_at",
                table: "association_registrations",
                newName: "established_at");

            migrationBuilder.RenameColumn(
                name: "reviewed_by_account_id",
                table: "association_registrations",
                newName: "established_by_account_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE association_registrations
                SET status = CASE WHEN status = 'ESTABLISHED'
                    THEN 'APPROVED' ELSE 'DRAFT' END;
                """);
            migrationBuilder.RenameColumn(
                name: "established_by_account_id",
                table: "association_registrations",
                newName: "reviewed_by_account_id");

            migrationBuilder.RenameColumn(
                name: "established_at",
                table: "association_registrations",
                newName: "reviewed_at");

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "association_registrations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at",
                table: "association_registrations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "association_registration_documents",
                columns: table => new
                {
                    association_registration_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    association_registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    document_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    uploaded_by_account_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_registration_documents", x => x.association_registration_document_id);
                    table.ForeignKey(
                        name: "FK_association_registration_documents_association_registration~",
                        column: x => x.association_registration_id,
                        principalTable: "association_registrations",
                        principalColumn: "association_registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "association_registration_information_requests",
                columns: table => new
                {
                    information_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    association_registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    request_message = table.Column<string>(type: "text", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    response_message = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_registration_information_requests", x => x.information_request_id);
                    table.ForeignKey(
                        name: "FK_association_registration_information_requests_association_r~",
                        column: x => x.association_registration_id,
                        principalTable: "association_registrations",
                        principalColumn: "association_registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_association_registrations_status_submitted_at",
                table: "association_registrations",
                columns: new[] { "status", "submitted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_association_registration_documents_registration_id",
                table: "association_registration_documents",
                column: "association_registration_id");

            migrationBuilder.CreateIndex(
                name: "ix_association_registration_documents_registration_type",
                table: "association_registration_documents",
                columns: new[] { "association_registration_id", "document_type" });

            migrationBuilder.CreateIndex(
                name: "ix_association_registration_information_requests_registration_status_requested",
                table: "association_registration_information_requests",
                columns: new[] { "association_registration_id", "status", "requested_at" });

            migrationBuilder.CreateIndex(
                name: "ux_association_registration_information_requests_one_open",
                table: "association_registration_information_requests",
                column: "association_registration_id",
                unique: true,
                filter: "status = 'OPEN'");
        }
    }
}
