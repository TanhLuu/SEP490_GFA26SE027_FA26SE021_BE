using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffWelcomeTemplate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Same content and ids as SeedData/reference-catalog.json; the reference seed only creates missing
            // versions as inactive, so this activates the first version for databases that already exist.
            migrationBuilder.Sql(@"
INSERT INTO notification_topic (notification_topic_id, code, name, is_mandatory, status)
VALUES ('62000000-0000-4000-8000-000000000011', 'ASSOCIATION_STAFF_WELCOME', 'Association Staff account', TRUE, 'ACTIVE')
ON CONFLICT DO NOTHING;
INSERT INTO notification_template (notification_template_id, notification_topic_id, code, name, status)
SELECT '63000000-0000-4000-8000-000000000011', t.notification_topic_id, 'ASSOCIATION_STAFF_WELCOME_EMAIL', 'Association Staff welcome', 'ACTIVE'
FROM notification_topic t WHERE t.code = 'ASSOCIATION_STAFF_WELCOME'
ON CONFLICT DO NOTHING;
INSERT INTO notification_template_version (template_version_id, notification_template_id, version_no, channel, subject_template,
    body_template, created_at, activated_at, is_active)
SELECT '64000000-0000-4000-8000-000000000011', t.notification_template_id, 1, 'EMAIL', 'Tài khoản nhân sự hiệp hội BizConnect',
    '<p>Xin chào {{displayName}}.</p><p>{{inviterDisplayName}} đã tạo tài khoản nhân sự hiệp hội cho bạn với vai trò <strong>{{roleName}}</strong>.</p><p>Mật khẩu tạm: <strong>{{temporaryPassword}}</strong></p><p><a href=""{{actionUrl}}"">Đăng nhập BizConnect</a> bằng email này và mật khẩu tạm. Bạn sẽ được yêu cầu đặt mật khẩu mới ngay ở lần đăng nhập đầu tiên.</p><p>Nếu bạn không biết về yêu cầu này, hãy bỏ qua email.</p>', now(), now(), NOT EXISTS (SELECT 1 FROM notification_template_version a
        WHERE a.notification_template_id = t.notification_template_id AND a.is_active)
FROM notification_template t WHERE t.code = 'ASSOCIATION_STAFF_WELCOME_EMAIL'
ON CONFLICT DO NOTHING;
UPDATE notification_template_version v SET is_active = TRUE, activated_at = now()
FROM notification_template t
WHERE v.notification_template_id = t.notification_template_id AND t.code = 'ASSOCIATION_STAFF_WELCOME_EMAIL' AND v.version_no = 1
    AND NOT EXISTS (SELECT 1 FROM notification_template_version a WHERE a.notification_template_id = t.notification_template_id AND a.is_active);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
