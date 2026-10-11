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
- Nineteen authenticated backend-to-backend operations (12 business + 7 admin) under `/internal/ai`.
  Upstream services own end-user/tenant authorization. AI cannot grant roles or
  change Membership, Connection, Event, Invoice or Payment state.
- RS256 service JWT verification, public-key rotation, safe errors, bounded bodies/
  provider concurrency, stale recovery and opt-in projection maintenance.
  No generic execute endpoint or direct frontend business API.

Provider/model selection uses AI-owned database configuration. Credentials resolve
from external `env://NAME` references, never caller overrides or database secret
values. REMOTE providers require HTTPS outside the Test loopback exception. TLS
verification stays enabled; the HTTP transport follows no redirects and retries no request.
Ordered package models support bounded orchestration failover on provider availability
errors; see [policy and conservative accounting](docs/PLATFORM-ENTITLEMENTS.md#package-model-priority-extension).
Legacy single-model configuration and invalid-output paths do not fail over.

Approved projection text and validated explanation/engagement derivatives are
retained. Execution rows store metadata/hashes, not raw prompts/provider envelopes.
Stateless assistant answers remain transient; replay returns metadata with `content=null`.
Optional bounded conversation mode persists successful USER/ASSISTANT pairs.
Physical purge is disabled by default and preserves execution/advisory history.

## Start

For Windows, macOS/Linux and Docker setup, see the current
[AI Service startup guide](../../docs/update/AI-SERVICE-STARTUP.md).

From this directory, with Python 3.12 available:

```powershell
python -m venv .venv
.\.venv\Scripts\python -m pip install -e ".[dev]"
# Supply ConnectionStrings__DefaultConnection through external environment.
.\.venv\Scripts\python -m alembic upgrade head
.\.venv\Scripts\python -m alembic check
$env:AI_ENVIRONMENT = "Development"
.\.venv\Scripts\python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header
```

Local HTTP API: **5901**; private gRPC: **5900**. Gateway intentionally has no public AI route; container HTTP remains **8080**.
Production requires externally provisioned issuer/audience, exact service-subject
allowlist and RSA PUBLIC keys; invalid trust fails before startup. Development
without trust exposes health/docs but cannot authorize business calls. No automatic
startup migration. Current settings load the service-local `.env`; process environment
variables take precedence.

`GET /health`: liveness 200 even during DB outage.
`GET /health/ready`: PostgreSQL readiness 200/503.
`GET /api/system/info`: service/version/environment only.
Development/Test Swagger: `/swagger`, JSON: `/swagger/v1/swagger.json`,
**22 paths / 23 operations**. Production Swagger/OpenAPI/ReDoc disabled.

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

- PostgreSQL **18.6**; **16 business tables / 184 columns / 7 migrations**.
- **18 RESTRICT internal FKs / 0 external FKs / 72 CHECK / 16 UNIQUE / 16 PK**.
- **51 indexes / 38 unique / 2 GIN**; schema/model drift: **NONE**.
- Company/Membership smart context: **28 discovered / 28 passed / 0 failed / 0 skipped**, **123.40s**.
  Added three broad projection/aggregate/planning workflows. Historical Event Planning stabilization: **25/25**, **88.56s**;
  unchanged 23 workflows plus two grouped Event Planning workflows. Historical pre-Event baseline: **23/23**, **79.58s**.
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
- [Integration](../../docs/AI-SERVICE-INTEGRATION.md): all nineteen internal operation contracts.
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
smoke PASS. Current Development OpenAPI **22 paths / 23 operations**, Production docs 404.
Docker image `bizconnect-ai:event-planning-dev`; runtime remains app/1654/HTTP8080.
Reproduction commands: [Ollama upload guide](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#document-upload-and-grounded-rag).

## Token Budget: Daily UTC / Monthly UTC

JWT is an authentication token. AI model tokens are provider input + output;
daily/monthly budgets are operational limits, not money, credits or requests.
`daily_total_token_budget` and `monthly_total_token_budget` are positive nullable
BIGINT values: null means unlimited for that period; zero is invalid. Periods are
UTC calendar day and calendar month; rollover creates new counters, preserving history.

All provider-backed execution reserves `ceil(final message content chars / 4)`
estimated input plus capped output in PostgreSQL before network I/O. Final messages
include system instructions, selected RAG, conversation history and current input.
Effective output is the minimum of normal model/tenant/application-request limits
and each finite period's `budget-used-reserved-estimated_input` allowance.
If no positive allowance exists: **429 AI_TOKEN_BUDGET_EXCEEDED**, zero provider calls.
If every output/time-period limit is null, the explicit bounded reservation default
is 4096 output tokens (`AI_TOKEN_RESERVATION_DEFAULT_OUTPUT_TOKENS`), not a time quota.
`context_window` remains metadata, not exact tokenization enforcement.

Actual trustworthy usage stays in AiExecution and finalizes quota with
`ACTUAL_PROVIDER_USAGE`. Missing/contradictory usage leaves actual fields unknown
and charges the full reservation with `ESTIMATED_RESERVATION`. Unused reservation
is released; actual overruns remain truthful and reduce future capacity. Without
exact provider tokenization, pre-call enforcement is conservative, not mathematically exact.
Clear failures release; timeout/cancel/unknown outcomes retain reservation for bounded
conservative stale recovery (default600s) at startup/existing maintenance, never provider retry.

Tenant transaction advisory lock serializes reserve/reconcile/config updates;
conversation lock comes first. No tenant lock/SQL transaction spans provider I/O.
Replay charges once. Ranking, extraction, chunking, retrieval and persistence alone
consume zero model tokens. Per-user/plan quotas, money/cost ledger and Billing
entitlement integration are not implemented.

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

Conversation memory added `ai_conversations` and `ai_conversation_messages` in
preserved migration `9bf31ea6c420`; current head is `b7d402ce18a9`. No seeded chats, provider envelope, system/RAG bundle or JWT storage;
no body/history logging. Conversation content requires upstream privacy approval.
See [tested PowerShell flow](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#bounded-conversation-memory).

## AI Administration / Super Admin Authorization Boundary

**DIRECT SUPER_ADMIN USER AUTHORIZATION: NOT IMPLEMENTED / NOT VERIFIED.**
The inspected IAM checkout is scaffold, without an authoritative SUPER_ADMIN contract.
**SERVICE-MEDIATED AI ADMIN CONFIGURATION: IMPLEMENTED.** Seven operations under
`/internal/ai/admin` configure providers/models/tenant limits and query token usage.
Verified service JWT -> general exact subject allowlist -> dedicated
`AI_ADMIN_SERVICE_SUBJECTS` exact allowlist. Admin defaults empty, requires general
allowlist membership, rejects blanks/wildcards/>100 entries. Missing/invalidJWT401;
normal service403; authorized admin200. No X-Role/header/body bypass or direct browser API.
Upstream admin-owning service must enforce user/tenant/platform authorization.

Providers use existing metadata and external `env://NAME` references, never raw keys;
LOCAL trusted HTTP allowed, REMOTE HTTPS, TLS verification/redirect restrictions preserved.
Models are provider-scoped; PUT requires provider_code, preserving existing identities.
Active tenant configuration needs enabled CHAT defaults; disabled preconfiguration is
allowed. Lowering budgets preserves consumed/reserved history and blocks future calls;
raising applies immediately. No DELETE or usage-reset API exists.
See [admin contracts](../../docs/AI-SERVICE-INTEGRATION.md#ai-administration) and
[tested PowerShell](../../docs/AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#ai-administration-and-token-budget).

Previous admin/token checkpoint qwen2.5:3b audit: assistant461/9/470, engagement558/56/614,
conversation494/26/520 then542/16/558, raised-budget retry461/9/470.
All five actual totals exactly match execution, finalized reservation and UTC counters;
delta2632, reserved0. Small-budget429 caused zero model calls. History estimate412->455.
TXT/text-PDF/DOCX grounding and AI-only restart/isolation/deactivation pass.
Historical Report5 stays unchanged; Internet provider/real IAM issuance remain unverified.

## Event Planning Copilot (AI-side Phase 1)

`POST /internal/ai/events/plan` accepts a tenant UUID, objective and optional bounded
format/period/attendee/constraint/audience fields and structured member segments,
historical events and NEED/OPPORTUNITY signals. It requires an allowlisted service
JWT and correlation ID, **not** an admin subject. Upstream authorizes the Association
user and tenant. No documents, RAG, conversation memory or sibling DB query is required.

Application-owned `event.planning/v1` separates untrusted caller data from system instructions.
Strict bounded JSON proposal: title, summary, topics, agenda, target audience,
checklist, risks and rationale. Extra fields, invalid JSON, duplicate JSON keys,
HTML and authoritative status markers are rejected. Human review/edit/confirmation
is required; AI does not create, publish, register, invite or pay for an Event.
Prompt/output guards do not guarantee factual correctness or absolute injection immunity.

Event Planning sends `response_format.type=json_schema`, with the schema generated
from `EventPlanProposal`, through the generic OpenAI-compatible transport. The caller
cannot supply a format/schema. The prompt gives exact field names and a minimal valid
example; strict local validation remains mandatory. Unsupported providers fail safely,
without a second request or unconstrained fallback. Other capabilities keep their
existing payloads. Schema identity participates in the idempotency fingerprint.
See [Ollama structured outputs](https://docs.ollama.com/capabilities/structured-outputs).

The existing tenant model defaults, transport/capacity/timeouts and daily/monthly
token reservation/reconciliation apply. No caller provider/model/secret override,
retry, fallback, new quota engine, table or migration. Requests and proposals are
transient; only existing execution/accounting metadata is retained. Matching replay
returns `duplicate=true`, execution metadata and `proposal=null`, without another
model call/charge. Preserve the first proposal in the authorized upstream workflow.
See [Event Planning contract](../../docs/AI-SERVICE-INTEGRATION.md#event-planning-copilot)
and [Swagger flow](../../docs/AI-SERVICE-SWAGGER-TEST-GUIDE.md#event-planning).

Community & Event apply-to-DRAFT integration, B2B context producers,
dedicated IAM permission, subscription entitlement, Notification
invitations and Insights forecasting are **NOT IMPLEMENTED**. Direct end-user
SUPER_ADMIN authentication in AI is not implemented. Real IAM service issuance
and Internet providers remain unverified; provider and DB are not globally atomic.

Real Development Docker stabilization **3/3 PASS**, Ollama0.32.5 / `qwen2.5:3b`:

| Distinct scenario | Input / output / total | Provider calls | Daily/monthly delta |
| --- | --- | ---: | ---: |
| Manufacturing + technology, offline | 606 / 326 / 932 | 1 | +932 each |
| SME digital transformation, online | 611 / 263 / 874 | 1 | +874 each |
| Logistics networking, hybrid | 610 / 325 / 935 | 1 | +935 each |

All three proposals passed the unchanged strict DTO/validator; each replay returned
metadata/proposal=null, with no extra provider call or charge. Reservations finalized
with actual provider usage; reserved0. The pre-fix real response used unsupported
agenda keys `optional_description` and `positive_integers_duration_minutes`, causing
`extra_forbidden`; no alias canonicalization or retry was added. Temporary output
limits2048 were restored to model512/tenant256 after each request. The ordinary256
cap can still truncate a full proposal and correctly yield502. No Event was created.
This verifies local integration, not factual quality, venue/speaker availability,
real IAM issuance or Internet-provider operation. Schema remains16tables/184columns/
7migrations; Alembic comparison has no drift. Report5 history is unchanged.

## Company/Membership smart context

Implemented: Company-owned, paginated operator sync → authenticated
`PUT /internal/ai/company-memberships` → existing `ai_match_candidates` →
deterministic local aggregate → Event Planning. No new table, migration or broker.
Only allowlisted `company-membership-service` may publish this contract. Deployment
provisions the RS256 issuer/audience/key trust externally; this is not verified IAM issuance.

Company and Membership must both be `ACTIVE` to count. No invented expiry transition:
Company owns membership lifecycle. Non-active records publish minimal version tombstones.
Private profiles still contribute to the eligible count but expose no profile fields.
Public profile descriptions, industry **codes**, and at most20 PUBLIC/ACTIVE capability
and product names are projected; no contacts, legal/tax, billing, tokens or attachments.

`cm:<CompanyId>` is reserved in generic candidate APIs; matching remains COMPANY,
PostgreSQL FTS and deterministic lexical ranking. Real Company/Membership versions
form a vector: stale component ignored, duplicate unchanged state no-op, changed data
at identical versions409. Latest version markers survive opt-in retention cleanup.
Industry catalog is read-only in current APIs; out-of-band catalog edits without a
Company version change conflict safely rather than silently overriding ordered data.

Aggregate: eligible member count, industry/capability/product counts; stable frequency/
label ordering, at most20 labels per group,6000 UTF-8 bytes, no company-name list.
Caller context stays intact; aggregate appears separately as `local_company_membership`.
Combined snapshot ≤24000 UTF-8 bytes and the existing final execution input bound.
No projection keeps the previous API behavior. Sync/bootstrap/aggregation use zero
provider calls or token charges. Last-synchronized data is advisory, not guaranteed live.

Production bootstrap/reconciliation is explicit and repeatable; schedule the Company
operator command at the required freshness interval and repeat from page1 after a
concurrent source edit or interrupted run. There is no automatic Company event publisher.
See [contract](../../docs/AI-SERVICE-INTEGRATION.md#companymembership-smart-context)
and [operator steps](../../docs/AI-SERVICE-RUNBOOK.md#companymembership-bootstrap).
Development inventory is now **22 paths / 23 operations**; Production docs remain404.

Fresh verification: Company21/21, AI28/28, Platform Critical18/18; failed0/skipped0,
Company build0 errors/warnings, both new Docker images built. Six-service smoke:
all live/ready200, running with restartCount0. AI16/184/7 and Company32/278/2 unchanged,
both drift checks clean. No Full331, Report5/Office or other service source changes.

Real Company operator sync bootstrapped tenant A (two eligible + one suspended) and
tenant B (one eligible), repeated A without adding candidate versions (four rows).
Real Ollama `qwen2.5:3b` proposal **Manufacturing-Tech Connect Summit** passed with
caller member_segments omitted; wire observer confirmed local A aggregate and strict
schema, one model call, usage **654 input /285 output /939 total**, reserved0.
Replay made no call/charge; temporary output limits2048 were restored. A prior
harness connection failure retained an uncertain reservation; the existing timed
recovery finalized its conservative estimate without resetting counters or retrying
the provider. This is local controlled deployment evidence, not live IAM/Internet verification.

# Platform subscription entitlement

Provider execution now fails closed unless a current authoritative `AI_ACCESS` snapshot permits it. Model selection and token/output ceilings come from the signed purchased package policy; no Tenant configuration is required. See [Platform entitlement contract](docs/PLATFORM-ENTITLEMENTS.md) for private service authentication, migration, ordering, replay and expiry behavior.
