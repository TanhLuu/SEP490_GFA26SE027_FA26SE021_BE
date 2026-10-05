# BizConnect AI Service

Decision support for BizConnect (FA26SE021). Python 3.12, FastAPI, SQLAlchemy 2
async, asyncpg and Alembic; PEP 621 packaging with pip. AI owns only `ai_db` /
`ai_user`. No sibling database access or external foreign key exists.

## Implemented scope

- Tenant-scoped context and COMPANY candidate projections with immutable versions,
  deactivation, expiry and PostgreSQL `simple` full-text retrieval.
- Deterministic NEED/OPPORTUNITY recommendations. Scores are lexical relevance,
  not probability/confidence; ranking does not call an AI provider.
- Versioned `v1` recommendation explanation, grounded assistant and structured
  advisory engagement analysis through the OPENAI_COMPATIBLE transport.
- Eight authenticated backend-to-backend operations under `/internal/ai`.
  Upstream services own end-user/tenant authorization. AI cannot grant roles or
  change Membership, Connection, Event, Invoice or Payment state.
- RS256 service JWT verification, public-key rotation, safe errors, bounded bodies/
  provider concurrency, stale recovery and opt-in projection maintenance.
  No generic execute endpoint or direct frontend business API.

Provider/model selection uses AI-owned database configuration. Credentials resolve
from external `env://NAME` references, never caller overrides or database secret
values. REMOTE providers require HTTPS outside the Test loopback exception. TLS
verification stays enabled; no redirect, retry or fallback.

Approved projection text and validated explanation/engagement derivatives are
retained. Execution rows store metadata/hashes, not raw prompts/provider envelopes.
Assistant answers remain transient; replay returns metadata with `content=null`.
Physical purge is disabled by default and preserves execution/advisory history.

## Start

From this directory, with Python 3.12 available:

```powershell
python -m venv .venv
.\.venv\Scripts\python -m pip install -e ".[dev]"
# Supply ConnectionStrings__DefaultConnection through external environment.
.\.venv\Scripts\python -m alembic upgrade head
.\.venv\Scripts\python -m alembic check
$env:AI_ENVIRONMENT = "Development"
.\.venv\Scripts\python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 18080 --no-access-log --no-server-header
```

18080 is a temporary example, not an assigned service port. Canonical host port:
**UNRESOLVED**; gateway: **NOT ROUTED YET**; container HTTP: **8080**.
Production requires externally provisioned issuer/audience, exact service-subject
allowlist and RSA PUBLIC keys; invalid trust fails before startup. Development
without trust exposes health/docs but cannot authorize business calls. No automatic
`.env` loading or startup migration.

`GET /health`: liveness 200 even during DB outage.
`GET /health/ready`: PostgreSQL readiness 200/503.
`GET /api/system/info`: service/version/environment only.
Development/Test Swagger: `/swagger`, JSON: `/swagger/v1/swagger.json`,
**11 paths / 11 operations**. Production Swagger/OpenAPI/ReDoc disabled.

Seed requires Development plus `DevelopmentSeed__Enabled=true`. It creates one
disabled provider/model using a non-resolving secret reference; repeated/concurrent
runs preserve metadata. By default no real credential or usable tenant configuration is seeded.

Optional local Ollama bootstrap additionally requires `AI_DEV_OLLAMA_ENABLED=true`,
an explicit valid `AI_DEV_OLLAMA_BASE_URL`, installed `AI_DEV_OLLAMA_MODEL` and
nonzero `AI_DEV_OLLAMA_TENANT_ID`. All three opt-ins are required; Production ignores
development seed. Bootstrap-owned provider/model/tenant rows are deterministic;
unknown ownership conflicts roll back without overwriting administrator data.
No schema change, SDK, auth bypass or automatic model download is introduced.
[Ollama Docker guide](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md) includes
PowerShell setup and local JWT tooling. This is NOT a real IAM issuer.
Local Ollama **VERIFIED IN DEVELOPMENT DOCKER ENVIRONMENT**: `ollama`,
`ollama/ollama:latest`, installed `qwen2.5:3b`, `bizconnect-local` network,
`http://ollama:11434`. Authenticated explanation/assistant/strict engagement and
actual outage/recovery pass; ranking remains zero model calls. This verifies
integration, not model quality. Internet-provider status stays unverified.

## Final verification baseline

- PostgreSQL **18.6**; **12 business tables / 143 columns / 5 migrations**.
- **13 RESTRICT internal FKs / 0 external FKs / 56 CHECK / 12 UNIQUE / 12 PK**.
- **36 indexes / 30 unique / 2 GIN**; schema/model drift: **NONE**.
- **16 discovered / 16 passed / 0 failed / 0 skipped**; isolated real PostgreSQL
  and controlled HTTP provider. No test 17. Master source records final duration.
- Docker build/Production smoke pass; runtime **app / UID 1654**.
- Dependency/import/static checks, clean/repeat migration, seed idempotency,
  two-key auth, body/capacity limits and DB outage/recovery pass.

```powershell
.venv\Scripts\python -m pip check
.venv\Scripts\python -m pytest -q -p no:cacheprovider --tb=short
docker build -t bizconnect-ai services/ai-service # repository root
```

Tests require explicitly disposable `ai_test_*` databases. Use the runbook setup;
never run destructive fixtures on shared data.

**READY FOR CURRENT IMPLEMENTED AI SERVICE SCOPE**

**NOT VERIFIED FOR END-TO-END LIVE PRODUCTION INTEGRATION**. IAM service-token
issuance/provisioning and Internet AI provider remain unverified; producer event
contracts/RabbitMQ consumer are deferred; canonical routing is unresolved.
Ingress limits, global provider quota and retention approval remain external.
Provider call and DB finalization are not globally atomic; purged context may not
be reconstructable. Prompt boundaries do not prove absolute injection immunity.
UAT was not executed.

## Canonical documentation

- [Runbook](../../docs/AI-SERVICE-RUNBOOK.md): installation, configuration, operations.
- [Integration](../../docs/AI-SERVICE-INTEGRATION.md): all eight route contracts.
- [Swagger guide](../../docs/AI-SERVICE-SWAGGER-TEST-GUIDE.md): Development smoke.
- [Report 5 master source](../../docs/testing/AI-SERVICE-TEST-REPORT-SOURCE.md):
  self-contained verified evidence/formal cases; no Office files generated.

Implemented progression: foundation → provider → context/RAG → matching → advisory
→ service integration → hardening → final audit. Vector/semantic search, embeddings,
live event ingestion and domain-authoritative actions are not implemented.
