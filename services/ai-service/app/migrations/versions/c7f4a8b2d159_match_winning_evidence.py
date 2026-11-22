"""Retain the exact selected post fragment and its post version for a recommendation."""
from alembic import op
import sqlalchemy as sa

revision = "c7f4a8b2d159"
down_revision = "b6e3f0a1c254"
branch_labels = None
depends_on = None


def upgrade():
    op.add_column("ai_match_units", sa.Column("post_version", sa.BigInteger(), nullable=True))
    op.add_column("ai_recommendation_results", sa.Column("matched_unit_id", sa.Uuid(), nullable=True))
    op.create_foreign_key("fk_ai_recommendation_results_matched_unit", "ai_recommendation_results", "ai_match_units",
                          ["matched_unit_id"], ["id"], ondelete="SET NULL")


def downgrade():
    op.drop_constraint("fk_ai_recommendation_results_matched_unit", "ai_recommendation_results", type_="foreignkey")
    op.drop_column("ai_recommendation_results", "matched_unit_id")
    op.drop_column("ai_match_units", "post_version")
