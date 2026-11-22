"""Independent chat, B2B matching and advanced-analysis feature projections."""
from alembic import op

revision = 'd7c1e5f9a233'
down_revision = 'c5a9d3e7f021'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint('ck_ai_entitlement_projections_capability', 'ai_entitlement_projections', schema='public')
    op.create_check_constraint('ck_ai_entitlement_projections_capability', 'ai_entitlement_projections',
        "capability_code IN ('AI_ACCESS', 'B2B_NETWORKING', 'ADVANCED_ANALYTICS')", schema='public')
    # Clear the old interpretation before Platform sends separately scoped, freshly evaluated leases.
    op.execute("UPDATE public.ai_entitlement_projections SET ai_usage_limits=NULL, is_entitled=false WHERE capability_code='AI_ACCESS'")


def downgrade():
    # These are disposable signed projections; conversations/results are unrelated and remain intact.
    op.execute("DELETE FROM public.ai_entitlement_projections WHERE capability_code IN ('B2B_NETWORKING','ADVANCED_ANALYTICS')")
    op.drop_constraint('ck_ai_entitlement_projections_capability', 'ai_entitlement_projections', schema='public')
    op.create_check_constraint('ck_ai_entitlement_projections_capability', 'ai_entitlement_projections',
        "capability_code = 'AI_ACCESS'", schema='public')
