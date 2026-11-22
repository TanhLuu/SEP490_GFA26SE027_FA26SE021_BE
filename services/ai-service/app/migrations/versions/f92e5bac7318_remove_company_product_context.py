"""Remove retired product catalogue from derived company profiles; preserve identities and citations."""
from alembic import op

revision = "f92e5bac7318"
down_revision = "e81d4a9c6207"
branch_labels = None
depends_on = None


def upgrade():
    # Keep candidate/document IDs for historical foreign keys, but remove retired content.
    marker = "Company profile awaiting synchronization"
    digest = "encode(sha256(convert_to('" + marker + "', 'UTF8')), 'hex')"
    op.execute(f"""
        UPDATE ai_match_candidates SET profile_text = '{marker}', profile_sha256 = {digest},
            is_active = false, expires_at = CURRENT_TIMESTAMP, updated_at = CURRENT_TIMESTAMP
        WHERE candidate_type = 'COMPANY' AND
            (external_candidate_id LIKE 'cm:%' OR external_candidate_id LIKE 'b2b:%')
    """)
    scope = "SELECT d.id FROM ai_context_documents d JOIN ai_context_sources s ON s.id = d.source_id WHERE s.source_type = 'COMPANY_PUBLIC_PROFILE'"
    op.execute(f"DELETE FROM ai_context_embeddings WHERE chunk_id IN (SELECT id FROM ai_context_chunks WHERE document_id IN ({scope}))")
    op.execute(f"""
        UPDATE ai_context_chunks SET content = '{marker}', content_sha256 = {digest},
            character_count = char_length('{marker}'), token_estimate = 10
        WHERE document_id IN ({scope})
    """)
    op.execute(f"""
        UPDATE ai_context_documents SET content_sha256 = {digest}, is_active = false,
            expires_at = CURRENT_TIMESTAMP, updated_at = CURRENT_TIMESTAMP WHERE id IN ({scope})
    """)
    op.execute("UPDATE ai_context_sources SET is_active = false, updated_at = CURRENT_TIMESTAMP WHERE source_type = 'COMPANY_PUBLIC_PROFILE'")


def downgrade():
    # No schema change to undo. Redacted derived content is intentionally not restored;
    # restoring old profile values requires the pre-migration backup.
    pass
