using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations;

[DbContext(typeof(B2BNetworkingDbContext))]
[Migration("20261214173000_MeetingRequestIdentity")]
public sealed class MeetingRequestIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "ClientRequestId", table: "Meeting", type: "uuid", nullable: true);
        migrationBuilder.AddColumn<string>(name: "RequestHash", table: "Meeting", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "TenantId", table: "Meeting", type: "uuid", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_Meeting_CreatedByAccountId_ClientRequestId", table: "Meeting",
            columns: new[] { "CreatedByAccountId", "ClientRequestId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Meeting_CreatedByAccountId_ClientRequestId", table: "Meeting");
        migrationBuilder.DropColumn(name: "TenantId", table: "Meeting");
        migrationBuilder.DropColumn(name: "RequestHash", table: "Meeting");
        migrationBuilder.DropColumn(name: "ClientRequestId", table: "Meeting");
    }
}
