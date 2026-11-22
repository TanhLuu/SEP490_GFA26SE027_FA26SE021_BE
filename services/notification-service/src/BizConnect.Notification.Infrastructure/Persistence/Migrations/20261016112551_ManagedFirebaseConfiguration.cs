using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManagedFirebaseConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fcm_configuration",
                columns: table => new
                {
                    fcm_configuration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    client_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    credential_ciphertext = table.Column<byte[]>(type: "bytea", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    created_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fcm_configuration", x => x.fcm_configuration_id);
                    table.CheckConstraint("ck_fcm_configuration_clientemail_text", "length(btrim(client_email)) > 0");
                    table.CheckConstraint("ck_fcm_configuration_credential", "octet_length(credential_ciphertext) >= 29");
                    table.CheckConstraint("ck_fcm_configuration_projectid_text", "length(btrim(project_id)) > 0");
                    table.CheckConstraint("ck_fcm_configuration_singleton", "fcm_configuration_id = '00000000-0000-0000-0000-000000000001'::uuid");
                    table.CheckConstraint("ck_fcm_configuration_time", "version >= 0 AND updated_at >= created_at");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fcm_configuration");
        }
    }
}
