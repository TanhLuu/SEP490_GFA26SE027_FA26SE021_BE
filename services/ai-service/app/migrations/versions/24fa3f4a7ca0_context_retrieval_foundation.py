"""context_retrieval_foundation"""
from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql

revision = '24fa3f4a7ca0'
down_revision = 'e07321c79577'
branch_labels = None
depends_on = None

def upgrade():
    # AI-owned projections only; previous revisions remain unchanged.
    op.create_table('ai_context_sources',
    sa.Column('tenant_id', sa.Uuid(), nullable=False),
    sa.Column('source_type', sa.String(length=64), nullable=False),
    sa.Column('external_source_id', sa.String(length=128), nullable=False),
    sa.Column('display_name', sa.String(length=256), nullable=True),
    sa.Column('is_active', sa.Boolean(), server_default=sa.text('true'), nullable=False),
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.Column('updated_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("btrim(external_source_id) <> ''", name='ck_ai_context_sources_external_id'),
    sa.CheckConstraint("btrim(source_type) <> ''", name='ck_ai_context_sources_type'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_context_sources')),
    sa.UniqueConstraint('tenant_id', 'source_type', 'external_source_id', name='uq_ai_context_sources_identity')
    )
    op.create_index('ix_ai_context_sources_tenant_id', 'ai_context_sources', ['tenant_id'], unique=False)
    op.create_table('ai_context_documents',
    sa.Column('source_id', sa.Uuid(), nullable=False),
    sa.Column('external_document_id', sa.String(length=128), nullable=False),
    sa.Column('source_version', sa.String(length=128), nullable=False),
    sa.Column('title', sa.String(length=256), nullable=True),
    sa.Column('content_sha256', sa.CHAR(length=64), nullable=False),
    sa.Column('is_active', sa.Boolean(), server_default=sa.text('true'), nullable=False),
    sa.Column('expires_at', sa.DateTime(timezone=True), nullable=True),
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.Column('updated_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("btrim(external_document_id) <> ''", name='ck_ai_context_documents_external_id'),
    sa.CheckConstraint("btrim(source_version) <> ''", name='ck_ai_context_documents_version'),
    sa.CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name='ck_ai_context_documents_hash'),
    sa.ForeignKeyConstraint(['source_id'], ['ai_context_sources.id'], name=op.f('fk_ai_context_documents_source_id'), ondelete='RESTRICT'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_context_documents')),
    sa.UniqueConstraint('source_id', 'external_document_id', 'source_version', name='uq_ai_context_documents_version')
    )
    op.create_index('uq_ai_context_documents_current', 'ai_context_documents', ['source_id', 'external_document_id'], unique=True, postgresql_where=sa.text('is_active'))
    op.create_table('ai_context_chunks',
    sa.Column('id', sa.Uuid(), nullable=False),
    sa.Column('document_id', sa.Uuid(), nullable=False),
    sa.Column('chunk_index', sa.Integer(), nullable=False),
    sa.Column('content', sa.Text(), nullable=False),
    sa.Column('content_sha256', sa.CHAR(length=64), nullable=False),
    sa.Column('character_count', sa.Integer(), nullable=False),
    sa.Column('token_estimate', sa.Integer(), nullable=True),
    sa.Column('search_vector', postgresql.TSVECTOR(), sa.Computed("to_tsvector('simple'::regconfig, content)", persisted=True), nullable=False),
    sa.Column('created_at', sa.DateTime(timezone=True), server_default=sa.text('now()'), nullable=False),
    sa.CheckConstraint("content ~ '[^[:space:]]'", name='ck_ai_context_chunks_content'),
    sa.CheckConstraint("content_sha256 ~ '^[0-9a-f]{64}$'", name='ck_ai_context_chunks_hash'),
    sa.CheckConstraint('character_count = char_length(content)', name='ck_ai_context_chunks_length'),
    sa.CheckConstraint('character_count > 0', name='ck_ai_context_chunks_count'),
    sa.CheckConstraint('chunk_index >= 0', name='ck_ai_context_chunks_index'),
    sa.CheckConstraint('token_estimate >= 0', name='ck_ai_context_chunks_tokens'),
    sa.ForeignKeyConstraint(['document_id'], ['ai_context_documents.id'], name=op.f('fk_ai_context_chunks_document_id'), ondelete='RESTRICT'),
    sa.PrimaryKeyConstraint('id', name=op.f('pk_ai_context_chunks')),
    sa.UniqueConstraint('document_id', 'chunk_index', name='uq_ai_context_chunks_position')
    )
    op.create_index('ix_ai_context_chunks_search_vector', 'ai_context_chunks', ['search_vector'], unique=False, postgresql_using='gin')
    op.add_column('ai_executions', sa.Column('context_fingerprint', sa.String(length=64), nullable=True))
    op.add_column('ai_executions', sa.Column('retrieved_chunk_count', sa.Integer(), nullable=True))
    # Alembic autogeneration does not detect CHECK additions to existing tables.
    op.create_check_constraint('ck_ai_executions_retrieved_chunk_count', 'ai_executions', 'retrieved_chunk_count >= 0')

def downgrade():
    op.drop_constraint('ck_ai_executions_retrieved_chunk_count', 'ai_executions', type_='check')
    op.drop_column('ai_executions', 'retrieved_chunk_count')
    op.drop_column('ai_executions', 'context_fingerprint')
    op.drop_index('ix_ai_context_chunks_search_vector', table_name='ai_context_chunks', postgresql_using='gin')
    op.drop_table('ai_context_chunks')
    op.drop_index('uq_ai_context_documents_current', table_name='ai_context_documents', postgresql_where=sa.text('is_active'))
    op.drop_table('ai_context_documents')
    op.drop_index('ix_ai_context_sources_tenant_id', table_name='ai_context_sources')
    op.drop_table('ai_context_sources')
