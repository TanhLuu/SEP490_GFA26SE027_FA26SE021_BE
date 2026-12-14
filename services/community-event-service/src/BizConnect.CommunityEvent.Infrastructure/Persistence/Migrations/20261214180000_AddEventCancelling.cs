using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

public partial class AddEventCancelling : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        ReplaceStatusConstraint(migrationBuilder, "status IN ('DRAFT','PUBLISHED','OPEN','CLOSED','CANCELLED','COMPLETED','CANCELLING')");

    // Finish pending cancellations before rolling back the status constraint.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        ReplaceStatusConstraint(migrationBuilder, "status IN ('DRAFT','PUBLISHED','OPEN','CLOSED','CANCELLED','COMPLETED')");

    private static void ReplaceStatusConstraint(MigrationBuilder migrationBuilder, string condition)
    {
        migrationBuilder.DropCheckConstraint("ck_events_status", "events");
        migrationBuilder.AddCheckConstraint("ck_events_status", "events", condition);
    }
}
