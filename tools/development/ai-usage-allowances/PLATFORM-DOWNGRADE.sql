START TRANSACTION;

DELETE FROM plan_version_quotas WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code IN ('AI_QUESTIONS_PER_MEMBER_MONTH','AI_ANALYSES_PER_MONTH'));
DELETE FROM quota_definitions WHERE code IN ('AI_QUESTIONS_PER_MEMBER_MONTH','AI_ANALYSES_PER_MONTH');
INSERT INTO quota_definitions (quota_id, code, name, unit) VALUES
(gen_random_uuid(), 'AI_TOKENS_PER_DAY', 'Token AI mỗi ngày', 'token/ngày'),
(gen_random_uuid(), 'AI_TOKENS_PER_MONTH', 'Token AI mỗi tháng', 'token/tháng')
ON CONFLICT (code) DO NOTHING;

CREATE TABLE tenant_usage_snapshots (
    usage_snapshot_id uuid NOT NULL,
    quota_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    captured_at timestamp with time zone NOT NULL,
    period_end timestamp with time zone NOT NULL,
    period_start timestamp with time zone NOT NULL,
    usage_value numeric(20,4) NOT NULL,
    CONSTRAINT "PK_tenant_usage_snapshots" PRIMARY KEY (usage_snapshot_id),
    CONSTRAINT "FK_tenant_usage_snapshots_quota_definitions_quota_id" FOREIGN KEY (quota_id) REFERENCES quota_definitions (quota_id) ON DELETE RESTRICT,
    CONSTRAINT "FK_tenant_usage_snapshots_tenants_tenant_id" FOREIGN KEY (tenant_id) REFERENCES tenants (tenant_id) ON DELETE RESTRICT
);

CREATE INDEX "IX_tenant_usage_snapshots_quota_id" ON tenant_usage_snapshots (quota_id);

CREATE INDEX ix_tenant_usage_snapshots_tenant_quota_period_end ON tenant_usage_snapshots (tenant_id, quota_id, period_end);

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261023130000_ReplaceAiTokenQuotasWithUsageAllowances';

COMMIT;

