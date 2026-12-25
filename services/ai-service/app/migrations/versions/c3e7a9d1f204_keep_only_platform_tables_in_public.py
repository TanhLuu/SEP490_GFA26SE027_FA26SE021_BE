"""Public keeps only the platform-wide AI tables. Association tables exist only in association schemas
(app/migrations_association); the earlier public copies are dropped when empty (a table with rows stops the upgrade)."""
from alembic import op

from app.db.tenancy import ASSOCIATION_TABLES

revision = 'c3e7a9d1f204'
down_revision = 'b9d4f1a3c702'
branch_labels = None
depends_on = None


def upgrade():
    # ai_shared_answers was one of them until it was retired (association revision c8d3f6a1e295).
    tables = ", ".join(f"'{table}'" for table in (*ASSOCIATION_TABLES, "ai_shared_answers"))
    op.execute(f"""
        DO $$
        DECLARE name text; has_rows boolean;
        BEGIN
            FOREACH name IN ARRAY ARRAY[{tables}] LOOP
                IF to_regclass(format('public.%I', name)) IS NOT NULL THEN
                    EXECUTE format('SELECT EXISTS (SELECT 1 FROM public.%I)', name) INTO has_rows;
                    IF has_rows THEN
                        RAISE EXCEPTION 'public.% still holds association data; move it to the association schemas first.', name;
                    END IF;
                END IF;
            END LOOP;
            FOREACH name IN ARRAY ARRAY[{tables}] LOOP
                EXECUTE format('DROP TABLE IF EXISTS public.%I CASCADE', name);
            END LOOP;
        END $$;
        """)


def downgrade():
    # Association data stays in the association schemas; the dropped public copies were empty.
    pass
