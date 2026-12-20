using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Each account event records the association it belongs to, so Insights reads one association's evidence through an
    /// index instead of scanning every account event. Existing events are filed by the rule new ones follow
    /// (OutboxTenant): the target scope, else the owner scope, when it is TENANT (name or 1); keys match ignoring case.
    /// </summary>
    public partial class FileAccountEventsByAssociation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "outbox_message",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                WITH scoped AS (
                    SELECT o.event_id,
                        (SELECT e.value FROM jsonb_each(o.payload) e WHERE lower(e.key) = 'targetscopetype' LIMIT 1) AS target_type,
                        (SELECT e.value FROM jsonb_each(o.payload) e WHERE lower(e.key) = 'targetscopeid' LIMIT 1) AS target_id,
                        (SELECT e.value FROM jsonb_each(o.payload) e WHERE lower(e.key) = 'ownerscopetype' LIMIT 1) AS owner_type,
                        (SELECT e.value FROM jsonb_each(o.payload) e WHERE lower(e.key) = 'ownerscopeid' LIMIT 1) AS owner_id
                    FROM outbox_message o
                    WHERE jsonb_typeof(o.payload) = 'object'),
                filed AS (
                    SELECT event_id,
                        CASE WHEN target_type IN ('"TENANT"'::jsonb, '1'::jsonb) THEN target_id
                             WHEN owner_type IN ('"TENANT"'::jsonb, '1'::jsonb) THEN owner_id END AS id
                    FROM scoped)
                UPDATE outbox_message o SET tenant_id = (filed.id #>> '{}')::uuid
                FROM filed
                WHERE o.event_id = filed.event_id
                  AND jsonb_typeof(filed.id) = 'string'
                  AND (filed.id #>> '{}') ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
                  AND (filed.id #>> '{}') <> '00000000-0000-0000-0000-000000000000';
                """);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_message_tenant_occurred_at",
                table: "outbox_message",
                columns: new[] { "tenant_id", "occurred_at", "event_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_message_tenant_occurred_at",
                table: "outbox_message");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "outbox_message");
        }
    }
}
