"""Move generation budgets out of the Super Admin usage policy into server configuration.

Stored revisions keep only business choices; the removed keys are read from AI_* settings instead.
"""
from alembic import op

revision = 'b7d2f9a4c615'
down_revision = 'a1c3e5f7b902'
branch_labels = None
depends_on = None

TECHNICAL_KEYS = ('chat_output_tokens', 'summary_output_tokens', 'matching_output_tokens', 'engagement_output_tokens',
                  'dialogue_output_tokens', 'planning_output_tokens', 'clarification_output_tokens',
                  'context_max_chars', 'history_max_chars')
# Server defaults at the time of this migration, used only to make downgraded revisions valid again.
DEFAULTS = {'chat_output_tokens': 384, 'summary_output_tokens': 768, 'matching_output_tokens': 512,
            'engagement_output_tokens': 512, 'dialogue_output_tokens': 96, 'planning_output_tokens': 256,
            'clarification_output_tokens': 128, 'context_max_chars': 6000, 'history_max_chars': 3000}


def upgrade():
    removed = ' - '.join(f"'{key}'" for key in TECHNICAL_KEYS)
    op.execute(f'UPDATE ai_usage_policy_revisions SET configuration = configuration - {removed}')


def downgrade():
    restored = ', '.join(f"'{key}', {value}" for key, value in DEFAULTS.items())
    op.execute(f'UPDATE ai_usage_policy_revisions SET configuration = jsonb_build_object({restored}) || configuration')
