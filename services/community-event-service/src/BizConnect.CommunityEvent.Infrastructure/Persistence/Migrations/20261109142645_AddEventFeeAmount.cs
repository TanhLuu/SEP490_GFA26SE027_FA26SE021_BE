using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventFeeAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Provisioning replays this migration per tenant; the public rollout also updates existing schemas.
            migrationBuilder.Sql("""
                ALTER TABLE events ADD COLUMN IF NOT EXISTS fee_amount numeric(18,2) NULL;
                DO $$
                DECLARE tenant_schema text;
                BEGIN
                    FOR tenant_schema IN
                        SELECT n.nspname FROM pg_namespace n
                        JOIN pg_class c ON c.relnamespace = n.oid
                        WHERE n.nspname ~ '^t_[0-9a-f]{32}$' AND c.relname = 'events' AND c.relkind = 'r'
                    LOOP
                        EXECUTE format('ALTER TABLE %I.events ADD COLUMN IF NOT EXISTS fee_amount numeric(18,2) NULL', tenant_schema);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE events DROP COLUMN IF EXISTS fee_amount;
                DO $$
                DECLARE tenant_schema text;
                BEGIN
                    FOR tenant_schema IN
                        SELECT n.nspname FROM pg_namespace n
                        JOIN pg_class c ON c.relnamespace = n.oid
                        WHERE n.nspname ~ '^t_[0-9a-f]{32}$' AND c.relname = 'events' AND c.relkind = 'r'
                    LOOP
                        EXECUTE format('ALTER TABLE %I.events DROP COLUMN IF EXISTS fee_amount', tenant_schema);
                    END LOOP;
                END $$;
                """);
        }
    }
}
