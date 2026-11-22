using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.AssociationMigrations
{
    /// <inheritdoc />
    public partial class ConstrainTopicCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Runs in this association's search_path; never deletes another association's rows.
            migrationBuilder.Sql("""
                DELETE FROM delivery_attempt a USING notification_recipient r, notification n
                  WHERE a.notification_recipient_id=r.notification_recipient_id AND r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
                DELETE FROM notification_recipient r USING notification n
                  WHERE r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
                DELETE FROM notification WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "length(btrim(topic_code)) > 0");
        }
    }
}
