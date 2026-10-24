"""Structured AI assessments in association storage, matching public e8a4c2b6d110."""
from alembic import op

revision = 'd1a5e9f3b711'
down_revision = 'c6b0d4e8f122'
branch_labels = None
depends_on = None


def upgrade():
    # The public deployment upgrades existing schemas too; a newly provisioned association reaches this
    # revision through its own chain. Both paths must produce the same shape without rewriting rows.
    op.execute('ALTER TABLE ai_engagement_analyses ADD COLUMN IF NOT EXISTS assessment_json jsonb NULL')
    op.execute("""DO $migration$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname='ck_ai_engagement_assessment'
      AND conrelid='ai_engagement_analyses'::regclass) THEN
      ALTER TABLE ai_engagement_analyses ADD CONSTRAINT ck_ai_engagement_assessment
        CHECK (assessment_json IS NULL OR (jsonb_typeof(assessment_json)='object' AND octet_length(assessment_json::text)<=16384));
    END IF; END $migration$;""")


def downgrade():
    op.execute('ALTER TABLE ai_engagement_analyses DROP CONSTRAINT ck_ai_engagement_assessment, DROP COLUMN assessment_json')
