using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssociationRegistrationWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "association_registrations",
                columns: table => new
                {
                    association_registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legal_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    short_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    contact_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    address_text = table.Column<string>(type: "text", nullable: true),
                    representative_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    representative_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    requested_plan_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    approved_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reviewed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rejection_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_registrations", x => x.association_registration_id);
                    table.ForeignKey(
                        name: "FK_association_registrations_plan_versions_requested_plan_vers~",
                        column: x => x.requested_plan_version_id,
                        principalTable: "plan_versions",
                        principalColumn: "plan_version_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "association_registration_documents",
                columns: table => new
                {
                    association_registration_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    association_registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    uploaded_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
                name: "association_registration_history",
                columns: table => new
                {
                    association_registration_history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    association_registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    to_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    changed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_association_registration_history", x => x.association_registration_history_id);
                    table.ForeignKey(
                        name: "FK_association_registration_history_association_registrations_~",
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
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_message = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    response_message = table.Column<string>(type: "text", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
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
                name: "ix_association_registration_documents_registration_id",
                table: "association_registration_documents",
                column: "association_registration_id");

            migrationBuilder.CreateIndex(
                name: "ix_association_registration_documents_registration_type",
                table: "association_registration_documents",
                columns: new[] { "association_registration_id", "document_type" });

            migrationBuilder.CreateIndex(
                name: "ix_association_registration_history_registration_changed_at",
                table: "association_registration_history",
                columns: new[] { "association_registration_id", "changed_at" });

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

            migrationBuilder.CreateIndex(
                name: "IX_association_registrations_requested_plan_version_id",
                table: "association_registrations",
                column: "requested_plan_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_association_registrations_status_submitted_at",
                table: "association_registrations",
                columns: new[] { "status", "submitted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_association_registrations_submitted_by_account_id",
                table: "association_registrations",
                column: "submitted_by_account_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "association_registration_documents");

            migrationBuilder.DropTable(
                name: "association_registration_history");

            migrationBuilder.DropTable(
                name: "association_registration_information_requests");

            migrationBuilder.DropTable(
                name: "association_registrations");
        }
    }
}
