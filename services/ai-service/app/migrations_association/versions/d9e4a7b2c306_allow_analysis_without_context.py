"""A member's support summary is written from its own figures and looks up no profile or document."""
from alembic import op

revision = 'd9e4a7b2c306'
down_revision = 'c8d3f6a1e295'
branch_labels = None
depends_on = None

NAME = 'ck_ai_engagement_analyses_chunks'


def replace(expression, suffix=''):
    op.execute(f"ALTER TABLE ai_engagement_analyses DROP CONSTRAINT IF EXISTS {NAME}")
    op.execute(f"ALTER TABLE ai_engagement_analyses ADD CONSTRAINT {NAME} CHECK ({expression}){suffix}")


def upgrade():
    replace("retrieved_chunk_count >= 0")


def downgrade():
    # Summaries saved meanwhile used no chunk; they are kept, so the former rule applies to new rows only.
    replace("retrieved_chunk_count >= 1 OR (retrieved_chunk_count = 0 AND prompt_key IN "
            "('engagement-risk-v1', 'engagement-risk-v2', 'engagement-risk-v3'))", " NOT VALID")
