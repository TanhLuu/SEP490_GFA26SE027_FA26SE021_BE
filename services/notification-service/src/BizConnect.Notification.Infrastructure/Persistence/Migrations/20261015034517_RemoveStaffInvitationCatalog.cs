using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    public partial class RemoveStaffInvitationCatalog : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- A dedicated retired topic owns these records; remove dependants before their restrictive FKs.
                DELETE FROM delivery_attempt WHERE notification_recipient_id IN (
                    SELECT r.notification_recipient_id FROM notification_recipient r JOIN notification n USING (notification_id)
                    WHERE n.template_code IN ('ASSOCIATION_STAFF_INVITATION', 'ASSOCIATION_STAFF_INVITATION_EMAIL')
                       OR n.notification_topic_id IN (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION'));
                DELETE FROM notification_recipient WHERE notification_id IN (
                    SELECT notification_id FROM notification
                    WHERE template_code IN ('ASSOCIATION_STAFF_INVITATION', 'ASSOCIATION_STAFF_INVITATION_EMAIL')
                       OR notification_topic_id IN (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION'));
                DELETE FROM notification
                    WHERE template_code IN ('ASSOCIATION_STAFF_INVITATION', 'ASSOCIATION_STAFF_INVITATION_EMAIL')
                       OR notification_topic_id IN (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION');
                DELETE FROM notification_preference WHERE notification_topic_id IN
                    (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION');
                DELETE FROM notification_schedule WHERE topic_code = 'ASSOCIATION_STAFF_INVITATION';
                -- The history guard is restored in the same migration transaction. Only this retired catalog is deleted.
                ALTER TABLE notification_template_version DISABLE TRIGGER tr_template_version_history;
                DELETE FROM notification_template_version WHERE notification_template_id IN (
                    SELECT notification_template_id FROM notification_template
                    WHERE code = 'ASSOCIATION_STAFF_INVITATION_EMAIL' OR notification_topic_id IN
                        (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION'));
                ALTER TABLE notification_template_version ENABLE TRIGGER tr_template_version_history;
                DELETE FROM notification_template WHERE code = 'ASSOCIATION_STAFF_INVITATION_EMAIL' OR notification_topic_id IN
                    (SELECT notification_topic_id FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION');
                DELETE FROM notification_topic WHERE code = 'ASSOCIATION_STAFF_INVITATION';
                -- Unrelated anonymous recipients are never assigned fabricated account ids.
                ALTER TABLE notification_recipient ALTER COLUMN account_id SET NOT NULL;
                """);
            migrationBuilder.DropIndex(name: "IX_notification_recipient_notification_id", table: "notification_recipient");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Retired staff invitation delivery data cannot be restored.");
    }
}
