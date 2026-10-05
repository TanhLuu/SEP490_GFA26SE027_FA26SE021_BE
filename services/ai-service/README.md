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
- Eleven authenticated backend-to-backend operations under `/internal/ai`.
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
Stateless assistant answers remain transient; replay returns metadata with `content=null`.
Optional bounded conversation mode persists successful USER/ASSISTANT pairs.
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
**14 paths / 14 operations**. Production Swagger/OpenAPI/ReDoc disabled.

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

- PostgreSQL **18.6**; **14 business tables / 159 columns / 6 migrations**.
- **15 RESTRICT internal FKs / 0 external FKs / 63 CHECK / 14 UNIQUE / 14 PK**.
- **44 indexes / 34 unique / 2 GIN**; schema/model drift: **NONE**.
- Post-release conversation memory: **20 discovered / 20 passed / 0 failed / 0 skipped,
  60.36s**; the original 18 workflows plus two grouped conversation workflows.
  Isolated PostgreSQL and controlled HTTP provider; Report 5 retains release history.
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
- [Integration](../../docs/AI-SERVICE-INTEGRATION.md): all eleven internal route contracts.
- [Swagger guide](../../docs/AI-SERVICE-SWAGGER-TEST-GUIDE.md): Development smoke.
- [Report 5 master source](../../docs/testing/AI-SERVICE-TEST-REPORT-SOURCE.md):
  self-contained verified evidence/formal cases; no Office files generated.

Implemented progression: foundation → provider → context/RAG → matching → advisory
→ service integration → hardening → final audit. Vector/semantic search, embeddings,
live event ingestion and domain-authoritative actions are not implemented.

## Post-release document upload and RAG

`POST /internal/ai/context/files` requires the existing service JWT and correlation
header. Multipart: `file`, `tenant_id`, `source_type`, `external_source_id`,
`external_document_id`, `source_version`; optional `title`, `expires_at`.
TXT UTF-8/BOM, text PDF and DOCX paragraphs/tables feed the existing ingestion,
SHA/versioning, chunks, PostgreSQL FTS and grounded assistant. No new RAG engine,
table or migration. Raw files are not retained; approved extracted context is
stored in existing chunks. Original filename is response metadata only.

Defaults: file 10 MiB; PDF 200 pages; DOCX 1000 ZIP entries, 50 MiB expanded,
100:1 maximum per-entry compression ratio. Extension/MIME/structure, filename,
ZIP paths/CRC/expansion/macros/DTD are checked. Parsers use a dedicated two-thread
capacity limiter; this is not a CPU/memory sandbox. Multipart is buffered up to
file limit + 64 KiB overhead before parsing; Starlette may temporarily spool a
file, and the form context closes it. JSON remains capped at 256 KiB.
DOC/DOCM/spreadsheets/slides/images/HTML/ZIP/URL fetching are unsupported.
Image-only PDF returns `AI_DOCUMENT_TEXT_NOT_FOUND`; **OCR NOT IMPLEMENTED**.

Dependencies added: `python-multipart` (verified 0.0.32), `pypdf` (6.19.0),
`python-docx` (1.2.0). Real `qwen2.5:3b` grounded TXT, PDF, DOCX paragraph and table
smoke PASS. Current Development OpenAPI **14 paths / 14 operations**, Production docs 404.
Docker image `bizconnect-ai:conversation-dev`; runtime remains app/1654/HTTP8080.
Reproduction commands: [Ollama upload guide](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#document-upload-and-grounded-rag).

## Token Usage and Limits

`AiExecution.input_tokens/output_tokens/total_tokens` store real provider
`usage.prompt_tokens/completion_tokens/total_tokens`, nullable when absent.
Real Ollama audit: **215/11/226**, compared exactly with the same saved execution.
`AiModel.context_window` is metadata, not exact pre-call enforcement. Effective
output is minimum of non-null `AiModel.max_output_tokens`,
`AiTenantConfiguration.max_output_tokens`, `ExecutionRequest.requested_max_output_tokens`,
sent as `max_tokens`; all null means provider default. The request override exists
in the application DTO, not current assistant/explanation/engagement HTTP DTOs.
No exact tokenizer: chunk `token_estimate=ceil(character_count/4)` is an estimate.
RAG context budget defaults to 8000 encoded characters including provenance;
only selected whole chunks reach the model. Daily/monthly/per-user/plan quotas,
cost accounting, reservations and distributed token settlement are not implemented.
Authentication JWTs are separate from model token usage.

## Bounded Conversation Memory

Create `POST /internal/ai/conversations` with `tenant_id`, a symbolic
`external_actor_id` (1–128 chars), and optional shorter timezone-aware `expires_at`.
Server generates the UUID and derives owner from **validated service JWT sub**.
Upstream verifies the end user's tenant/actor authority; AI does not validate an
IAM end-user identity. Continue `/internal/ai/assistant/answer` with the returned
`conversation_id` and same actor/tenant/service. Ownership mismatch returns safe404.
Without conversation_id, the existing v1/stateless behavior is unchanged.

Conversation mode uses immutable `assistant.grounded/v2`: trusted system, freshly
retrieved encoded RAG, chronological prior USER/ASSISTANT pairs, current USER.
RAG remains lexical tenant-scoped document memory; history is conversation-scoped
application data. No cross-conversation recall, summaries or personal profiling.
Default storage ceilings: **4000 chars/message, 200 messages/conversation**.
Default prompt window: **20 messages / 12000 history chars / 32000 total input
chars**, complete newest pairs only, oldest pairs dropped from the prompt.
No semantic truncation or silent storage eviction. Exact tokenizer enforcement
is **NOT IMPLEMENTED**; model context_window remains metadata.

Default TTL30 days, configurable1–90; caller may only shorten it. Expired/inactive
conversations cannot supply history or accept turns. Deactivation is soft and
idempotent. Physical purge requires `AI_MAINTENANCE_ENABLED=true` and positive
`AI_CONVERSATION_PURGE_AFTER_DAYS` (default0, disabled): updated_at before cutoff
and inactive or expires_at before cutoff; bounded100, messages before parent.
Active unexpired/recent inactive rows remain. Disabled purge retains expired
content physically; expiry immediately removes eligibility, not rows.

PostgreSQL session advisory lock per UUID serializes ownership→replay→history→
RAG→provider→success commit across replicas. Dedicated NullPool connection closes
on success/failure/timeout/cancellation; no DB transaction across provider I/O.
Different conversations run concurrently. Lock wait defaults30s, bounded120s.
Pair + execution success commit atomically; external provider and DB cannot.
Failed provider/commit stores no pair and is never automatically retried.
Replay checks stable caller-input hash before fresh history, returns same execution,
duplicate=true/content=null, no second call/pair. Changed logical input conflicts;
mutable model/RAG/history do not invalidate a completed conversation replay.

Two new tables only: `ai_conversations`, `ai_conversation_messages`; new head
`9bf31ea6c420`. No seeded chats, provider envelope, system/RAG bundle or JWT storage;
no body/history logging. Conversation content requires upstream privacy approval.
See [tested PowerShell flow](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#bounded-conversation-memory).

## Current Super Admin AI Configuration Status

The inspected current IAM checkout is scaffold; it contains no `SUPER_ADMIN`
definition, so this branch cannot establish the IAM role implementation. AI has
no callable admin API for model context/output limits, tenant output limits,
quota, provider metadata or secret references. All are **NOT IMPLEMENTED** as
admin APIs; persisted metadata is not an administration endpoint. Future upstream
authenticated admin integration needs an authoritative contract. No X-Role bypass
or caller-declared admin identity was added. Providers keep `secret_reference`;
`env://NAME` resolves externally at runtime, no raw secret is stored/returned.
