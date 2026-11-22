"""Association schema: drop execution attempt/policy counters and chunk length estimates that nothing reads.

Same change as public revision f4a8c2d6e917. Downgrade restores the columns; chunk lengths are recomputed."""
from alembic import op

revision = 'b2f4c7e1a903'
down_revision = 'a1c0de5e0001'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("ALTER TABLE ai_executions DROP COLUMN provider_attempts, DROP COLUMN policy_version")
    op.execute("ALTER TABLE ai_context_chunks DROP CONSTRAINT ck_ai_context_chunks_count, "
               "DROP CONSTRAINT ck_ai_context_chunks_length, DROP CONSTRAINT ck_ai_context_chunks_tokens")
    op.execute("ALTER TABLE ai_context_chunks DROP COLUMN character_count, DROP COLUMN token_estimate")


def downgrade():
    op.execute("ALTER TABLE ai_context_chunks ADD COLUMN character_count integer, ADD COLUMN token_estimate integer")
    op.execute("UPDATE ai_context_chunks SET character_count = char_length(content), token_estimate = (char_length(content) + 3) / 4")
    op.execute("ALTER TABLE ai_context_chunks ALTER COLUMN character_count SET NOT NULL, "
               "ADD CONSTRAINT ck_ai_context_chunks_count CHECK (character_count > 0), "
               "ADD CONSTRAINT ck_ai_context_chunks_length CHECK (character_count = char_length(content)), "
               "ADD CONSTRAINT ck_ai_context_chunks_tokens CHECK (token_estimate >= 0)")
    op.execute("ALTER TABLE ai_executions ADD COLUMN provider_attempts integer, ADD COLUMN policy_version integer")
