"""Package-owned token limits; retain historical operational rows without using them."""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = "f30b98e176a4"
down_revision = "e91ac042f773"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_entitlement_projections", sa.Column("ai_token_policy", postgresql.JSONB(none_as_null=True), nullable=True))
    op.create_check_constraint("ck_ai_entitlement_projections_token_policy", "ai_entitlement_projections",
                               "ai_token_policy IS NULL OR jsonb_typeof(ai_token_policy) = 'object'")


def downgrade():
    op.drop_constraint("ck_ai_entitlement_projections_token_policy", "ai_entitlement_projections", type_="check")
    op.drop_column("ai_entitlement_projections", "ai_token_policy")
