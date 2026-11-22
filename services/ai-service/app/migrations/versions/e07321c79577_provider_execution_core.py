"""provider_execution_core"""
from alembic import op
import sqlalchemy as sa

revision = 'e07321c79577'
down_revision = '20261004000001_initial_ai_schema'
branch_labels = None
depends_on = None

def upgrade():
    # Backfill only the protocol identity, preserving existing provider state.
    op.add_column('ai_providers', sa.Column('adapter_type', sa.String(32), nullable=False, server_default=sa.text("'OPENAI_COMPATIBLE'")))
    op.create_check_constraint('ck_ai_providers_adapter_type', 'ai_providers', "adapter_type = 'OPENAI_COMPATIBLE'")
    op.add_column('ai_executions', sa.Column('request_fingerprint', sa.String(64), nullable=True))
    # Replace the older tenant/key rule; capability is part of request scope.
    op.drop_constraint('uq_ai_executions_tenant_idempotency', 'ai_executions', type_='unique')
    op.create_index('uq_ai_executions_tenant_capability_idempotency', 'ai_executions',
                    ['tenant_id', 'capability', 'idempotency_key'], unique=True,
                    postgresql_where=sa.text('idempotency_key IS NOT NULL'))

def downgrade():
    # Restoring the old narrower uniqueness can fail if newer data reuses a key
    # across capabilities. Never delete business data to make rollback succeed.
    op.drop_index('uq_ai_executions_tenant_capability_idempotency', table_name='ai_executions')
    op.create_unique_constraint('uq_ai_executions_tenant_idempotency', 'ai_executions', ['tenant_id', 'idempotency_key'])
    op.drop_column('ai_executions', 'request_fingerprint')
    op.drop_constraint('ck_ai_providers_adapter_type', 'ai_providers', type_='check')
    op.drop_column('ai_providers', 'adapter_type')
