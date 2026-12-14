"""Preserve the selected model pair, retire administrator usage policies."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'f9a2c7d4b810'
down_revision = 'e8f3b6d2a710'
branch_labels = None
depends_on = None


def upgrade():
    op.create_table('ai_runtime_models',
        sa.Column('id', sa.Integer(), primary_key=True, autoincrement=False),
        sa.Column('chat_model_id', sa.Uuid(), sa.ForeignKey('ai_models.id', ondelete='RESTRICT'), nullable=False),
        sa.Column('embedding_model_id', sa.Uuid(), sa.ForeignKey('ai_models.id', ondelete='RESTRICT'), nullable=False),
        sa.CheckConstraint('id = 1', name='ck_ai_runtime_models_singleton'))
    # Abort rather than silently dropping an existing but unresolved administrator selection.
    op.execute("""
        INSERT INTO public.ai_runtime_models(id, chat_model_id, embedding_model_id)
        SELECT 1, chat.id, embedding.id
        FROM public.ai_usage_policy policy
        JOIN public.ai_providers cp ON cp.code = policy.configuration #>> '{runtime_models,chat,provider_code}'
        JOIN public.ai_models chat ON chat.provider_id = cp.id
            AND chat.code = policy.configuration #>> '{runtime_models,chat,model_code}' AND chat.model_kind = 'CHAT'
        JOIN public.ai_providers ep ON ep.code = policy.configuration #>> '{runtime_models,embedding,provider_code}'
        JOIN public.ai_models embedding ON embedding.provider_id = ep.id
            AND embedding.code = policy.configuration #>> '{runtime_models,embedding,model_code}'
            AND embedding.model_kind = 'EMBEDDING'
        WHERE policy.id = 1
    """)
    op.execute("""
        DO $$ BEGIN
            IF EXISTS (SELECT 1 FROM public.ai_usage_policy
                WHERE configuration ? 'runtime_models' AND configuration->'runtime_models' <> 'null'::jsonb)
                AND NOT EXISTS (SELECT 1 FROM public.ai_runtime_models)
            THEN RAISE EXCEPTION 'Cannot migrate the current model selection; fix its references before upgrading';
            END IF;
        END $$;
    """)
    op.drop_table('ai_usage_policy')


def downgrade():
    # The model pair is reversible. Removed advanced policy values require the pre-upgrade backup.
    op.create_table('ai_usage_policy', sa.Column('id', sa.Integer(), primary_key=True, autoincrement=False),
        sa.Column('configuration', postgresql.JSONB(), nullable=False),
        sa.CheckConstraint('id = 1', name='ck_ai_usage_policy_singleton'))
    op.execute("""
        INSERT INTO public.ai_usage_policy(id, configuration)
        SELECT 1, jsonb_build_object('runtime_models', jsonb_build_object(
            'chat', jsonb_build_object('provider_code', cp.code, 'model_code', chat.code),
            'embedding', jsonb_build_object('provider_code', ep.code, 'model_code', embedding.code)))
        FROM public.ai_runtime_models runtime
        JOIN public.ai_models chat ON chat.id = runtime.chat_model_id
        JOIN public.ai_providers cp ON cp.id = chat.provider_id
        JOIN public.ai_models embedding ON embedding.id = runtime.embedding_model_id
        JOIN public.ai_providers ep ON ep.id = embedding.provider_id;
    """)
    op.drop_table('ai_runtime_models')
