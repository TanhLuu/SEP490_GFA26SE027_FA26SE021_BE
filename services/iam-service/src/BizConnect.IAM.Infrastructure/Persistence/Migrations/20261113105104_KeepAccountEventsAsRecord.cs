using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepAccountEventsAsRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_message_status_occurred_at",
                table: "outbox_message");

            migrationBuilder.DropCheckConstraint(
                name: "ck_outbox_message_status",
                table: "outbox_message");

            migrationBuilder.DropCheckConstraint(
                name: "ck_outbox_message_structure_2",
                table: "outbox_message");

            migrationBuilder.DropColumn(
                name: "last_error",
                table: "outbox_message");

            migrationBuilder.DropColumn(
                name: "published_at",
                table: "outbox_message");

            migrationBuilder.DropColumn(
                name: "retry_count",
                table: "outbox_message");

            migrationBuilder.DropColumn(
                name: "status",
                table: "outbox_message");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_message_aggregate_occurred_at",
                table: "outbox_message",
                columns: new[] { "aggregate_id", "occurred_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_message_aggregate_occurred_at",
                table: "outbox_message");

            migrationBuilder.AddColumn<string>(
                name: "last_error",
                table: "outbox_message",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "published_at",
                table: "outbox_message",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "retry_count",
                table: "outbox_message",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "outbox_message",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_message_status_occurred_at",
                table: "outbox_message",
                columns: new[] { "status", "occurred_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_outbox_message_status",
                table: "outbox_message",
                sql: "status IN ('PENDING', 'PUBLISHED', 'FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_outbox_message_structure_2",
                table: "outbox_message",
                sql: "retry_count >= 0");
        }
    }
}
