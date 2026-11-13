using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseVerificationCodeEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Email verification now sends a 6-digit code (IAM no longer builds a link). Same id/content as
            // SeedData/reference-catalog.json version 2; it becomes the active version of EMAIL_VERIFICATION_EMAIL.
            migrationBuilder.Sql(@"
INSERT INTO notification_template_version (template_version_id, notification_template_id, version_no, channel, subject_template,
    body_template, created_at, activated_at, is_active)
SELECT '64000000-0000-4000-8000-000000000101', t.notification_template_id,
    COALESCE((SELECT max(v.version_no) FROM notification_template_version v WHERE v.notification_template_id = t.notification_template_id), 0) + 1,
    'EMAIL', 'Mã xác minh BizConnect: {{code}}',
    '<p>Xin chào {{displayName}},</p><p>Mã xác minh email BizConnect của bạn là:</p><p style=""font-size:28px;font-weight:700;letter-spacing:6px;margin:16px 0"">{{code}}</p><p>Nhập mã này trong ứng dụng hoặc trên trang web BizConnect để kích hoạt tài khoản. Mã chỉ dùng một lần, hết hạn lúc {{expiresAt}} và ngừng hiệu lực sau 5 lần nhập sai.</p><p>Nếu bạn không đăng ký BizConnect, hãy bỏ qua email này.</p>',
    now(), NULL, FALSE
FROM notification_template t WHERE t.code = 'EMAIL_VERIFICATION_EMAIL'
ON CONFLICT DO NOTHING;
UPDATE notification_template_version v SET is_active = FALSE
FROM notification_template t
WHERE v.notification_template_id = t.notification_template_id AND t.code = 'EMAIL_VERIFICATION_EMAIL'
    AND v.template_version_id <> '64000000-0000-4000-8000-000000000101' AND v.is_active;
UPDATE notification_template_version SET is_active = TRUE, activated_at = now()
WHERE template_version_id = '64000000-0000-4000-8000-000000000101';
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE notification_template_version SET is_active = FALSE WHERE template_version_id = '64000000-0000-4000-8000-000000000101';
UPDATE notification_template_version SET is_active = TRUE, activated_at = now()
WHERE template_version_id = '64000000-0000-4000-8000-000000000001';
");
        }
    }
}
