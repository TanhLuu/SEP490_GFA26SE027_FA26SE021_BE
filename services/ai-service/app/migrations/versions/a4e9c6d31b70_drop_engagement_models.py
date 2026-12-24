"""The member classifier is trained offline and shipped as a file; the registry of trained revisions is dropped.

Downgrade restores the empty table: the previous code then needs a new training."""
from alembic import op

revision = 'a4e9c6d31b70'
down_revision = 'f1c7b2d9e604'
branch_labels = None
depends_on = None


def upgrade():
    op.execute("DROP TABLE public.ai_engagement_models")


def downgrade():
    op.execute("""CREATE TABLE public.ai_engagement_models (
        id uuid CONSTRAINT pk_ai_engagement_models PRIMARY KEY,
        model_version varchar(64) NOT NULL CONSTRAINT uq_ai_engagement_models_model_version UNIQUE,
        manual_threshold double precision,
        trained_threshold double precision NOT NULL,
        threshold_curve jsonb NOT NULL,
        source varchar(16) NOT NULL,
        parameters jsonb NOT NULL,
        model_artifact jsonb NOT NULL,
        metrics jsonb NOT NULL,
        training_rows integer NOT NULL,
        positive_rows integer NOT NULL,
        is_active boolean NOT NULL,
        trained_at timestamptz NOT NULL DEFAULT now(),
        CONSTRAINT ck_ai_engagement_models_manual_threshold CHECK (manual_threshold > 0 AND manual_threshold < 1),
        CONSTRAINT ck_ai_engagement_models_trained_threshold CHECK (trained_threshold > 0 AND trained_threshold < 1),
        CONSTRAINT ck_ai_engagement_models_rows CHECK (training_rows > 0 AND positive_rows > 0 AND positive_rows < training_rows),
        CONSTRAINT ck_ai_engagement_models_source CHECK (source IN ('SYNTHETIC','OBSERVED')),
        CONSTRAINT ck_ai_engagement_models_json CHECK (jsonb_typeof(model_artifact) = 'object' AND jsonb_typeof(metrics) = 'object'),
        CONSTRAINT ck_ai_engagement_models_settings_json CHECK (jsonb_typeof(parameters) = 'object' AND jsonb_typeof(threshold_curve) = 'array'))""")
    op.execute("CREATE UNIQUE INDEX uq_ai_engagement_models_active ON public.ai_engagement_models (is_active) WHERE is_active")
