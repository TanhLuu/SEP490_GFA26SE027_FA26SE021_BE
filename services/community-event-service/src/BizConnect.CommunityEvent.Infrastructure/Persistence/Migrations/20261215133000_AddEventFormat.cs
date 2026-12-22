using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

public partial class AddEventFormat : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Tenant migrations run with the tenant schema on the search path.
        migrationBuilder.Sql("""
            ALTER TABLE events ADD COLUMN event_format varchar(10);
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM events WHERE nullif(trim(online_url), '') IS NOT NULL
                    AND (nullif(trim(address_text), '') IS NOT NULL
                         OR lower(trim(coalesce(venue_name, ''))) NOT IN ('', 'trực tuyến', 'online'))) THEN
                    RAISE EXCEPTION 'Review mixed event locations in schema % before migration', current_schema();
                END IF;
                IF EXISTS (SELECT 1 FROM events WHERE nullif(trim(online_url), '') IS NOT NULL
                    AND trim(online_url) !~* '^https://[^/[:space:]]+') THEN
                    RAISE EXCEPTION 'Review non-HTTPS event links in schema % before migration', current_schema();
                END IF;
            END $$;

            UPDATE events SET event_format = 'ONLINE', venue_name = NULL, address_text = NULL,
                online_url = trim(online_url) WHERE nullif(trim(online_url), '') IS NOT NULL;
            UPDATE events SET event_format = 'OFFLINE', online_url = NULL WHERE event_format IS NULL;
            -- Older releases allowed incomplete locations. Preserve every supplied value
            -- and mark only required blanks before validating the new constraint.
            UPDATE events
            SET venue_name = CASE WHEN nullif(trim(venue_name), '') IS NULL
                                  THEN 'Chưa cập nhật địa điểm' ELSE venue_name END,
                address_text = CASE WHEN nullif(trim(address_text), '') IS NULL
                                    THEN 'Chưa cập nhật địa chỉ' ELSE address_text END
            WHERE event_format = 'OFFLINE' AND status NOT IN ('DRAFT', 'CANCELLED')
              AND (nullif(trim(venue_name), '') IS NULL OR nullif(trim(address_text), '') IS NULL);
            ALTER TABLE events ALTER COLUMN event_format SET NOT NULL;
            """);
        migrationBuilder.AddCheckConstraint("ck_events_format", "events", "(event_format = 'OFFLINE' AND online_url IS NULL AND (status IN ('DRAFT','CANCELLED') OR (length(trim(coalesce(venue_name,''))) > 0 AND length(trim(coalesce(address_text,''))) > 0))) OR (event_format = 'ONLINE' AND venue_name IS NULL AND address_text IS NULL AND (online_url IS NOT NULL OR status IN ('DRAFT','CANCELLED')))");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("ck_events_format", "events");
        migrationBuilder.Sql("UPDATE events SET venue_name = 'Trực tuyến' WHERE event_format = 'ONLINE'");
        migrationBuilder.DropColumn("event_format", "events");
    }
}
