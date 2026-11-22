using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InAppNotificationIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification");

            migrationBuilder.CreateIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification",
                columns: new[] { "source_service", "source_event_id" },
                unique: true,
                filter: "source_event_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification");

            migrationBuilder.CreateIndex(
                name: "IX_notification_source_service_source_event_id",
                table: "notification",
                columns: new[] { "source_service", "source_event_id" },
                filter: "source_event_id IS NOT NULL");
        }
    }
}
