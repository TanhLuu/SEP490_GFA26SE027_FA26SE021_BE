-- Chi ap dung vao insights_audit_db sau khi nguoi dung duyet.
-- Mot snapshot ket qua; khong tao bang, khong sua/xoa du lieu nghiep vu.
BEGIN;
ALTER TABLE public."EngagementRiskProjection" ADD COLUMN context_json jsonb NULL;
ALTER TABLE public."EngagementRiskProjection" ADD CONSTRAINT ck_engagement_context
    CHECK (context_json IS NULL OR (jsonb_typeof(context_json) = 'object' AND octet_length(context_json::text) <= 16384));
INSERT INTO public."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261024130000_EngagementDashboardContext', '8.0.11');
COMMIT;
