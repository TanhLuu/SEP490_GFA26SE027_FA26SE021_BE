"""Embedding requests reserve input only, without an imaginary generation allowance."""
from alembic import op
import sqlalchemy as sa

revision = 'f0b2c154e983'
down_revision = 'e91f6402a8bc'
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint('ck_ai_token_budget_reservations_amounts','ai_token_budget_reservations',type_='check')
    op.create_check_constraint('ck_ai_token_budget_reservations_amounts','ai_token_budget_reservations',
        'estimated_input_tokens >= 0 AND reserved_output_tokens >= 0 AND reserved_total_tokens = estimated_input_tokens + reserved_output_tokens')


def downgrade():
    if op.get_bind().scalar(sa.text('SELECT EXISTS (SELECT 1 FROM ai_token_budget_reservations WHERE reserved_output_tokens = 0)')):
        raise RuntimeError('Cannot downgrade while input-only reservations exist; no accounting history was modified.')
    op.drop_constraint('ck_ai_token_budget_reservations_amounts','ai_token_budget_reservations',type_='check')
    op.create_check_constraint('ck_ai_token_budget_reservations_amounts','ai_token_budget_reservations',
        'estimated_input_tokens >= 0 AND reserved_output_tokens > 0 AND reserved_total_tokens = estimated_input_tokens + reserved_output_tokens')
