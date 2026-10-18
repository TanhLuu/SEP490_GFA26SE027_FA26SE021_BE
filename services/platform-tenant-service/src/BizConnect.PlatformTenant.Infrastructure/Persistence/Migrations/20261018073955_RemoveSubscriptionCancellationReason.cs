using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSubscriptionCancellationReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cancellation_reason",
                table: "tenant_subscriptions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cancellation_reason",
                table: "tenant_subscriptions",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }
    }
}
