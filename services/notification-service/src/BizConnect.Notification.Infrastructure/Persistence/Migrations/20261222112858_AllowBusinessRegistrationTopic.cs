using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <summary>Adds the notice topic for the review result of a business registration.</summary>
    public partial class AllowBusinessRegistrationTopic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_NOTICE','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','BUSINESS_REGISTRATION_DECIDED','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','SURVEY_UPDATED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED','VOTING_UPDATED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_NOTICE','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','BUSINESS_REGISTRATION_DECIDED','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','SURVEY_UPDATED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED','VOTING_UPDATED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_template_topiccode_text",
                schema: "public",
                table: "notification_template",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_NOTICE','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','SURVEY_UPDATED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED','VOTING_UPDATED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_topiccode_text",
                table: "notification",
                sql: "topic_code IN ('ARTICLE_PUBLISHED','ASSOCIATION_ADMIN_WELCOME','ASSOCIATION_NOTICE','ASSOCIATION_STAFF_WELCOME','B2B_CONNECTION_UPDATED','B2B_INTRODUCTION','B2B_MEETING_UPDATED','B2B_MESSAGE','COMPANY_STATUS_CHANGED','COMPANY_VERIFICATION_UPDATED','EMAIL_VERIFICATION','EVENT_PUBLISHED','EVENT_REGISTRATION_UPDATED','MEMBERSHIP_ACTIVATED','MEMBERSHIP_EXPIRED','MEMBERSHIP_INVITATION','MEMBERSHIP_JOIN_DECISION','MEMBERSHIP_RENEWAL_DUE','MEMBERSHIP_STATUS_CHANGED','MEMBER_ENGAGEMENT_HIGH_RISK','PASSWORD_RESET','PLATFORM_SUBSCRIPTION_RENEWAL_DUE','SUPPORT_UPDATED','SURVEY_OPENED','SURVEY_UPDATED','TENANT_STATUS_CHANGED','VOTING_OPENED','VOTING_RESULTS_PUBLISHED','VOTING_UPDATED')");
        }
    }
}
