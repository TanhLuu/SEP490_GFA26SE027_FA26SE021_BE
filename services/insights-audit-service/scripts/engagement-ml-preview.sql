-- SQL đã được duyệt và đã áp dụng qua EF migration
-- 20261021121007_EngagementMlProbability vào insights_audit_db. Không chạy lại file này.
-- Bổ sung ba cột nullable; không đổi/xóa dữ liệu và không thay điểm quy tắc cũ.
BEGIN;
ALTER TABLE public."EngagementRiskProjection"
    ADD COLUMN risk_probability numeric(9,8) NULL,
    ADD COLUMN ml_model_version varchar(128) NULL,
    ADD COLUMN ml_status varchar(32) NULL;
ALTER TABLE public."EngagementRiskProjection"
    ADD CONSTRAINT ck_engagement_ml_probability CHECK (
        (risk_probability IS NULL AND ml_model_version IS NULL
            AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA')))
        OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1
            AND ml_model_version IS NOT NULL AND btrim(ml_model_version) <> ''
            AND ml_status IS NOT NULL AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))
    );
COMMIT;
