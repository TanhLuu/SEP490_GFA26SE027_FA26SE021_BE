using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveNotificationPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notification_preference",
                schema: "public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notification_preference",
                schema: "public",
                columns: table => new
                {
                    notification_preference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    topic_code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_preference", x => x.notification_preference_id);
                    table.CheckConstraint("ck_notification_preference_channel", "channel IN ('IN_APP','EMAIL','PUSH')");
                    table.CheckConstraint("ck_notification_preference_topiccode_text", "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_NOTICE','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_notification_preference_account_id_topic_code_channel",
                schema: "public",
                table: "notification_preference",
                columns: new[] { "account_id", "topic_code", "channel" },
                unique: true);
        }
    }
}
