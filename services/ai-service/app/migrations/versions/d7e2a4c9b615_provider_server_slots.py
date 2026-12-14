"""Server slots move from the usage policy to each provider; packages keep only AI_CONCURRENT_REQUESTS.

``ai_providers.max_concurrency`` starts from the policy's former ``model_max_concurrency`` (2 when none was saved),
which is then removed from the policy. Package snapshots drop ``reserved_slots`` and ``priority_weight``, so stored
limits equal what Platform Tenant now sends for the same plan version. Chat models without a context window get
the Ollama default (8192), so prompts are trimmed to it instead of being cut by the server.
"""
import sqlalchemy as sa
from alembic import op

revision = 'd7e2a4c9b615'
down_revision = 'c3e7a9d1f204'
branch_labels = None
depends_on = None


def upgrade():
    op.add_column('ai_providers', sa.Column('max_concurrency', sa.Integer(), nullable=False, server_default='2'))
    op.execute("""
        UPDATE public.ai_providers SET max_concurrency = LEAST(16, GREATEST(1, (p.configuration->>'model_max_concurrency')::int))
        FROM public.ai_usage_policy p
        WHERE p.id = 1 AND jsonb_typeof(p.configuration->'model_max_concurrency') = 'number'
    """)
    op.alter_column('ai_providers', 'max_concurrency', server_default='1')
    op.create_check_constraint('ck_ai_providers_max_concurrency', 'ai_providers', 'max_concurrency BETWEEN 1 AND 16')
    op.execute("UPDATE public.ai_usage_policy SET configuration = configuration - 'model_max_concurrency'")
    op.execute("""
        UPDATE public.ai_entitlement_projections
        SET ai_usage_limits = NULLIF(ai_usage_limits - 'reserved_slots' - 'priority_weight', '{}'::jsonb)
        WHERE ai_usage_limits ?| array['reserved_slots', 'priority_weight']
    """)
    op.execute("UPDATE public.ai_models SET context_window = 8192 WHERE context_window IS NULL AND model_kind = 'CHAT'")


def downgrade():
    op.execute("""
        UPDATE public.ai_usage_policy SET configuration = configuration ||
            jsonb_build_object('model_max_concurrency', COALESCE((SELECT max(max_concurrency) FROM public.ai_providers), 2))
    """)
    op.drop_constraint('ck_ai_providers_max_concurrency', 'ai_providers', type_='check')
    op.drop_column('ai_providers', 'max_concurrency')
