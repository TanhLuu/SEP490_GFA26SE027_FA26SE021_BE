using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportConversationWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "auto_close_at",
                table: "support_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "closed_at",
                table: "support_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "closed_by_account_id",
                table: "support_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "closure_reason",
                table: "support_requests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reminder_sent_at",
                table: "support_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolution_text",
                table: "support_requests",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "version",
                table: "support_requests",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "support_messages",
                columns: table => new
                {
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    support_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_role = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    client_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    input_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_messages", x => x.message_id);
                    table.CheckConstraint("ck_support_message_body", "char_length(body) BETWEEN 1 AND 8000");
                    table.CheckConstraint("ck_support_message_role", "author_role IN ('AA','SA','SYSTEM')");
                    table.ForeignKey(
                        name: "FK_support_messages_support_requests_support_request_id",
                        column: x => x.support_request_id,
                        principalTable: "support_requests",
                        principalColumn: "support_request_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "support_attachments",
                columns: table => new
                {
                    attachment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    support_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    uploaded_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_attachments", x => x.attachment_id);
                    table.CheckConstraint("ck_support_attachment_size", "octet_length(content) BETWEEN 12 AND 2097152");
                    table.ForeignKey(
                        name: "FK_support_attachments_support_messages_message_id",
                        column: x => x.message_id,
                        principalTable: "support_messages",
                        principalColumn: "message_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_support_attachments_support_requests_support_request_id",
                        column: x => x.support_request_id,
                        principalTable: "support_requests",
                        principalColumn: "support_request_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_support_requests_status_auto_close_at",
                table: "support_requests",
                columns: new[] { "status", "auto_close_at" });

            migrationBuilder.CreateIndex(
                name: "IX_support_attachments_message_id",
                table: "support_attachments",
                column: "message_id");

            migrationBuilder.CreateIndex(
                name: "IX_support_attachments_support_request_id_uploaded_by_account_~",
                table: "support_attachments",
                columns: new[] { "support_request_id", "uploaded_by_account_id", "message_id" });

            migrationBuilder.CreateIndex(
                name: "IX_support_messages_support_request_id_author_account_id_clien~",
                table: "support_messages",
                columns: new[] { "support_request_id", "author_account_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_support_messages_support_request_id_created_at_message_id",
                table: "support_messages",
                columns: new[] { "support_request_id", "created_at", "message_id" });
            // Legacy resolved tickets have no recorded resolution. Do not fabricate one or auto-close them.
            migrationBuilder.Sql("""
                INSERT INTO support_messages(message_id,support_request_id,author_role,kind,body,created_at)
                SELECT gen_random_uuid(),support_request_id,'SYSTEM','MIGRATED',
                    'Yêu cầu cũ chưa có nội dung kết quả; cần quản trị nền tảng phản hồi trước khi hoàn tất.',CURRENT_TIMESTAMP
                FROM support_requests WHERE status='RESOLVED' AND resolution_text IS NULL;
                UPDATE support_requests SET status='IN_PROGRESS',resolved_at=NULL,version=version+1
                WHERE status='RESOLVED' AND resolution_text IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "support_attachments");

            migrationBuilder.DropTable(
                name: "support_messages");

            migrationBuilder.DropIndex(
                name: "IX_support_requests_status_auto_close_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "auto_close_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closed_by_account_id",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closure_reason",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "reminder_sent_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "resolution_text",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "version",
                table: "support_requests");
        }
    }
}
