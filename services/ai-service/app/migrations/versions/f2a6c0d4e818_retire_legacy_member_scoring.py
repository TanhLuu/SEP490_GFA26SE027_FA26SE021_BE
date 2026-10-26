"""Retire rule/ML score storage; retain structured assessments and execution history."""
from alembic import op
import sqlalchemy as sa

revision = 'f2a6c0d4e818'
down_revision = 'e8a4c2b6d110'
branch_labels = None
depends_on = None

def upgrade():
    op.execute("""DO $migration$ DECLARE target record; BEGIN
    FOR target IN SELECT table_schema FROM information_schema.tables WHERE table_name='ai_engagement_analyses'
      AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') LOOP
      EXECUTE format('ALTER TABLE %I.ai_engagement_analyses DROP CONSTRAINT IF EXISTS ck_ai_engagement_analyses_risk, DROP CONSTRAINT IF EXISTS ck_ai_engagement_analyses_ml,
        DROP COLUMN IF EXISTS membership_id, DROP COLUMN IF EXISTS numeric_score, DROP COLUMN IF EXISTS risk_level,
        DROP COLUMN IF EXISTS available_points, DROP COLUMN IF EXISTS risk_probability,
        DROP COLUMN IF EXISTS ml_model_version, DROP COLUMN IF EXISTS ml_status', target.table_schema);
    END LOOP; END $migration$;""")


def downgrade():
    # Restores shape only. Removed historical scores require the pre-upgrade database backup.
    op.execute("""DO $migration$ DECLARE target record; BEGIN
    FOR target IN SELECT table_schema FROM information_schema.tables WHERE table_name='ai_engagement_analyses'
      AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') LOOP
      EXECUTE format('ALTER TABLE %I.ai_engagement_analyses ADD COLUMN IF NOT EXISTS membership_id uuid NULL,
        ADD COLUMN IF NOT EXISTS numeric_score numeric(10,4) NULL, ADD COLUMN IF NOT EXISTS risk_level varchar(16) NULL,
        ADD COLUMN IF NOT EXISTS available_points numeric(12,2) NULL, ADD COLUMN IF NOT EXISTS risk_probability numeric(9,8) NULL,
        ADD COLUMN IF NOT EXISTS ml_model_version varchar(128) NULL, ADD COLUMN IF NOT EXISTS ml_status varchar(32) NULL', target.table_schema);
    END LOOP; END $migration$;""")

    # Recreate prior constraint names for a complete downgrade chain. Historical values
    # are not fabricated; a backup is required to restore scores removed during upgrade.
    schemas = op.get_bind().execute(sa.text("SELECT table_schema FROM information_schema.tables WHERE table_name='ai_engagement_analyses' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$')")).scalars().all()
    checks = {'ck_ai_engagement_analyses_risk': "(prompt_key NOT IN ('engagement-risk-v1', 'engagement-risk-v2', 'engagement-risk-v3') AND numeric_score IS NULL AND risk_level IS NULL AND membership_id IS NULL) OR (prompt_key = 'engagement-risk-v1' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND ((numeric_score >= 70 AND risk_level = 'LOW') OR (numeric_score >= 40 AND numeric_score < 70 AND risk_level = 'MEDIUM') OR (numeric_score < 40 AND risk_level = 'HIGH'))) OR (prompt_key = 'engagement-risk-v2' AND numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND membership_id IS NOT NULL AND risk_level IS NOT NULL AND risk_level IN ('LOW', 'MEDIUM', 'HIGH')) OR (prompt_key = 'engagement-risk-v3' AND risk_level IS NOT NULL AND membership_id IS NOT NULL AND available_points IS NOT NULL AND available_points >= 0 AND ((numeric_score IS NULL AND risk_level = 'UNKNOWN') OR (numeric_score IS NOT NULL AND numeric_score BETWEEN 0 AND 100 AND risk_level IN ('LOW', 'MEDIUM', 'HIGH'))))", 'ck_ai_engagement_analyses_ml': "(risk_probability IS NULL AND ml_model_version IS NULL AND (ml_status IS NULL OR ml_status IN ('RULES_ONLY','MODEL_UNAVAILABLE','INSUFFICIENT_DATA'))) OR (risk_probability IS NOT NULL AND risk_probability BETWEEN 0 AND 1 AND ml_model_version IS NOT NULL AND btrim(ml_model_version) <> '' AND ml_status IN ('PREDICTED','DEMO_PREDICTED'))"}
    for schema in schemas:
        for name, expression in checks.items():
            exists = op.get_bind().execute(sa.text("SELECT 1 FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname=:schema AND c.conname=:name"), {"schema": schema, "name": name}).scalar()
            if not exists:
                op.execute(sa.text(f'ALTER TABLE "{schema}".ai_engagement_analyses ADD CONSTRAINT {name} CHECK ({expression}) NOT VALID'))
