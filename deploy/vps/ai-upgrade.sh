#!/bin/bash
# Called under the deployment lock only on explicit dispatch. Use the deployed
# Alembic chain, not a fresh image or a copy of the production environment.
set -euo pipefail
cd "$(dirname "$0")/../.."
compose() { docker compose --project-directory "$PWD" "$@"; }
pg() { compose exec -T postgres bash /run/demo-config/run bash -c 'export PGUSER="$POSTGRES_USER"; exec "$@"' _ "$@"; }
archive() { compose exec -T database-backup "$@"; }
stage=preflight
created=no
stamp=$(date -u +%Y%m%d%H%M%S)
trial=ai_trial_$stamp
file=/backups/manual/ai_db_before_da1291c4bf82_$stamp.dump
cleanup() {
    local rc=$?
    if [[ $created == yes ]]; then
        pg dropdb -w "$trial" 2>/dev/null || { echo "ai-upgrade cleanup failed: $trial"; rc=1; }
    fi
    if ((rc)); then echo "ai-upgrade failed stage=$stage"; fi
    exit "$rc"
}
trap cleanup EXIT
revision() { pg psql -XqwAt -v ON_ERROR_STOP=1 -d "$1" -c 'SELECT version_num FROM public.alembic_version'; }
upgrade() {
    compose exec -T ai-service bash /run/demo-config/run python - "$1" <<'PY'
import asyncio, sys
from sqlalchemy import text
from sqlalchemy.engine import make_url
from app.core.config import Settings
from app.db.startup import _engine, _upgrade
from app.db.session import Database
from app.api.routes import admin
from app.features.admin_configuration.runtime import runtime_status

async def run():
    settings = Settings()
    url = make_url(settings.connection_string.get_secret_value())
    if url.database != 'ai_db' or url.host != 'postgres':
        raise ValueError('target')
    url = url.set(database=sys.argv[1])
    engine = _engine(url)
    try:
        async with engine.begin() as c:
            await c.execute(text("SET LOCAL lock_timeout='10s'"))
            await c.execute(text("SET LOCAL search_path TO public"))
            await c.execute(text("SELECT pg_advisory_xact_lock(hashtextextended('bizconnect:migrate',0))"))
            await c.execute(text("SELECT set_config('app.tenant_scope','system',true), set_config('app.tenant_id','',true)"))
            if await c.scalar(text("SELECT version_num FROM alembic_version")) != "c3e7a9d1f204":
                raise ValueError('revision')
            await c.execute(text("LOCK TABLE ai_engagement_models IN ACCESS EXCLUSIVE MODE"))
            counts = (await c.execute(text("""SELECT count(*), count(*) FILTER (WHERE is_active),
                count(*) FILTER (WHERE selected_algorithm IS DISTINCT FROM 'logistic_regression'
                    OR feature_version IS DISTINCT FROM 'member-renewal-v4') FROM ai_engagement_models"""))).one()
            if tuple(counts) != (6, 1, 6):
                raise ValueError('classifiers changed')
            await c.run_sync(_upgrade)
            if await c.scalar(text("SELECT version_num FROM alembic_version")) != "da1291c4bf82":
                raise ValueError('unexpected head')
            await c.execute(text("SELECT max_concurrency FROM ai_providers LIMIT 0"))
            await c.execute(text("SELECT model_artifact FROM ai_engagement_models LIMIT 0"))
            await c.execute(text("SELECT chat_model_id,embedding_model_id FROM ai_runtime_models LIMIT 0"))
    finally:
        await engine.dispose()
    print("ai-upgrade committed target=" + ("live" if url.database == "ai_db" else "trial"), flush=True)
    db = Database(url.render_as_string(hide_password=False))
    try:
        status = await runtime_status(db, settings)
        print("ai-upgrade runtime=ok configured=%d" % bool(status["configured"]), flush=True)
        for label, handler, query in (
            ("providers", admin.ListProvidersQueryHandler(db,settings), admin.ListProvidersQuery()),
            ("models", admin.ListModelsQueryHandler(db,settings), admin.ListModelsQuery()),
            ("engagement", admin.ListEngagementModelsQueryHandler(db), admin.ListEngagementModelsQuery())
        ):
            await handler.handle(query)
            print("ai-upgrade " + label + "=ok", flush=True)
    finally:
        await db.engine.dispose()
try:
    asyncio.run(run())
except Exception as e:
    import re
    state = getattr(getattr(e, 'orig', e), 'sqlstate', '') or ''
    print("ai-upgrade error=" + type(e).__name__ + " sqlstate=" + (state if re.fullmatch('[A-Z0-9]{5}',state) else 'none'))
    sys.exit(1)
PY
}
[[ $(revision ai_db) == c3e7a9d1f204 ]]
stage=backup
pg pg_dump -w -Fc -d ai_db | archive sh -ec 'umask 077; mkdir -p /backups/manual; set -C; cat > "$1"; test -s "$1"' _ "$file"
archive sh -ec 'cd /backups/manual; sha256sum "$1" > "$1.sha256"; sha256sum -c "$1.sha256" >/dev/null' _ "$file"
echo "ai-upgrade archive=$file checksum=ok"
stage=restore
pg createdb -w -T template0 -O ai_user "$trial"
created=yes
archive cat "$file" | pg pg_restore -w --exit-on-error --single-transaction -d "$trial"
[[ $(revision "$trial") == c3e7a9d1f204 ]]
echo "ai-upgrade trial restore=ok"
stage=trial
upgrade "$trial"
[[ $(revision "$trial") == da1291c4bf82 ]]
stage=live
upgrade ai_db
[[ $(revision ai_db) == da1291c4bf82 ]]
echo "ai-upgrade verified revision=da1291c4bf82"
