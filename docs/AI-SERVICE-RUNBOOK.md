# AI Service Runbook

## Scope and prerequisites

Operate only `services/ai-service` and AI-owned PostgreSQL. Python 3.12, pip,
PostgreSQL 18 and Docker are the verified stack. Windows host Python was unavailable
during the final audit; Linux Python 3.12 in Docker executed installation/tests.
AI is advisory; owning services retain identity, authorization and domain truth.

Local HTTP port **5901**, private gRPC **5900**; neither is publicly routed by Gateway. Container HTTP 8080 requires external ingress/TLS/network controls.

## Install and database

Post-Phase-8 optional Development Ollama setup:
[PowerShell Docker guide](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md). Default disabled;
requires Development + `DevelopmentSeed__Enabled=true` + `AI_DEV_OLLAMA_ENABLED=true`
and explicit URL/model/tenant. It uses existing LOCAL/OPENAI_COMPATIBLE transport,
without credential. Conflicting non-bootstrap-owned configuration fails safely.
Dev JWT signing is separate tooling; runtime mounts public key only. Real Ollama
`qwen2.5:3b` in `ollama` is verified through `bizconnect-local`, including strict
engagement and actual outage/recovery. Integration PASS does not prove model quality.
Historical Report5 results and production trust requirements remain unchanged.

From `services/ai-service`:

```powershell
python -m venv .venv
.\.venv\Scripts\python -m pip install -e ".[dev]"
.\.venv\Scripts\python -m pip check
```

Use an externally provisioned, least-privilege `ai_user` and AI-owned `ai_db`.
Supply `ConnectionStrings__DefaultConnection` as an external environment value:
`postgresql+asyncpg://ai_user:<URL_ENCODED_PASSWORD>@<DB_HOST>:5432/ai_db`.
Do not copy a real credential into files or Markdown. Startup does not migrate.

```powershell
.\.venv\Scripts\python -m alembic upgrade head
.\.venv\Scripts\python -m alembic upgrade head # safe no-op
.\.venv\Scripts\python -m alembic check
```

Baseline: 16 business tables, 184 columns, 7 migrations; current head
`b7d402ce18a9`. Never downgrade shared data. Historical Phase 2 downgrade may
conflict with newer keys reused across capabilities; no data deletion workaround.

## Configuration inventory

Variables are read from environment; `.env.example` is illustrative and is not
loaded automatically. None of the following represents a configured real secret.

| Key | Default / policy |
| --- | --- |
| AI_ENVIRONMENT | Production; Development/Test also accepted |
| AI_LOG_LEVEL | INFO; controlled safe event logs |
| ConnectionStrings__DefaultConnection | Unset; PostgreSQL asyncpg URL |
| DevelopmentSeed__Enabled | false; effective only in Development |
| AI_DEV_OLLAMA_ENABLED | false; additionally requires Development and seed enabled |
| AI_DEV_OLLAMA_BASE_URL | unset; required valid trusted LOCAL URL when bootstrap enabled |
| AI_DEV_OLLAMA_MODEL | unset; required explicit installed model name, 1–128 chars, nonblank/no NUL |
| AI_DEV_OLLAMA_TENANT_ID | unset; required nonzero external development tenant UUID |
| AI_PROVIDER_TIMEOUT_SECONDS | 30; 0.05–120 seconds, finite |
| AI_ADMIN_SERVICE_SUBJECTS | empty; <=100 exact symbolic entries, all in general allowlist; no automatic Dev subject |
| AI_TOKEN_RESERVATION_STALE_AFTER_SECONDS | 600; 300–86400; startup and existing maintenance |
| AI_TOKEN_RESERVATION_DEFAULT_OUTPUT_TOKENS | 4096; 1–32768; only when all output/time-period limits null |
| AI_IAM_ISSUER | Required in Production; Dev/Test default https://localhost:5100 |
| AI_IAM_AUDIENCE | Required in Production; Dev/Test default bizconnect.local |
| AI_IAM_EXPECTED_KID | Legacy exact key identity, no wildcard |
| AI_IAM_PUBLIC_KEY_PATH | Legacy external RSA PUBLIC PEM path |
| AI_IAM_TRUSTED_KEYS_JSON | Optional 1–16 exact unique kid/public_key_path entries; overrides legacy pair |
| AI_ALLOWED_SERVICE_SUBJECTS | Required exact comma-separated service subjects, each 1–100 symbolic chars |
| AI_EXECUTION_STALE_AFTER_SECONDS | 300; 30–86400 |
| AI_PROVIDER_MAX_CONCURRENCY | 8; 1–128 per process |
| AI_PROVIDER_QUEUE_TIMEOUT_SECONDS | 2; 0.05–30, finite |
| AI_INTERNAL_MAX_BODY_BYTES | 262144; 1024–4194304 |
| AI_DOCUMENT_UPLOAD_MAX_BYTES | 10485760 (10 MiB); 1024–20971520 |
| AI_DOCUMENT_PDF_MAX_PAGES | 200; 1–500 |
| AI_DOCUMENT_DOCX_MAX_ENTRIES | 1000; 2–2000 |
| AI_DOCUMENT_DOCX_MAX_UNCOMPRESSED_BYTES | 52428800 (50 MiB); 1024–104857600 |
| AI_DOCUMENT_DOCX_MAX_COMPRESSION_RATIO | 100 per entry; 1–200, finite |
| AI_CONTEXT_MAX_DOCUMENT_CHARS | 100000; 1–1000000 |
| AI_CONTEXT_CHUNK_SIZE_CHARS | 1200; 1–16000 |
| AI_CONTEXT_CHUNK_OVERLAP_CHARS | 150; 0–15999, less than chunk size |
| AI_RAG_DEFAULT_TOP_K / AI_RAG_MAX_TOP_K | 5 / 10; each 1–100, default <= maximum |
| AI_RAG_MAX_CONTEXT_CHARS | 8000; 1–24000 including encoded provenance/delimiters |
| AI_MATCH_MAX_PROFILE_CHARS | 20000; 1–100000 |
| AI_MATCH_MAX_QUERY_CHARS | 4000; 1–16000 |
| AI_MATCH_DEFAULT_TOP_K / AI_MATCH_MAX_TOP_K | 5 / 20; each 1–100, default <= maximum |
| AI_EXPLANATION_MAX_INPUT_CHARS | 12000; 1–24000 combined subject/profile/display name |
| AI_EXPLANATION_MAX_OUTPUT_CHARS | 3000; 1–8000 |
| AI_ASSISTANT_MAX_INPUT_CHARS | 8000; 1–16000 |
| AI_ASSISTANT_MAX_OUTPUT_CHARS | 4000; 1–8000 |
| AI_ENGAGEMENT_MAX_INPUT_CHARS | 12000; 1–24000 |
| AI_ENGAGEMENT_MAX_RATIONALE_CHARS | 3000; 1–8000 |
| AI_MAINTENANCE_ENABLED | false |
| AI_MAINTENANCE_INTERVAL_SECONDS | 3600; 1–86400 |
| AI_PROJECTION_PURGE_AFTER_DAYS | 0 disables; 1–3650 only with maintenance enabled |
| AI_CONVERSATION_MESSAGE_MAX_CHARS | 4000; 1–8000, both USER/ASSISTANT; oversized rejected |
| AI_CONVERSATION_MAX_MESSAGES | 200; 2–1000; full conversation requires a new UUID |
| AI_CONVERSATION_HISTORY_MAX_MESSAGES | 20; 0–60, complete pairs only |
| AI_CONVERSATION_HISTORY_MAX_CHARS | 12000; 0–48000, newest complete pairs |
| AI_CONVERSATION_INPUT_MAX_CHARS | 32000; 1024–64000, system+encoded RAG+history+current USER |
| AI_CONVERSATION_DEFAULT_TTL_DAYS | 30; 1–90; caller expiry can only be shorter |
| AI_CONVERSATION_PURGE_AFTER_DAYS | 0 disables; 1–90, also requires maintenance enabled |
| AI_CONVERSATION_LOCK_TIMEOUT_SECONDS | 30; 0.05–120 finite, bounded lock acquisition |

Raw UTF-8 byte and semantic character limits both apply. Token estimates from
chunk length are approximate, not provider usage. Chunk count is capped at 4096.

## Development seed and startup

Default seed is deterministic, create-missing-only, idempotent and concurrency safe. It
preserves admin changes and creates only disabled provider/model metadata with
`secret://development/not-configured`, deliberately unsupported at execution.
It does not configure tenant execution or insert a real secret.

The optional Ollama bootstrap is the explicit exception: three opt-ins create
enabled LOCAL provider/model and the configured development tenant defaults.
Only proven bootstrap-owned rows may update URL/model/enabled; unknown ownership
fails without overwriting data. See the separate guide before enabling it.

```powershell
$env:AI_ENVIRONMENT = "Development"
$env:DevelopmentSeed__Enabled = "true" # optional
.venv\Scripts\python -m app.db.seed
.venv\Scripts\python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header
```

Liveness `/health` 200; readiness `/health/ready` 200 when PostgreSQL answers,
503 when unavailable. Neither probes an AI provider. `/api/system/info` returns
service/version/environment only. A DB outage does not prevent Production
startup with valid trust; startup recovery failure logs a safe event.

Development/Test docs: `/swagger`, `/swagger/v1/swagger.json`, 21 paths/22
operations. Production docs, OpenAPI and ReDoc return 404.

## Trust and rotation

AI verifies service tokens; it never signs tokens or owns an IAM private key.
REAL IAM SERVICE-TOKEN ISSUANCE / PROVISIONING: **NOT IMPLEMENTED / NOT VERIFIED
IN INSPECTED IAM**. Inspected IAM issues account tokens with sid/sst; those are
rejected here. External provisioning must implement the documented consumer
contract before live integration.

Set issuer/audience and approved subjects externally, plus either legacy key
pair or this ring (paths are examples):

```json
[{"kid":"key-a","public_key_path":"/keys/key-a.pem"},{"kid":"key-b","public_key_path":"/keys/key-b.pem"}]
```

Set that JSON string in `AI_IAM_TRUSTED_KEYS_JSON`. Keys: RSA PUBLIC PEM >=2048
bits, <=16 KiB each; kid 1–128 symbolic chars. Malformed/empty/duplicate ring,
private/weak/non-RSA/missing keys fail closed. Keys load once before startup.
No watcher/JWKS/download or Development bypass.

Rotation: add the new public key alongside old → deploy/restart → external
issuer uses new kid → verify new key → wait for old token expiry plus 15-second
skew → remove old key → restart. Never deploy a private signing key to AI.

JWT: RS256, typ JWT, exact issuer/audience/kid; sub=service=approved backend
subject; integer iat/nbf/exp, nbf=iat, lifetime >0 and <=300s, 15s skew;
nonzero UUID jti; no sid/sst. jti is validated identity, not a replay-cache promise.

## Provider configuration

No provider administration HTTP endpoint exists. An authorized operator provisions
AI-owned tables using database tooling/migrations appropriate to the deployment.
Caller input cannot set provider/model/URL/key/system instructions.

Persist `AiProvider`: unique code, display_name, provider_kind LOCAL/REMOTE,
adapter_type OPENAI_COMPATIBLE, approved base_url, optional secret_reference,
is_enabled. REMOTE requires HTTPS outside Test loopback. LOCAL may use trusted
internal HTTP. URLs reject userinfo/query/fragment/non-HTTP schemes. This is
trusted operational configuration, not a generic SSRF-safe URL fetch service.

Persist enabled CHAT `AiModel` linked to provider, code, display_name,
provider_model_name and optional positive context_window/max_output_tokens.
Persist one enabled `AiTenantConfiguration` per tenant with default_model_id,
optional matching default_provider_id and optional max_output_tokens. AI never
validates tenant ownership by querying another service's DB.

For credentials use `env://AI_PROVIDER_KEY`; provision the external value through
your secret manager/launcher. The reference is stored, the key is not. Unsupported/
missing/blank/control-character secret values fail safely. No plaintext cache;
the next operation resolves the current process environment value. Environment
replacement on a running process depends on deployment mechanisms/restart.

Selection requires enabled tenant/model/provider and CHAT/OPENAI_COMPATIBLE.
Effective output cap is the minimum of configured/requested non-null limits.
HTTP sends /v1/chat/completions with transient messages; whole-call/per-I/O
timeout defaults 30s, connect <=5s, response <=1 MiB, TLS verification on,
redirect/proxy inheritance off. No retry or fallback. Public Internet provider
compatibility/credentials were not verified.

## Recovery, capacity and retention

Execution claim commits RUNNING before network work; no DB transaction is held
during provider I/O. Success/failure/cancellation finalize separately. Provider
work and DB finalization are not globally atomic across a crash. Do not blindly
retry a request with a new key after uncertainty.

Every startup attempts up to 1000 stale RUNNING rows with non-null started_at
older than the UTC threshold. Concurrent SKIP LOCKED recovery sets FAILED,
completed/updated times and AI_EXECUTION_STALE_RECOVERED. Fresh/null-started/
terminal rows remain. Late completion cannot overwrite recovery. Recovery never
resends provider work. Configure threshold above queue+provider+finalization;
there is no heartbeat. PENDING is not repaired because claims are inserted RUNNING.

Provider semaphore is shared per process (default 8), queue wait default 2s.
Saturation: 503 AI_PROVIDER_CAPACITY_EXCEEDED. Permits release after success,
failure, timeout and cancellation. This is not a global/distributed or tenant
quota; cancelling a client does not guarantee the external provider stops.

Internal raw body is bounded before JSON/business work even without truthful
Content-Length. Too large: 413 AI_REQUEST_TOO_LARGE; malformed length: 400.
All internal responses use Cache-Control: no-store. Ingress slow-client/header/
connection/global limits remain infrastructure responsibilities.

Maintenance creates one sequential task only if enabled; shutdown cancels/joins
before DB disposal. Each interval recovers stale rows and optionally purges.
Purge requires positive days AND enabled maintenance; default does nothing.
Up to 100 documents and 100 candidates per batch, locked SKIP LOCKED:
updated_at older than cutoff AND inactive or expiry older than cutoff.
Chunks delete before documents; sources remain; candidates referenced by
recommendation results remain. Active/unexpired/recent rows survive. No execution,
recommendation, explanation, engagement or configuration history is erased.
No maintenance HTTP endpoint. Retention horizon needs deployment approval;
purged context cannot be guaranteed reconstructable or indefinitely deduplicated.

## Docker and Production checks

From repository root:

```powershell
docker build -t bizconnect-ai services/ai-service
docker run --rm --env-file <EXTERNAL_ENV_FILE> --mount type=bind,source=<PUBLIC_KEY_DIRECTORY>,target=/keys,readonly -p 127.0.0.1:5901:8080 bizconnect-ai
```

Use Docker-network DB hostname, not host loopback from inside container. External
env file must remain outside source/image. Mount public keys read-only and
readable by app (UID 1654). No private key or DB/vector/RabbitMQ server in image.
Verify health/readiness, docs 404, allowed/forbidden service calls, DB outage and
recovery. Final audit verified real Production HTTP with controlled local provider
and two keys; this is not a live production deployment.

## Automated verification

Use disposable PostgreSQL 18 with AI-owned role, never shared data. Tests derive
these databases from the base URL database name `ai_test`:
ai_test_migration, readiness, seed, execution, context, rag, candidates,
recommendations, explanation, assistant, engagement, auth, integration, hardening, upload,
conversations, conversation_limits, admin, budgets, budget_recovery, event_planning, event_planning_budget
(each suffix prefixed `ai_test_`). Create them owned by ai_user.
Fixtures may downgrade/rebuild these isolated schemas.

```powershell
$env:AI_ENVIRONMENT = "Test"
$env:AI_TEST_ISOLATED_DB = "true"
# AI_TEST_DB_CONNECTION=postgresql+asyncpg://ai_user:<PASSWORD>@<TEST_HOST>:5432/ai_test
.venv\Scripts\python -m pytest --collect-only -q -p no:cacheprovider
.venv\Scripts\python -m pytest -q -p no:cacheprovider --tb=short
```

Current total is25 workflows (prior23 + two Event Planning workflows),
25 passed / 0 failed / 0 skipped in82.61s. Fresh pre-change23/23 baseline passed in79.58s. No public Internet
provider required. Ephemeral RSA signing material exists only in test harnesses
or the separate ignored Development token tool; never in the AI runtime/image.

Run the regression suite separately from manual/E2E calls using the same database
role: an existing provider workflow asserts pg_stat_activity across that role,
so another database's short transaction can interfere. The final isolated run
passed all25 workflows; no assertion was relaxed.

## Troubleshooting and security

| Observation | Check / action |
| --- | --- |
| 401 AI_AUTH_REQUIRED / AI_AUTH_INVALID_TOKEN | Token header/signature/claims/kid; never paste token in logs |
| 403 AI_AUTH_CALLER_FORBIDDEN | Exact approved subject; no wildcard workaround |
| 400 AI_INVALID_HEADERS; 415 AI_JSON_REQUIRED; 422 AI_INVALID_REQUEST | One valid correlation/idempotency header, JSON, exact DTO fields |
| 404 AI_CONTEXT_NOT_FOUND | Same tenant, active unexpired matching lexical context; no fallback |
| 409 *_CONFLICT | Immutable version/content or semantic idempotency mismatch; reconcile source/key |
| 409 AI_ADVISORY_IN_PROGRESS | Bounded wait ended; no automatic provider resend |
| 413 AI_REQUEST_TOO_LARGE / *_TOO_LARGE | Raw byte/semantic limit; minimize payload |
| 502 AI_PROVIDER_REJECTED / *_INVALID_RESPONSE | Controlled category; inspect approved provider contract without logging response |
| 503 AI_PROVIDER_CAPACITY_EXCEEDED | Process gate saturated; upstream bounded backpressure |
| 503 configuration/secret/persistence errors | Trusted DB metadata, external secret/trust and readiness |
| 504 AI_PROVIDER_TIMEOUT | Network or whole-call timeout; outcome may be uncertain, no blind retry |
| FAILED AI_EXECUTION_STALE_RECOVERED | Recovery repaired old claim, never replayed provider |
| readiness 503, liveness 200 | DB dependency outage; restore DB and recheck readiness |

Never log auth headers, JWTs, DB URLs, raw context/profile/prompt/output or secrets.
Do not disable TLS/certificate checks, invent producer schemas or query sibling
databases. Context/output are untrusted; FE must render plain text safely through
the owning upstream service. Prompt boundaries are not absolute immunity.

## Current release decision

**READY FOR CURRENT IMPLEMENTED AI SERVICE SCOPE**.
**NOT VERIFIED FOR END-TO-END LIVE PRODUCTION INTEGRATION**.

External dependencies: IAM service-token issuance/provisioning, approved production
subjects, real provider endpoint/credentials, authoritative producer contracts,
routing/ingress, global provider capacity and approved retention policy. Tenant token quota is implemented. RabbitMQ,
vector/semantic search and embeddings remain unimplemented. UAT not executed.

## Document upload operations

Use [multipart contract](AI-SERVICE-INTEGRATION.md#document-upload-post-internalaicontextfiles)
and [tested PowerShell/curl examples](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#document-upload-and-grounded-rag).
Service JWT/correlation are checked before receiving upload bytes. File max10MiB
plus64KiB aggregate multipart overhead is counted from ASGI bytes even with absent
or false Content-Length. JSON max256KiB stays unchanged. The request is buffered
before Starlette parses it; file reads are capped at file limit+1, not unbounded.
One file, seven metadata fields, 4096 bytes per metadata part. The form context
closes spooled temporary files after success/failure; raw files are not retained.
This is bounded buffering, not zero-copy streaming. Set ingress body/timeout/rate
controls separately; the application cannot protect buffers in an upstream proxy.

Two parser threads per process are permitted concurrently. No unbounded executor
or durable queue. Cancellation waits for thread completion; parser CPU cannot be
forcibly terminated here. PDF decoded content has an additional cumulative50MiB
guard after decoding (pypdf also has a75000000-byte decompression guard); this is
not a process-level memory/CPU sandbox. ZIP entry/actual expansion/CRC, safe paths,
compression ratio, OOXML and DTD/macros are checked before python-docx. Never
extract archive members to caller-selected paths. No URL fetch or OCR.

TXT/PDF/DOCX text follows existing normalization, secret-content guard, SHA,
versioning, chunking, FTS and RAG budgets. `AI_DOCUMENT_TEXT_NOT_FOUND` for scanned
PDF is expected. Approved context text is persisted; raw file/body logs are not.
Image `bizconnect-ai:admin-token-dev` builds/runs app1654/8080. Current Development20paths/21operations,
Production Swagger/OpenAPI/ReDoc404. Database16/184/7 with no drift.

## Conversation operations and retention

Use [conversation API](AI-SERVICE-INTEGRATION.md#conversation-memory) and
[tested PowerShell flow](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#bounded-conversation-memory).
No conversations/messages are seeded. Owner = validated service subject + tenant +
opaque actor; caller must authenticate/authorize the actual end user upstream.
Inactive/expired conversations stop influencing responses immediately, while rows
remain until explicitly enabled retention. TTL defaults30 days/max90, not sliding.
Message storage defaults4000 chars/200 rows; exceeding ceilings fails safely,
never truncates/evicts stored turns. History defaults20 rows/12000 chars, newest
whole pairs restored chronologically; total input32000 chars. These are character
budgets, not exact token/context-window enforcement.

Same-UUID advisory lock covers ownership/replay/history/retrieval/provider/final
pair commit. Dedicated NullPool session closes on all exit paths, so locks are
not returned to an ORM connection pool. Acquisition30s default; unrelated UUIDs
do not share a global lock. Maintenance obtains the same key nonblocking and
skips an in-flight turn. No open DB transaction during provider I/O.

Conversation purge shares the existing scheduler and requires both maintenance
and positive conversation purge days. Max100 eligible parents per cycle:
updated_at < cutoff AND (inactive OR expires_at < cutoff). Delete children before
parent, retain active unexpired and recently inactive conversations. Context/
candidate purge keeps its original separate opt-in. Execution traces survive.
Default purge0 disables physical deletion; agree privacy retention explicitly.
Never log user/assistant/history or JWT. Provider success followed by DB failure
is a safe failure, no pair, no automatic provider retry. Replay same logical
request returns duplicate metadata/content=null before loading grown history.
Wrong owner404; expired/inactive/full/lock-conflict409; message/input too large413.

## AI Administration / Token Budget Operations

DIRECT SUPER_ADMIN USER AUTHORIZATION: **NOT IMPLEMENTED / NOT VERIFIED**;
SERVICE-MEDIATED AI ADMIN CONFIGURATION: **IMPLEMENTED**. IAM in this checkout is
scaffold. Provision admin subjects externally as a subset of existing exact service
allowlist; default empty and never automatically grants a Development subject in Production.
Verified RS256 -> general subject -> admin subject. Non-admin403, invalid/missingJWT401;
X-Role/X-Admin/body declarations cannot authorize. Use upstream privileged service,
not direct frontend/user token. Admin secret references stay external env://NAME.

Use [actual seven contracts](AI-SERVICE-INTEGRATION.md#ai-administration) and
[tested PowerShell](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md#ai-administration-and-token-budget).

Provider/Model Management supports full PUT and is_enabled lifecycle, no DELETE.
Models remain provider-scoped. Active tenant defaults require enabled related CHAT
provider/model; disabled preconfiguration is allowed. Raw secret input/response prohibited.
Operational changes affect the next call without rebuild/migration/restart.

Daily UTC Budget / Monthly UTC Budget use positive/null total model tokens (input+output),
not JWTs/money. Null unlimited; zero invalid. Usage query reads current period counters;
rollover creates new periods, preserving old. Lowering below used+reserved does not erase
history; next call429, higher budget permits next call. No usage reset API.

Reservation/Reconciliation: final payload includes system+RAG+history+current input.
Estimated input=ceil(content characters/4). Output min of model/tenant/application and
finite daily/monthly remaining-input. When all limits null, bounded output reservation
default4096 applies. Reservation commits before provider I/O; conversation lock first,
tenant lock second; no tenant lock or SQL transaction across network. Replay charges once.
Actual usage finalizes ACTUAL_PROVIDER_USAGE; missing/contradictory usage conservatively
charges full ESTIMATED_RESERVATION while execution actual fields stay unknown.
Real total overrun remains truthful; exact pre-call enforcement is not mathematically
exact without provider tokenization. Ranking/retrieval/upload alone consume zero.

Stale Reservation Recovery uses existing startup/maintenance, batch100, state checks
and tenant locks: actual usage -> actual finalize; known clear failure -> release;
unknown/timeout/cancel/crash -> conservative estimate. Run twice: no double charge.
No second scheduler/retry. Maintenance must remain enabled for periodic recovery;
startup recovery also runs with periodic maintenance disabled. Do not blindly release
ambiguous reservation or retry model operation after provider/DB outcome uncertainty.
Per-user/plan quotas, pricing/cost ledger and Billing entitlement integration deferred.

Previous admin/token checkpoint Ollama evidence: five successful calls used2632 total tokens, exact execution /
reservation / daily+monthly delta; reserved0. 429 had0 model calls; raised-budget retry
passed. History estimate412->455; model input494->542. TXT/PDF/DOCX RAG, AI-only restart,
cross-conversation isolation and deactivation pass. Local integration does not prove
model quality or Internet provider availability. Historical Report5 remains unchanged.

## Event Planning operations

No migration is required: measured ai_db/ai_user PostgreSQL18.6 retains16 tables,
184 columns,7 migrations; head b7d402ce18a9,18 RESTRICT internal FKs/0 external,
72 CHECK/16 UNIQUE/16 PK,51 indexes/38 unique/2 GIN. `alembic check` reports no changes.
The two new workflows cover auth/input/context/strict output and budgets/usage/replay/
provider failures/concurrency on disposable PostgreSQL and controlled HTTP providers.
No provider Internet access is required for pytest; no formatter/linter is configured.
Source compile and dependency `pip check` pass.

Build `docker build -t bizconnect-ai:event-planning-dev services/ai-service`.
Container contract remains app/UID1654/HTTP8080; no Ollama/database server is bundled.
Existing Development Docker network and external trust setup remain applicable.
Local verification URL: http://127.0.0.1:5901, Swagger `/swagger`; canonical host port
is5901 and private gRPC is5900; Gateway intentionally does not route AI. Health/readiness do not probe Ollama.

With the existing ignored Development environment/public-key files and the
AI-owned PostgreSQL/Ollama containers already on bizconnect-local, the tested
PowerShell launch is (repository root; recreates only the AI application):

```powershell
$service = Join-Path (Get-Location) 'services/ai-service'
docker build -t bizconnect-ai:event-planning-dev services/ai-service
docker rm -f bizconnect-ai-ollama-dev
docker run -d --name bizconnect-ai-ollama-dev --network bizconnect-local `
  --env-file "$service/.local/ollama-dev.env" `
  --mount "type=bind,source=$service/.local/iam/public.pem,target=/keys/public.pem,readonly" `
  -p 127.0.0.1:5901:8080 bizconnect-ai:event-planning-dev
# Development signing tool; never print the token or mount private.pem into AI.
docker run --rm --user 0 -e AI_ENVIRONMENT=Development `
  --mount "type=bind,source=$service,target=/workspace" -w /workspace `
  bizconnect-ai:event-planning-dev python scripts/dev_generate_service_jwt.py
$serviceJwt = (Get-Content -Raw "$service/.local/iam/service.jwt").Trim()
$headers = @{ Authorization = "Bearer $serviceJwt"; 'X-Correlation-Id' = 'event-planning-manual' }
# Submit the bounded JSON example in the Swagger guide using these headers.
```

The existing environment/trust prerequisites are documented in the Ollama guide;
its older image tags are historical. Use event-planning-dev for this capability.
The token tool signs a Development test identity, not a token issued by real IAM.

Planning uses the tenant's ordinary configured output limit. A small256-token cap
may truncate structured JSON and correctly yield502. The real model verification
temporarily used2048 at both model and tenant through authenticated admin PUTs,
then restored the original limits (model512, tenant256). Never loosen JWT/TLS trust.
Do not change historical model identity or clear usage counters to make a test pass.

Use the [Swagger planning flow](AI-SERVICE-SWAGGER-TEST-GUIDE.md#event-planning).
Keep the first returned proposal for review; replay has proposal=null and configuration
changes can cause an idempotency conflict. A plan is not an Event. Upstream integration,
dedicated IAM permission, subscription entitlement and real IAM service-token issuance
are not implemented/verified here. Report 5 history and Office artifacts remain unchanged.

Stabilization verified Ollama0.32.5 / qwen2.5:3b through http://ollama:11434 on
bizconnect-local: three distinct requests passed, usage932/874/935, total2741.
Each used one provider call, FINALIZED/ACTUAL_PROVIDER_USAGE, matching daily/monthly
delta and reserved0. Replay returned metadata only with no new call/charge.
The old prompt produced unsupported agenda aliases; DTO-derived `json_schema`
response_format and exact example now guide output. Local strict validation remains
unchanged; no canonicalization, retry or fallback. Rebuild before manual verification:

```powershell
docker build -t bizconnect-ai:event-planning-stability services/ai-service
```

Use this image with the existing external environment/public-key mount and Docker
network prerequisites above. Temporary output2048 was restored to model512/tenant256
after each test. Requests/proposals were not persisted. Local Development RSA signing
is not live IAM issuance, and a proposal does not guarantee an Event outcome.

## Company/Membership bootstrap

Company has an outbox table but no Company publisher. Use the explicit operator
command; no broker topology or public export endpoint was added. It reads only the
Company database and sends signed HTTP snapshots to AI, which reads only ai_db.

Prerequisites: migrated own databases, Company deployment signing key, matching
AI trust issuer/audience/kid and allowlisted `company-membership-service`. Set Company
external configuration (environment/user secrets/secret store; never commit values):

| Key | Meaning |
| --- | --- |
| ConnectionStrings__DefaultConnection | Company-owned database/role |
| AiContext__BaseUrl | AI HTTPS root URL, no path/query/credentials |
| AiContext__AllowedAuthority | Exact deployment host:port |
| AiServiceAuthentication__Issuer / Audience / KeyId | Match AI provisioned trust |
| AiServiceAuthentication__PrivateKeyPem | External RSA private PEM ≥2048 bits |

After those values are injected, from repository root:

```powershell
dotnet run --project services/company-membership-service/src/BizConnect.CompanyMembership.API --no-launch-profile -- --sync-ai-context --tenant=<TENANT_UUID> --page=1 --page-size=50 --max-pages=10
```

The command does not start an HTTP listener. `AI_SYNC_OK Sent=N NextPage=DONE`
completes that tenant; otherwise continue using returned `NextPage`. Page size1..100,
max-pages1..100, page1..100000. Run separately for each approved tenant. Partial error
exits nonzero with safe code; repeat from page1 safely. Schedule full reconciliation
at the chosen freshness interval; concurrent inserts/edits require another full pass.
No source mutation/deletion, secrets or raw snapshots are logged by the new code.

Production requires verified HTTPS. Only Development with explicit
`AiContext__AllowLocalHttp=true` allows HTTP to loopback or Docker alias `ai-service`,
still with exact AllowedAuthority and real service JWT. Never bypass certificate
validation/auth. No real IAM service-token issuance is implied by operator signing.

Verify aggregate consumption using Event Planning without caller member_segments;
count provider calls in a transient controlled observer, reconcile existing token-usage
API, require reserved0, then replay and confirm no extra call/charge. Sync/aggregate
must create no execution/accounting record. Keep returned plan for authorized human
review; AI never creates Event state. Current suite28/28; schema16/184/7, no drift.

Verified local flow: tenant A2 eligible/1 suspended, tenant B1 eligible; repeat A
kept four candidate versions. Real `qwen2.5:3b` request without member_segments:
Manufacturing-Tech Connect Summit, usage654/285/939, one call, actual-usage finalization,
reserved0 and replay no additional call. Six-service live/ready200, AI22/23 and
Company110/145 Development inventory; five Production AI documentation URLs404.
Temporary test databases, signing keys and diagnostic containers are removed after
verification; operator reruns require newly provisioned external configuration.
