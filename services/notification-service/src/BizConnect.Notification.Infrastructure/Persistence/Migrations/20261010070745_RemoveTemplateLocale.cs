using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTemplateLocale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never silently discard/renumber historical versions or choose between active translations.
            // Take a lock so the preconditions remain true until the replacement unique indexes exist.
            migrationBuilder.Sql("""
                LOCK TABLE notification_template_version IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM notification_template_version
                    GROUP BY notification_template_id, channel, version_no HAVING COUNT(*) > 1) THEN
                    RAISE EXCEPTION 'Cannot remove locale: duplicate template/channel/version numbers require explicit reconciliation';
                  END IF;
                  IF EXISTS (SELECT 1 FROM notification_template_version WHERE is_active
                    GROUP BY notification_template_id, channel HAVING COUNT(*) > 1) THEN
                    RAISE EXCEPTION 'Cannot remove locale: multiple active template/channel versions require explicit reconciliation';
                  END IF;
                END $$;
                """);
            migrationBuilder.Sql(HistoryProtection(includeLocale: false));
            migrationBuilder.DropIndex(
                name: "IX_notification_template_version_notification_template_id_vers~",
                table: "notification_template_version");

            migrationBuilder.DropIndex(
                name: "ux_template_version_active",
                table: "notification_template_version");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_version_locale",
                table: "notification_template_version");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_version_locale_text",
                table: "notification_template_version");

            migrationBuilder.DropColumn(
                name: "locale",
                table: "notification_template_version");

            migrationBuilder.CreateIndex(
                name: "IX_notification_template_version_notification_template_id_vers~",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "version_no", "channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_template_version_active",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "channel" },
                unique: true,
                filter: "is_active = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notification_template_version_notification_template_id_vers~",
                table: "notification_template_version");

            migrationBuilder.DropIndex(
                name: "ux_template_version_active",
                table: "notification_template_version");

            migrationBuilder.AddColumn<string>(
                name: "locale",
                table: "notification_template_version",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Locale values removed by Up cannot be recovered. Rollback uses a valid legacy default.
                defaultValue: "vi-VN");

            migrationBuilder.Sql("ALTER TABLE notification_template_version ALTER COLUMN locale DROP DEFAULT;");
            migrationBuilder.Sql(HistoryProtection(includeLocale: true));

            migrationBuilder.CreateIndex(
                name: "IX_notification_template_version_notification_template_id_vers~",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "version_no", "channel", "locale" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_template_version_active",
                table: "notification_template_version",
                columns: new[] { "notification_template_id", "channel", "locale" },
                unique: true,
                filter: "is_active = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_version_locale",
                table: "notification_template_version",
                sql: "locale ~ '^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_version_locale_text",
                table: "notification_template_version",
                sql: "length(btrim(locale)) > 0");
        }

        private static string HistoryProtection(bool includeLocale)
        {
            var newLocale = includeLocale ? ",NEW.locale" : "";
            var oldLocale = includeLocale ? ",OLD.locale" : "";
            return $$"""
                CREATE OR REPLACE FUNCTION protect_template_version_history() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  IF OLD.activated_at IS NOT NULL THEN
                    IF TG_OP = 'DELETE' THEN
                      RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
                    END IF;
                    IF ROW(NEW.template_version_id,NEW.notification_template_id,NEW.version_no,NEW.channel{{newLocale}},
                           NEW.subject_template,NEW.body_template,NEW.created_at,NEW.activated_at)
                       IS DISTINCT FROM
                       ROW(OLD.template_version_id,OLD.notification_template_id,OLD.version_no,OLD.channel{{oldLocale}},
                           OLD.subject_template,OLD.body_template,OLD.created_at,OLD.activated_at) THEN
                      RAISE EXCEPTION 'Activated template history is immutable' USING ERRCODE = '23514';
                    END IF;
                  END IF;
                  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                  RETURN NEW;
                END $$;
                """;
        }
    }
}
