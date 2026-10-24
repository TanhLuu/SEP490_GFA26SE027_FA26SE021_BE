namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

/// <summary>Migration SQL only; these tables are not part of the current model.</summary>
public static class RetiredEngagementPolicySchema
{
public const string Up = """
DROP TABLE public."EngagementRiskPolicyWeight";
DROP TABLE public."EngagementRiskPolicy";
DROP TABLE public."EngagementSignalDefinition";
""";
public const string Down = """
-- Recreates empty metadata tables; deleted configuration values are not reconstructed.
CREATE TABLE public."EngagementSignalDefinition" (
engagement_signal_definition_id uuid NOT NULL PRIMARY KEY,
code character varying(64) NOT NULL UNIQUE, name character varying(80) NOT NULL,
description character varying(500), source_service character varying(64) NOT NULL,
direction character varying(16) NOT NULL, status character varying(16) NOT NULL,
display_order integer NOT NULL, version bigint NOT NULL,
created_at timestamp with time zone NOT NULL, updated_at timestamp with time zone NOT NULL,
CONSTRAINT ck_signal_code CHECK (code ~ '^[A-Z][A-Z0-9_]{1,63}$'),
CONSTRAINT ck_signal_direction CHECK (direction='POSITIVE'),
CONSTRAINT ck_signal_status CHECK (status IN ('ACTIVE','INACTIVE')),
CONSTRAINT ck_signal_source CHECK (source_service IN ('community-event-service','iam-service','b2b-networking-service'))
);
ALTER TABLE public."EngagementSignalDefinition" RENAME CONSTRAINT "EngagementSignalDefinition_pkey" TO "PK_EngagementSignalDefinition";
ALTER TABLE public."EngagementSignalDefinition" RENAME CONSTRAINT "EngagementSignalDefinition_code_key" TO "AK_EngagementSignalDefinition_code";
CREATE UNIQUE INDEX "IX_EngagementSignalDefinition_code" ON public."EngagementSignalDefinition"(code);
CREATE TABLE public."EngagementRiskPolicy" (
engagement_risk_policy_id uuid NOT NULL CONSTRAINT "PK_EngagementRiskPolicy" PRIMARY KEY,
tenant_id uuid, window_days integer NOT NULL, base_score numeric(7,2) NOT NULL,
low_threshold numeric(7,2) NOT NULL, medium_threshold numeric(7,2) NOT NULL,
expiring_within_days integer NOT NULL, auto_analysis_enabled boolean NOT NULL,
analysis_interval_hours integer NOT NULL, notify_on_high_risk boolean NOT NULL,
version bigint NOT NULL, updated_by_account_id uuid, updated_at timestamp with time zone NOT NULL,
CONSTRAINT ck_policy_window CHECK (window_days=30 AND expiring_within_days BETWEEN 0 AND 366),
CONSTRAINT ck_policy_scores CHECK (base_score=0 AND low_threshold BETWEEN 0 AND 100 AND medium_threshold BETWEEN 0 AND low_threshold),
CONSTRAINT ck_policy_interval CHECK (analysis_interval_hours BETWEEN 1 AND 8760)
);
CREATE UNIQUE INDEX "IX_EngagementRiskPolicy_tenant_id" ON public."EngagementRiskPolicy" (tenant_id) NULLS NOT DISTINCT;
CREATE TABLE public."EngagementRiskPolicyWeight" (
engagement_risk_policy_id uuid NOT NULL, signal_code character varying(64) NOT NULL,
weight numeric(7,2) NOT NULL, cap numeric(12,2) NOT NULL,
CONSTRAINT "PK_EngagementRiskPolicyWeight" PRIMARY KEY (engagement_risk_policy_id,signal_code),
CONSTRAINT "FK_EngagementRiskPolicyWeight_EngagementRiskPolicy_engagement_~" FOREIGN KEY (engagement_risk_policy_id) REFERENCES public."EngagementRiskPolicy"(engagement_risk_policy_id) ON DELETE CASCADE,
CONSTRAINT "FK_EngagementRiskPolicyWeight_EngagementSignalDefinition_signa~" FOREIGN KEY (signal_code) REFERENCES public."EngagementSignalDefinition"(code) ON DELETE RESTRICT,
CONSTRAINT ck_weight_values CHECK (weight BETWEEN 0 AND 100 AND cap>=1 AND cap<=1000000 AND cap=trunc(cap))
);
CREATE INDEX "IX_EngagementRiskPolicyWeight_signal_code" ON public."EngagementRiskPolicyWeight"(signal_code);
ALTER TABLE public."EngagementRiskPolicy" ENABLE ROW LEVEL SECURITY;
ALTER TABLE public."EngagementRiskPolicy" FORCE ROW LEVEL SECURITY;
CREATE POLICY bizconnect_tenant_isolation ON public."EngagementRiskPolicy" FOR ALL USING
(coalesce(current_setting('app.tenant_scope',true),'')<>'tenant' OR tenant_id=nullif(current_setting('app.tenant_id',true),'')::uuid OR tenant_id IS NULL)
WITH CHECK (coalesce(current_setting('app.tenant_scope',true),'')<>'tenant' OR tenant_id=nullif(current_setting('app.tenant_id',true),'')::uuid OR tenant_id IS NULL);
""";
}
