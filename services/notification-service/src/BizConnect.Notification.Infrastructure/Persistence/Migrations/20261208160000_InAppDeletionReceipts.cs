using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations;

/// <summary>Service-wide operational receipts, not tenant content; intentionally outside the EF entity model.</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261208160000_InAppDeletionReceipts")]
public sealed class InAppDeletionReceipts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE public.in_app_event_receipt (
            scope_id uuid NOT NULL,
            producer varchar(100) NOT NULL,
            event_id uuid NOT NULL,
            notification_id uuid NOT NULL,
            PRIMARY KEY (scope_id, producer, event_id)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE public.in_app_event_receipt;");
}
