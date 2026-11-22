using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnumCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_outboxmessage_status_enum",
                table: "OutboxMessage",
                sql: "\"Status\" IN ('PENDING', 'PROCESSING', 'PUBLISHED', 'FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_messagetype_enum",
                table: "Message",
                sql: "\"MessageType\" IN ('TEXT', 'SYSTEM', 'FILE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meetingparticipant_responsestatus_enum",
                table: "MeetingParticipant",
                sql: "\"ResponseStatus\" IN ('PENDING', 'ACCEPTED', 'DECLINED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meeting_meetingtype_enum",
                table: "Meeting",
                sql: "\"MeetingType\" IN ('ONLINE', 'OFFLINE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meeting_status_enum",
                table: "Meeting",
                sql: "\"Status\" IN ('PROPOSED', 'CONFIRMED', 'COMPLETED', 'CANCELLED', 'NO_SHOW')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inboxmessage_status_enum",
                table: "InboxMessage",
                sql: "\"Status\" IN ('PENDING', 'PROCESSED', 'FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_conversation_status_enum",
                table: "Conversation",
                sql: "\"Status\" IN ('ACTIVE', 'ARCHIVED', 'CLOSED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_connectionhistory_fromstatus_enum",
                table: "ConnectionHistory",
                sql: "\"FromStatus\" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_connectionhistory_tostatus_enum",
                table: "ConnectionHistory",
                sql: "\"ToStatus\" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_connectioncontext_sourcetype_enum",
                table: "ConnectionContext",
                sql: "\"SourceType\" IN ('BUSINESS_NEED', 'INTRODUCTION', 'EVENT', 'DIRECT')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_connection_status_enum",
                table: "Connection",
                sql: "\"Status\" IN ('PENDING', 'CONNECTED', 'DECLINED', 'BLOCKED', 'CLOSED', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_businessneed_needtype_enum",
                table: "BusinessNeed",
                sql: "\"NeedType\" IN ('BUY', 'SELL')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_businessintroduction_introducertype_enum",
                table: "BusinessIntroduction",
                sql: "\"IntroducerType\" IN ('BUSINESS')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_businessintroduction_status_enum",
                table: "BusinessIntroduction",
                sql: "\"Status\" IN ('PROPOSED', 'SENT', 'ACCEPTED', 'DECLINED', 'EXPIRED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_outboxmessage_status_enum",
                table: "OutboxMessage");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_messagetype_enum",
                table: "Message");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meetingparticipant_responsestatus_enum",
                table: "MeetingParticipant");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meeting_meetingtype_enum",
                table: "Meeting");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meeting_status_enum",
                table: "Meeting");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inboxmessage_status_enum",
                table: "InboxMessage");

            migrationBuilder.DropCheckConstraint(
                name: "ck_conversation_status_enum",
                table: "Conversation");

            migrationBuilder.DropCheckConstraint(
                name: "ck_connectionhistory_fromstatus_enum",
                table: "ConnectionHistory");

            migrationBuilder.DropCheckConstraint(
                name: "ck_connectionhistory_tostatus_enum",
                table: "ConnectionHistory");

            migrationBuilder.DropCheckConstraint(
                name: "ck_connectioncontext_sourcetype_enum",
                table: "ConnectionContext");

            migrationBuilder.DropCheckConstraint(
                name: "ck_connection_status_enum",
                table: "Connection");

            migrationBuilder.DropCheckConstraint(
                name: "ck_businessneed_needtype_enum",
                table: "BusinessNeed");

            migrationBuilder.DropCheckConstraint(
                name: "ck_businessintroduction_introducertype_enum",
                table: "BusinessIntroduction");

            migrationBuilder.DropCheckConstraint(
                name: "ck_businessintroduction_status_enum",
                table: "BusinessIntroduction");
        }
    }
}
