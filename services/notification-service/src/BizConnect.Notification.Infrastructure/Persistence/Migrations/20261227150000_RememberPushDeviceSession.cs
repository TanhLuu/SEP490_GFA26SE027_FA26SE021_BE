using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations;

/// <summary>The IAM session a phone registered from. Signing that session out elsewhere stops the pushes to that phone.
/// Phones registered before this column fill it in the next time the app is opened.</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261227150000_RememberPushDeviceSession")]
public sealed class RememberPushDeviceSession : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<Guid>(name: "session_id", schema: "public", table: "device_token", type: "uuid", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "session_id", schema: "public", table: "device_token");
}
