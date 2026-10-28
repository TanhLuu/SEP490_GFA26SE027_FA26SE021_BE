using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.AssociationMigrations
{
    /// <summary>
    /// public.fcm_configuration is a shared table dropped by the public migration; association schemas never held it.
    /// This migration only keeps the association model snapshot in step.
    /// </summary>
    public partial class DropFcmConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
