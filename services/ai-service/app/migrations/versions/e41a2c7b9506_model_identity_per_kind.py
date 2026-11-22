"""Allow one provider model to have separate Chat and Embedding configurations."""
from alembic import op

revision = "e41a2c7b9506"
down_revision = "d6f204b981a7"
branch_labels = None
depends_on = None


def upgrade():
    op.drop_constraint("uq_ai_models_provider_identity", "ai_models", type_="unique")
    op.create_unique_constraint("uq_ai_models_provider_identity", "ai_models",
                                ["provider_id", "provider_model_name", "model_kind"])


def downgrade():
    # Never delete a model configuration/history to fit the old schema.
    op.execute("""
        DO $$ BEGIN
            IF EXISTS (SELECT 1 FROM ai_models GROUP BY provider_id, provider_model_name HAVING count(*) > 1) THEN
                RAISE EXCEPTION 'Remove duplicate provider-model configurations before downgrading';
            END IF;
        END $$;
    """)
    op.drop_constraint("uq_ai_models_provider_identity", "ai_models", type_="unique")
    op.create_unique_constraint("uq_ai_models_provider_identity", "ai_models",
                                ["provider_id", "provider_model_name"])
