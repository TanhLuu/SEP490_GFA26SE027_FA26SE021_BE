START TRANSACTION;

DROP TABLE tenant_usage_snapshots;

DELETE FROM plan_version_quotas WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code IN ('AI_TOKENS_PER_DAY','AI_TOKENS_PER_MONTH'));
DELETE FROM quota_definitions WHERE code IN ('AI_TOKENS_PER_DAY','AI_TOKENS_PER_MONTH');
INSERT INTO quota_definitions (quota_id, code, name, unit, description) VALUES (gen_random_uuid(), 'AI_QUESTIONS_PER_MEMBER_MONTH', 'Lượt hỏi AI tư vấn mỗi hội viên/tháng', 'lượt/hội viên/tháng', 'AA chia cho gói hội viên không vượt mức này. 0 = tắt chatbox.') ON CONFLICT (code) DO NOTHING;
INSERT INTO quota_definitions (quota_id, code, name, unit, description) VALUES (gen_random_uuid(), 'AI_ANALYSES_PER_MONTH', 'Lượt AI phân tích của hiệp hội/tháng', 'lượt/tháng', '0 = tắt.') ON CONFLICT (code) DO NOTHING;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261023130000_ReplaceAiTokenQuotasWithUsageAllowances', '8.0.8');

COMMIT;

