"""An execution no longer names its provider and model: nothing reads them, and the references kept a model that is
no longer used from ever being deleted. Usage counts and answers do not depend on them.

Downgrade restores the columns empty, with their references and indexes."""
from alembic import op

revision = 'a4e8d1c6b927'
down_revision = 'f0c3a8e2d915'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("ALTER TABLE ai_executions DROP COLUMN provider_id, DROP COLUMN model_id")


def downgrade():
    op.execute("ALTER TABLE ai_executions ADD COLUMN provider_id uuid, ADD COLUMN model_id uuid, "
               "ADD CONSTRAINT fk_ai_executions_provider_id FOREIGN KEY (provider_id) REFERENCES public.ai_providers(id) ON DELETE RESTRICT, "
               "ADD CONSTRAINT fk_ai_executions_model_id FOREIGN KEY (model_id) REFERENCES public.ai_models(id) ON DELETE RESTRICT")
    op.execute("CREATE INDEX ix_ai_executions_provider_id ON ai_executions (provider_id)")
    op.execute("CREATE INDEX ix_ai_executions_model_id ON ai_executions (model_id)")
