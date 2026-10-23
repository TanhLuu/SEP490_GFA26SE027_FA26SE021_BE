"""Trim AI administration: manual cache resets, policy restore and write-only columns are gone.

Removes the cache reset audit table, the package per-request output limit from stored token policies, and columns
that nothing reads (execution attempt/policy counters, chunk length estimates, entitlement sync time, policy restore
origin). The association schemas drop the same execution and chunk columns in their own chain. Downgrade restores
the structure; removed values are recomputed where possible (chunk lengths) and otherwise left empty."""
import sqlalchemy as sa
from alembic import op

revision = 'f4a8c2d6e917'
down_revision = 'e3b6f0d8a412'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_table('ai_cache_resets')
    op.execute("UPDATE public.ai_entitlement_projections SET ai_token_policy = ai_token_policy - 'max_output_tokens' "
               "WHERE ai_token_policy ? 'max_output_tokens'")
    op.drop_column('ai_entitlement_projections', 'synced_at')
    op.drop_column('ai_usage_policy_revisions', 'restored_from')
    op.drop_column('ai_executions', 'provider_attempts')
    op.drop_column('ai_executions', 'policy_version')
    for name in ('ck_ai_context_chunks_count', 'ck_ai_context_chunks_length', 'ck_ai_context_chunks_tokens'):
        op.drop_constraint(name, 'ai_context_chunks', type_='check')
    op.drop_column('ai_context_chunks', 'character_count')
    op.drop_column('ai_context_chunks', 'token_estimate')


def downgrade():
    op.add_column('ai_context_chunks', sa.Column('token_estimate', sa.Integer(), nullable=True))
    op.add_column('ai_context_chunks', sa.Column('character_count', sa.Integer(), nullable=True))
    op.execute("UPDATE public.ai_context_chunks SET character_count = char_length(content), "
               "token_estimate = (char_length(content) + 3) / 4")
    op.alter_column('ai_context_chunks', 'character_count', nullable=False)
    op.create_check_constraint('ck_ai_context_chunks_count', 'ai_context_chunks', 'character_count > 0')
    op.create_check_constraint('ck_ai_context_chunks_length', 'ai_context_chunks', 'character_count = char_length(content)')
    op.create_check_constraint('ck_ai_context_chunks_tokens', 'ai_context_chunks', 'token_estimate >= 0')
    op.add_column('ai_executions', sa.Column('policy_version', sa.Integer(), nullable=True))
    op.add_column('ai_executions', sa.Column('provider_attempts', sa.Integer(), nullable=True))
    op.add_column('ai_usage_policy_revisions', sa.Column('restored_from', sa.Integer(), nullable=True))
    op.add_column('ai_entitlement_projections', sa.Column('synced_at', sa.DateTime(timezone=True), nullable=False,
                                                          server_default=sa.func.now()))
    op.create_table('ai_cache_resets', sa.Column('id', sa.Uuid(), nullable=False),
        sa.Column('tenant_id', sa.Uuid(), nullable=True),
        sa.Column('actor_account_id', sa.Uuid(), nullable=False),
        sa.Column('created_at', sa.DateTime(timezone=True), nullable=False),
        sa.PrimaryKeyConstraint('id', name='pk_ai_cache_resets'))
