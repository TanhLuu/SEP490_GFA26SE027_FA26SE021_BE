using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TemplateVersionActivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "activated_at",
                table: "notification_template_version",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "notification_template_version",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ux_template_version_active",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "channel", "locale" },
                unique: true,
                filter: "is_active = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_version_activation",
                table: "notification_template_version",
                sql: "(NOT is_active OR activated_at IS NOT NULL) AND (activated_at IS NULL OR activated_at >= created_at)");
            migrationBuilder.Sql("""
                CREATE FUNCTION protect_template_version_history() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  IF OLD.activated_at IS NOT NULL THEN
                    IF TG_OP = 'DELETE' THEN
                      RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
                    END IF;
                    IF ROW(NEW.template_version_id,NEW.notification_template_id,NEW.version_no,NEW.channel,NEW.locale,
                           NEW.subject_template,NEW.body_template,NEW.created_at,NEW.activated_at)
                       IS DISTINCT FROM
                       ROW(OLD.template_version_id,OLD.notification_template_id,OLD.version_no,OLD.channel,OLD.locale,
                           OLD.subject_template,OLD.body_template,OLD.created_at,OLD.activated_at) THEN
                      RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
                    END IF;
                  END IF;
                  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                  RETURN NEW;
                END $$;
                CREATE TRIGGER tr_template_version_history BEFORE UPDATE OR DELETE ON notification_template_version
                FOR EACH ROW EXECUTE FUNCTION protect_template_version_history();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER tr_template_version_history ON notification_template_version; DROP FUNCTION protect_template_version_history();");
            migrationBuilder.DropIndex(
                name: "ux_template_version_active",
                table: "notification_template_version");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_version_activation",
                table: "notification_template_version");

            migrationBuilder.DropColumn(
                name: "activated_at",
                table: "notification_template_version");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "notification_template_version");
        }
    }
}
