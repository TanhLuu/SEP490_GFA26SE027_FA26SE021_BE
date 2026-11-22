"""Structured model assessments; preserve historical rule/ML results."""
from alembic import op

revision = 'e8a4c2b6d110'
down_revision = 'd7c1e5f9a233'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("""DO $migration$ DECLARE target record; BEGIN
    FOR target IN SELECT table_schema FROM information_schema.tables WHERE table_name='ai_engagement_analyses'
      AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') LOOP
      EXECUTE format('ALTER TABLE %I.ai_engagement_analyses ADD COLUMN assessment_json jsonb NULL', target.table_schema);
      EXECUTE format('ALTER TABLE %I.ai_engagement_analyses ADD CONSTRAINT ck_ai_engagement_assessment CHECK (assessment_json IS NULL OR (jsonb_typeof(assessment_json) = ''object'' AND octet_length(assessment_json::text) <= 16384))', target.table_schema);
    END LOOP; END $migration$;""")


def downgrade():
    op.execute("""DO $migration$ DECLARE target record; BEGIN
    FOR target IN SELECT table_schema FROM information_schema.columns WHERE table_name='ai_engagement_analyses'
      AND column_name='assessment_json' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$') LOOP
      EXECUTE format('ALTER TABLE %I.ai_engagement_analyses DROP CONSTRAINT ck_ai_engagement_assessment, DROP COLUMN assessment_json', target.table_schema);
    END LOOP; END $migration$;""")
