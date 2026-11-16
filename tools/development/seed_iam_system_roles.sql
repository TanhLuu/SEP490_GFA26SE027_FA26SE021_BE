-- Names and descriptions of the three SYSTEM roles, same wording as IamAuthorizationCatalog.SystemRoleDefinitions.
-- IAM writes them itself when AuthorizationSeed is enabled; local runs disable that seed, so apply this to iam_db:
--   docker exec -i postgres-pgvector psql -U postgres -d iam_db -v ON_ERROR_STOP=1 < tools/development/seed_iam_system_roles.sql
BEGIN;
SET ROLE iam_user;
UPDATE role r SET name = v.name, description = v.description, updated_at = now(), version = r.version + 1
FROM (VALUES
  ('SUPER_ADMIN', 'Quản trị nền tảng', 'Vận hành toàn bộ nền tảng BizConnect: duyệt và quản lý hiệp hội, gói dịch vụ và tài chính, danh mục hệ thống, cấu hình AI, tài khoản quản trị và nhật ký nền tảng. Vai trò hệ thống, không chỉnh sửa được.'),
  ('ASSOCIATION_ADMIN', 'Quản trị hiệp hội', 'Quản trị một hiệp hội: hội viên và gói hội viên, tin tức, thông báo, sự kiện, biểu quyết, khảo sát, báo cáo và vai trò của nhân sự hiệp hội. Vai trò hệ thống, không chỉnh sửa được.'),
  ('BUSINESS_OWNER', 'Chủ doanh nghiệp', 'Đại diện doanh nghiệp trên ứng dụng di động: hồ sơ doanh nghiệp, gia nhập và đóng phí hiệp hội, tham gia hoạt động cộng đồng và giao thương B2B. Vai trò hệ thống, không chỉnh sửa được.')
) AS v(code, name, description)
WHERE r.code = v.code AND r.role_type = 'SYSTEM' AND (r.name IS DISTINCT FROM v.name OR r.description IS DISTINCT FROM v.description);
COMMIT;

-- BUSINESS_OWNER keeps only "iam.company_app.access" (IamAuthorizationCatalog.CompanyAppAccess): the role needs one
-- permission to be resolved in its Company; the three staff reads it carried before are removed (AuthorizationSeeder).
BEGIN;
SET ROLE iam_user;
INSERT INTO permission (permission_id, code, name, description, service_name, is_custom_assignable, status, created_at)
VALUES (gen_random_uuid(), 'iam.company_app.access', 'Truy cập ứng dụng doanh nghiệp',
        'Đăng nhập và dùng ứng dụng di động cho doanh nghiệp mình đại diện.', 'IAM', false, 'ACTIVE', now())
ON CONFLICT (code) DO NOTHING;
INSERT INTO permission_scope (permission_id, scope_type)
SELECT permission_id, 'COMPANY' FROM permission WHERE code = 'iam.company_app.access'
ON CONFLICT DO NOTHING;
DELETE FROM role_permission rp USING role r, permission p
WHERE rp.role_id = r.role_id AND rp.permission_id = p.permission_id
  AND r.code = 'BUSINESS_OWNER' AND r.role_type = 'SYSTEM' AND p.code <> 'iam.company_app.access';
INSERT INTO role_permission (role_id, permission_id, granted_at)
SELECT r.role_id, p.permission_id, now() FROM role r, permission p
WHERE r.code = 'BUSINESS_OWNER' AND r.role_type = 'SYSTEM' AND p.code = 'iam.company_app.access'
ON CONFLICT DO NOTHING;
COMMIT;
