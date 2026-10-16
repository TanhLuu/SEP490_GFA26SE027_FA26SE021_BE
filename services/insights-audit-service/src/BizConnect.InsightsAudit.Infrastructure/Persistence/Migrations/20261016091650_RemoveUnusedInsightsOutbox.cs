using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedInsightsOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse to discard unexpected history on other installations.
            migrationBuilder.Sql("""
                LOCK TABLE "OutboxMessage" IN ACCESS EXCLUSIVE MODE;
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "OutboxMessage") THEN
                        RAISE EXCEPTION 'Cleanup stopped: retired storage contains data requiring explicit review and archival';
                    END IF;
                END $cleanup$;
                """);

            migrationBuilder.DropTable(
                name: "OutboxMessage");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    aggregate_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    last_error = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.event_id);
                    table.CheckConstraint("ck_outbox_retry", "retry_count >= 0 AND payload_version >= 1");
                    table.CheckConstraint("ck_outbox_status", "status IN ('PENDING','PUBLISHED','FAILED')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_status_occurred_at",
                table: "OutboxMessage",
                columns: new[] { "status", "occurred_at" });
        }
    }
}
