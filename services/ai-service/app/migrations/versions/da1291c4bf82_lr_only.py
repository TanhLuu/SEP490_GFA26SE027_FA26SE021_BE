"""Keep only logistic regression revisions on the current features and a nullable manual override.

Forest and older feature revisions cannot be served or activated by this code, so they are deleted, the active one
included. Without an active model Insights records MODEL_NOT_READY until the Super Admin trains a new revision."""
from alembic import op

revision = "da1291c4bf82"
down_revision = "a3d6f1c8e402"
branch_labels = None
depends_on = None

STATEMENTS = (
    "LOCK TABLE ai_engagement_models IN ACCESS EXCLUSIVE MODE",
    """DO $$ BEGIN
        IF EXISTS (SELECT FROM ai_engagement_models WHERE selected_algorithm = 'logistic_regression'
            AND feature_version = 'member-renewal-v4' AND (
            synthetic IS DISTINCT FROM (source = 'SYNTHETIC')
            OR (threshold_source = 'TRAINED' AND threshold <> trained_threshold)
            OR logistic_regression->>'kind' IS DISTINCT FROM 'logistic_regression'
            OR logistic_regression->>'feature_version' IS DISTINCT FROM feature_version
            OR jsonb_typeof(metrics->'logistic_regression') IS DISTINCT FROM 'object')) THEN
            RAISE EXCEPTION 'Inconsistent renewal model metadata';
        END IF;
    END $$""",
    """DELETE FROM ai_engagement_models WHERE selected_algorithm IS DISTINCT FROM 'logistic_regression'
        OR feature_version IS DISTINCT FROM 'member-renewal-v4'""",
    """ALTER TABLE ai_engagement_models DROP CONSTRAINT ck_ai_engagement_models_json,
        DROP CONSTRAINT ck_ai_engagement_models_threshold, ALTER COLUMN threshold DROP NOT NULL""",
    """UPDATE ai_engagement_models SET
        threshold = CASE WHEN threshold_source = 'MANUAL' THEN threshold END,
        logistic_regression = logistic_regression - 'kind',
        parameters = parameters - ARRAY['rf_trees','rf_max_depth','rf_min_samples_leaf'],
        metrics = (metrics - 'random_forest' - 'logistic_regression') || (metrics->'logistic_regression')""",
    """ALTER TABLE ai_engagement_models DROP COLUMN random_forest, DROP COLUMN selected_algorithm,
        DROP COLUMN synthetic, DROP COLUMN feature_version, DROP COLUMN threshold_source""",
    "ALTER TABLE ai_engagement_models RENAME COLUMN threshold TO manual_threshold",
    "ALTER TABLE ai_engagement_models RENAME COLUMN logistic_regression TO model_artifact",
    """ALTER TABLE ai_engagement_models ADD CONSTRAINT ck_ai_engagement_models_manual_threshold
        CHECK (manual_threshold > 0 AND manual_threshold < 1),
        ADD CONSTRAINT ck_ai_engagement_models_json CHECK (jsonb_typeof(model_artifact) = 'object' AND jsonb_typeof(metrics) = 'object')""",
)


def upgrade():
    for statement in STATEMENTS:
        op.execute(statement)


def downgrade():
    raise RuntimeError("Restore the pre-migration backup to recover discarded revisions.")
