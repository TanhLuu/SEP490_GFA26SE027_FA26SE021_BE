using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConstrainTopicCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Explicitly approved demo cleanup (27/10/2026), not a normalization of unknown topics.
            // Delete only dependent rows of this exact topic; all other template history stays protected.
            migrationBuilder.Sql("""
                DELETE FROM public.delivery_attempt a USING public.notification_recipient r, public.notification n
                  WHERE a.notification_recipient_id=r.notification_recipient_id AND r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
                DELETE FROM public.notification_recipient r USING public.notification n
                  WHERE r.notification_id=n.notification_id AND n.topic_code='DEMO_COMMUNITY_ACTIVITY';
                DELETE FROM public.notification WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
                DELETE FROM public.notification_preference WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
                ALTER TABLE public.notification_template_version DISABLE TRIGGER tr_template_version_history;
                DELETE FROM public.notification_template_version v USING public.notification_template t
                  WHERE v.notification_template_id=t.notification_template_id AND t.topic_code='DEMO_COMMUNITY_ACTIVITY';
                ALTER TABLE public.notification_template_version ENABLE TRIGGER tr_template_version_history;
                DELETE FROM public.notification_template WHERE topic_code='DEMO_COMMUNITY_ACTIVITY';
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_preference_topiccode_text",
                schema: "public",
                table: "notification_preference");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_preference_topiccode_text",
                schema: "public",
                table: "notification_preference",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_preference_topiccode_text",
                schema: "public",
                table: "notification_preference");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template",
                sql: "length(btrim(topic_code)) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_preference_topiccode_text",
                schema: "public",
                table: "notification_preference",
                sql: "length(btrim(topic_code)) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "length(btrim(topic_code)) > 0");
        }
    }
}
