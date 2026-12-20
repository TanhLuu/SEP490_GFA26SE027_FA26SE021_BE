using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>Provisioning commands read the processed commands of one type about one company, tenant or account.</summary>
    public partial class IndexProcessedProvisioningCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_inbox_message_processed_type_aggregate",
                table: "inbox_message",
                columns: new[] { "event_type", "aggregate_id" },
                filter: "status = 'PROCESSED'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inbox_message_processed_type_aggregate",
                table: "inbox_message");
        }
    }
}
