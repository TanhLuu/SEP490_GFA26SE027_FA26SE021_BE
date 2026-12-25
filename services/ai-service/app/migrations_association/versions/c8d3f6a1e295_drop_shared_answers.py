"""Answers are no longer shared between members: a wrong one was repeated to the whole association until it expired.

Only copies were stored here; the answers themselves are in the conversations. Downgrade restores the empty table."""
from alembic import op

revision = 'c8d3f6a1e295'
down_revision = 'a4e8d1c6b927'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("DROP TABLE ai_shared_answers")


def downgrade():
    op.execute("CREATE TABLE ai_shared_answers (key character varying(64) CONSTRAINT pk_ai_shared_answers PRIMARY KEY, "
               "tenant_id uuid NOT NULL, payload jsonb NOT NULL, expires_at timestamp with time zone NOT NULL)")
    op.execute("CREATE INDEX ix_ai_shared_answers_tenant_id ON ai_shared_answers (tenant_id)")
    op.execute("CREATE INDEX ix_ai_shared_answers_expires_at ON ai_shared_answers (expires_at)")
    op.execute("ALTER TABLE ai_shared_answers ENABLE ROW LEVEL SECURITY")
    op.execute("ALTER TABLE ai_shared_answers FORCE ROW LEVEL SECURITY")
    rule = ("coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' "
            "OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid")
    op.execute(f"CREATE POLICY bizconnect_tenant_isolation ON ai_shared_answers USING ({rule}) WITH CHECK ({rule})")
