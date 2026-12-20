using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>The Super Admin's audit search across every association reads newest first through this index.</summary>
    public partial class IndexAuditEventsByTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_occurred_at_audit_event_id",
                table: "AuditEvent",
                columns: new[] { "occurred_at", "audit_event_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditEvent_occurred_at_audit_event_id",
                table: "AuditEvent");
        }
    }
}
