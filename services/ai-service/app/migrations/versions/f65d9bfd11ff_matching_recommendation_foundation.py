"""matching_recommendation_foundation"""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = 'f65d9bfd11ff'
down_revision = '24fa3f4a7ca0'
branch_labels = None
depends_on = None

def upgrade():
    # AI-owned advisory projections only; no previous schema is rewritten.
    op.create_table('ai_match_candidates',
    sa.Column('tenant_id', sa.Uuid(), nullable=False),
    sa.Column('candidate_type', sa.String(length=32), nullable=False),
    sa.Column('external_candidate_id', sa.String(length=128), nullable=False),
    sa.Column('source_version', sa.String(length=128), nullable=False),
    sa.Column('display_name', sa.String(length=256), nullable=True),
    sa.Column('profile_text', sa.Text(), nullable=False),
    sa.Column('profile_sha256', sa.CHAR(length=64), nullable=False),
    sa.Column('is_active', sa.Boolean(), server_default=sa.text('true'), nullable=False),
    sa.Column('expires_at', sa.DateTime(timezone=True), nullable=True),
    sa.Column('search_vector', postgresql.TSVECTOR(), sa.Computed("to_tsvector('simple'::regconfig, profile_text)", persisted=True), nullable=False),
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.Column('updated_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("btrim(external_candidate_id) <> ''", name='ck_ai_match_candidates_external_id'),
    sa.CheckConstraint("btrim(source_version) <> ''", name='ck_ai_match_candidates_version'),
    sa.CheckConstraint("candidate_type = 'COMPANY'", name='ck_ai_match_candidates_type'),
    sa.CheckConstraint("profile_sha256 ~ '^[0-9a-f]{64}$'", name='ck_ai_match_candidates_hash'),
    sa.CheckConstraint("profile_text ~ '[^[:space:]]' AND char_length(profile_text) <= 100000", name='ck_ai_match_candidates_profile'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_match_candidates')),
    sa.UniqueConstraint('tenant_id', 'candidate_type', 'external_candidate_id', 'source_version', name='uq_ai_match_candidates_version')
    )
    op.create_index('ix_ai_match_candidates_search_vector', 'ai_match_candidates', ['search_vector'], unique=False, postgresql_using='gin')
    op.create_index('uq_ai_match_candidates_current', 'ai_match_candidates', ['tenant_id', 'candidate_type', 'external_candidate_id'], unique=True, postgresql_where=sa.text('is_active'))
    op.create_table('ai_recommendation_runs',
    sa.Column('tenant_id', sa.Uuid(), nullable=False),
    sa.Column('subject_type', sa.String(length=32), nullable=False),
    sa.Column('external_subject_id', sa.String(length=128), nullable=False),
    sa.Column('subject_version', sa.String(length=128), nullable=False),
    sa.Column('query_sha256', sa.CHAR(length=64), nullable=False),
    sa.Column('request_fingerprint', sa.CHAR(length=64), nullable=False),
    sa.Column('candidate_set_fingerprint', sa.CHAR(length=64), nullable=False),
    sa.Column('idempotency_key', sa.String(length=128), nullable=True),
    sa.Column('top_k', sa.Integer(), nullable=False),
    sa.Column('status', sa.String(length=16), nullable=False),
    sa.Column('candidate_count', sa.Integer(), nullable=False),
    sa.Column('error_code', sa.String(length=64), nullable=True),
    sa.Column('started_at', sa.DateTime(timezone=True), nullable=False),
    sa.Column('completed_at', sa.DateTime(timezone=True), nullable=True),
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.Column('updated_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("(status = 'RUNNING' AND completed_at IS NULL) OR (status IN ('SUCCEEDED', 'FAILED') AND completed_at IS NOT NULL)", name='ck_ai_recommendation_runs_completion'),
    sa.CheckConstraint("btrim(external_subject_id) <> ''", name='ck_ai_recommendation_runs_external_id'),
    sa.CheckConstraint("btrim(subject_version) <> ''", name='ck_ai_recommendation_runs_version'),
    sa.CheckConstraint("candidate_set_fingerprint ~ '^[0-9a-f]{64}$'", name='ck_ai_recommendation_runs_set_hash'),
    sa.CheckConstraint("query_sha256 ~ '^[0-9a-f]{64}$'", name='ck_ai_recommendation_runs_query_hash'),
    sa.CheckConstraint("request_fingerprint ~ '^[0-9a-f]{64}$'", name='ck_ai_recommendation_runs_request_hash'),
    sa.CheckConstraint("status IN ('RUNNING', 'SUCCEEDED', 'FAILED')", name='ck_ai_recommendation_runs_status'),
    sa.CheckConstraint("subject_type IN ('NEED', 'OPPORTUNITY')", name='ck_ai_recommendation_runs_subject'),
    sa.CheckConstraint('candidate_count >= 0 AND candidate_count <= top_k', name='ck_ai_recommendation_runs_count'),
    sa.CheckConstraint('completed_at >= started_at', name='ck_ai_recommendation_runs_time_order'),
    sa.CheckConstraint('top_k BETWEEN 1 AND 100', name='ck_ai_recommendation_runs_top_k'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_recommendation_runs'))
    )
    op.create_index('ix_ai_recommendation_runs_tenant_id', 'ai_recommendation_runs', ['tenant_id'], unique=False)
    op.create_index('uq_ai_recommendation_runs_idempotency', 'ai_recommendation_runs', ['tenant_id', 'subject_type', 'external_subject_id', 'idempotency_key'], unique=True, postgresql_where=sa.text('idempotency_key IS NOT NULL'))
    op.create_table('ai_recommendation_results',
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('recommendation_run_id', sa.Uuid(), nullable=False),
    sa.Column('candidate_id', sa.Uuid(), nullable=False),
    sa.Column('rank', sa.Integer(), nullable=False),
    sa.Column('score', sa.Float(), nullable=False),
    sa.Column('score_kind', sa.String(length=32), nullable=False),
    sa.Column('reason_code', sa.String(length=64), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("reason_code = 'LEXICAL_MATCH'", name='ck_ai_recommendation_results_reason'),
    sa.CheckConstraint("score >= 0 AND score < 'Infinity'::double precision", name='ck_ai_recommendation_results_score'),
    sa.CheckConstraint("score_kind = 'LEXICAL_FTS'", name='ck_ai_recommendation_results_kind'),
    sa.CheckConstraint('rank >= 1', name='ck_ai_recommendation_results_rank'),
    sa.ForeignKeyConstraint(['candidate_id'], ['ai_match_candidates.id'], name=op.f('fk_ai_recommendation_results_candidate_id'), ondelete='RESTRICT'),
    sa.ForeignKeyConstraint(['recommendation_run_id'], ['ai_recommendation_runs.id'], name=op.f('fk_ai_recommendation_results_recommendation_run_id'), ondelete='RESTRICT'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_recommendation_results')),
    sa.UniqueConstraint('recommendation_run_id', 'candidate_id', name='uq_ai_recommendation_results_candidate'),
    sa.UniqueConstraint('recommendation_run_id', 'rank', name='uq_ai_recommendation_results_rank')
    )

def downgrade():
    # Roll back only on disposable/explicitly approved databases: history is data.
    op.drop_table('ai_recommendation_results')
    op.drop_index('uq_ai_recommendation_runs_idempotency', table_name='ai_recommendation_runs', postgresql_where=sa.text('idempotency_key IS NOT NULL'))
    op.drop_index('ix_ai_recommendation_runs_tenant_id', table_name='ai_recommendation_runs')
    op.drop_table('ai_recommendation_runs')
    op.drop_index('uq_ai_match_candidates_current', table_name='ai_match_candidates', postgresql_where=sa.text('is_active'))
    op.drop_index('ix_ai_match_candidates_search_vector', table_name='ai_match_candidates', postgresql_using='gin')
    op.drop_table('ai_match_candidates')
