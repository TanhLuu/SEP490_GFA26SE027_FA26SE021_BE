"""Retire package-owned models and concurrency without changing purchased business allowances."""
from alembic import op

revision = 'e8f3b6d2a710'
down_revision = 'd7e2a4c9b615'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("""
        UPDATE public.ai_entitlement_projections
        SET ai_models = NULL,
            ai_usage_limits = NULLIF(ai_usage_limits - 'max_concurrent_requests' - 'reserved_slots' - 'priority_weight', '{}'::jsonb)
    """)


def downgrade():
    # Business rights and analysis allowances remain intact. Legacy technical bindings cannot be reconstructed.
    pass
