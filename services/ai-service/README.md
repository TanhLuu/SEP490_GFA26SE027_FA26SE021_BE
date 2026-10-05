# BizConnect AI Service — Phase 7

Decision-support service for project FA26SE021. Phase 1 supplies the runtime and
persistence foundation; Phase 2 supplies internal provider/model execution;
Phase 3 adds AI-owned context projections, versioned ingestion, PostgreSQL
lexical retrieval and grounded execution. Phase 4 adds versioned COMPANY
projections and deterministic advisory recommendations. Phase 5 adds versioned
code-owned prompt contracts, recommendation explanation, grounded assistant and
structured advisory engagement analysis. Phase 6 exposes eight authenticated
backend-to-backend integration operations under `/internal/ai`. Phase 7 adds local
public-key rotation, stale-execution recovery, process-local provider capacity,
bounded raw request bodies and explicit opt-in projection maintenance. No generic execute
API or direct frontend business API exists. Upstream services retain user/tenant
authorization and all authoritative domain decisions.

AI output is advisory. IAM and domain services retain authority for identity,
permissions, tenant, company, membership, event, connection, invoice, payment,
notification delivery and platform audit. AI owns only `ai_db`, using `ai_user`.
No cross-service database access or external FK is allowed. External tenant IDs
are context identifiers, never authorization. Future integrations use approved
HTTP/event contracts or AI-owned projections; no teammate contract is invented.

## Stack and setup

Python 3.12, PEP 621/setuptools + pip, FastAPI, uvicorn, SQLAlchemy 2.0 async,
asyncpg, Alembic, pydantic-settings and HTTPX. Tests use pytest/pytest-asyncio.
Phase 3–5 add no dependency. Phase 6 adds `PyJWT[crypto]>=2.10,<3` for RS256
verification, verified **PyJWT 2.15.1 / cryptography 50.0.2**. No vendor SDK,
tokenizer, embedding, vector database or OAuth framework is added.

Verified: Python **3.12.15**, FastAPI **0.142.2**, uvicorn **0.54.0**, SQLAlchemy
**2.0.54**, asyncpg **0.31.0**, Alembic **1.20.0**, pydantic **2.13.5**,
pydantic-settings **2.15.0**, HTTPX **0.28.1**, pytest **9.1.1** and
pytest-asyncio **1.4.0**. Verification used Linux Docker and a disposable
virtualenv; pip was **25.0.1**. Windows Python was unavailable on PATH.
Dependencies use compatible ranges rather than a new lockfile.

From `services/ai-service`:

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -e ".[dev]"
.\.venv\Scripts\python.exe -m pip check
```

Use `.\.venv\Scripts\python.exe` for subsequent commands on Windows, or activate
`.venv` on Linux. Generated environments/cache/build metadata/logs are ignored
and excluded from Docker. `.env.example` is illustrative, not auto-loaded.

## Configuration

Supply environment variables externally; never commit a deployment credential.
The `ai_dev_password` example is an obvious local placeholder only.

| Key | Default / validation |
| --- | --- |
| `AI_ENVIRONMENT` | `Production`; `Development` / `Test` also accepted |
| `AI_LOG_LEVEL` | `INFO` |
| `ConnectionStrings__DefaultConnection` | Required for DB operations; asyncpg URL for AI-owned DB |
| `DevelopmentSeed__Enabled` | `false`; effective only in Development |
| `AI_PROVIDER_TIMEOUT_SECONDS` | `30`; 0.05–120 seconds |
| `AI_CONTEXT_MAX_DOCUMENT_CHARS` | `100000`; 1–1000000 normalized characters |
| `AI_CONTEXT_CHUNK_SIZE_CHARS` | `1200`; 1–16000 |
| `AI_CONTEXT_CHUNK_OVERLAP_CHARS` | `150`; 0–15999 and smaller than chunk size |
| `AI_RAG_DEFAULT_TOP_K` | `5`; 1–100, no greater than max top_k |
| `AI_RAG_MAX_TOP_K` | `10`; 1–100 |
| `AI_RAG_MAX_CONTEXT_CHARS` | `8000`; 1–24000 including delimiters/escaped provenance |
| `AI_MATCH_MAX_PROFILE_CHARS` | `20000`; 1–100000 normalized characters |
| `AI_MATCH_MAX_QUERY_CHARS` | `4000`; 1–16000 normalized characters |
| `AI_MATCH_DEFAULT_TOP_K` | `5`; 1–100, no greater than matching max top_k |
| `AI_MATCH_MAX_TOP_K` | `20`; 1–100 |
| `AI_EXPLANATION_MAX_INPUT_CHARS` | `12000`; 1–24000 subject + profile + display characters |
| `AI_EXPLANATION_MAX_OUTPUT_CHARS` | `3000`; 1–8000 |
| `AI_ASSISTANT_MAX_INPUT_CHARS` | `8000`; 1–16000 user-message characters |
| `AI_ASSISTANT_MAX_OUTPUT_CHARS` | `4000`; 1–8000 |
| `AI_ENGAGEMENT_MAX_INPUT_CHARS` | `12000`; 1–24000 summary characters |
| `AI_ENGAGEMENT_MAX_RATIONALE_CHARS` | `3000`; 1–8000 |
| `AI_IAM_ISSUER` | Required explicitly in Production; Development/Test default `https://localhost:5100` |
| `AI_IAM_AUDIENCE` | Required explicitly in Production; Development/Test default `bizconnect.local` |
| `AI_IAM_EXPECTED_KID` | Externally provisioned exact key identity |
| `AI_IAM_PUBLIC_KEY_PATH` | External readable RSA PUBLIC PEM; >=2048 bits, <=16 KiB; never private material |
| `AI_ALLOWED_SERVICE_SUBJECTS` | Comma-separated exact approved subjects, 1–100 symbolic characters; empty/wildcard forbidden |
| `AI_IAM_TRUSTED_KEYS_JSON` | Optional external JSON ring, 1–16 unique kid/public_key_path entries; overrides legacy pair |
| `AI_EXECUTION_STALE_AFTER_SECONDS` | `300`; 30–86400 seconds |
| `AI_PROVIDER_MAX_CONCURRENCY` | `8`; 1–128 outbound requests per application process |
| `AI_PROVIDER_QUEUE_TIMEOUT_SECONDS` | `2.0`; 0.05–30 seconds |
| `AI_INTERNAL_MAX_BODY_BYTES` | `262144`; 1024–4194304 bytes |
| `AI_MAINTENANCE_ENABLED` | `false`; no periodic task or physical purge by default |
| `AI_MAINTENANCE_INTERVAL_SECONDS` | `3600`; 1–86400 seconds |
| `AI_PROJECTION_PURGE_AFTER_DAYS` | `0` disables purge; 1–3650 days only with maintenance enabled |

Invalid cross-field configuration fails validation. Excessive chunk counts are
rejected at 4096 chunks to bound pathological overlap/size combinations.

## Migration and measured persistence

With non-superuser `ai_user` owning `ai_db` and the connection supplied:

```powershell
python -m alembic upgrade head
python -m alembic current
python -m alembic check
```

Five revisions, verified through the history chain:

1. `20261004000001_initial_ai_schema`
2. `e07321c79577_provider_execution_core`
3. `24fa3f4a7ca0_context_retrieval_foundation` — generated by Alembic
4. `f65d9bfd11ff_matching_recommendation_foundation` — generated by Alembic
5. `6822b9193ee8_advisory_ai_capabilities` — generated by Alembic, explicit prompt-pair CHECK

The first four migrations are unchanged. Phase 3 creates exactly three context
tables and adds only nullable `context_fingerprint` and `retrieved_chunk_count`
to executions, with a nonnegative count CHECK. Phase 4 adds exactly three matching/recommendation
tables without altering existing tables. Phase 5 adds exactly two advisory tables
and only nullable `prompt_key` / `prompt_version` on executions. Either both trace
fields are NULL (old executions) or both contain nonblank values. Phases 6–7 add no
table, column or migration; all five migration file hashes are preserved. Startup does not run migrations.

| Business table | Columns |
| --- | ---: |
| `ai_providers` | 10 |
| `ai_models` | 11 |
| `ai_executions` | 21 |
| `ai_tenant_configurations` | 8 |
| `ai_context_sources` | 8 |
| `ai_context_documents` | 10 |
| `ai_context_chunks` | 9 |
| `ai_match_candidates` | 13 |
| `ai_recommendation_runs` | 17 |
| `ai_recommendation_results` | 8 |
| `ai_recommendation_explanations` | 12 |
| `ai_engagement_analyses` | 16 |
| **Total** | **143 / 12 tables** |

Measured on disposable PostgreSQL **18.6**, database `ai_db`, `current_user=ai_user`
(`NOSUPERUSER`, `NOCREATEDB`): **13 internal RESTRICT FKs, 0 external FKs, 56 CHECKs,
12 UNIQUE constraints, 12 PKs, 36 indexes / 30 unique indexes / 2 GIN**.
`alembic_version` is excluded from business counts and stores one head row.
Clean migration through all five revisions, repeat upgrade and model comparison
PASS; model/schema drift **none**. UUIDs are application-generated, timestamps
are timezone-aware UTC. No full document is stored on the document row.

Context uniqueness: source `(tenant_id, source_type, external_source_id)`;
document `(source_id, external_document_id, source_version)`; chunk
`(document_id, chunk_index)`. A partial unique index allows only one active
version per source/external document. Source tenant lookup uses a B-tree;
version/chunk uniqueness indexes also support parent lookup. The stored generated
`search_vector=to_tsvector('simple'::regconfig, content)` has a GIN index.

## Development seed

Both `AI_ENVIRONMENT=Development` and `DevelopmentSeed__Enabled=true` are required.
Run explicitly with `python -m app.db.seed`, or use the enabled lifespan seed.
It creates one disabled LOCAL `OPENAI_COMPATIBLE` provider and one disabled CHAT
model with deterministic IDs and `secret://development/not-configured`.
There is no working provider endpoint or credential. Repeat/concurrent seed is
create-missing-only and preserves edited/unrelated metadata. Production opt-in
is ineffective; optional seed failure does not prevent liveness.

## Internal provider/model execution

`app/services/execution_service.py:create_execution_service(database, settings)`
returns the internal async execution service. Request fields: tenant, capability,
role/content messages, correlation ID, optional idempotency key and output limit.
Caller provider/model/URL/credential/header overrides are rejected. Selection is
enabled tenant configuration → enabled CHAT model → enabled provider; inconsistent
provider identity fails closed. Effective output limit is the smallest supplied
administrative/request limit. No fallback, retry or load balancing is implemented.

`ProviderTransport` (`app/providers/base.py`) hides HTTPX from orchestration.
The only protocol is `OPENAI_COMPATIBLE`, not a vendor commitment. The trusted DB
base URL is the root/prefix before `/v1/chat/completions`; transport uses persisted
provider model name. REMOTE requires HTTPS outside Test; Test HTTP is loopback
only. LOCAL supports HTTP/HTTPS. Userinfo/query/fragment/invalid URLs are rejected.
TLS verification is enabled; redirects and environment-proxy inheritance disabled.
Whole-call and I/O timeouts are bounded; response body is capped at 1 MiB.

Only validated `env://VARIABLE_NAME` references resolve, freshly on every call.
Missing/invalid/unresolved reference fails closed. No reference means no
Authorization header. Plaintext credentials remain transient masked values,
never DB metadata/log output; there is no secret-store adapter or key cache.
HTTPX/HTTPCore protocol DEBUG logs are suppressed, including response headers.

Transaction A commits a RUNNING claim; the provider operation holds no DB
transaction; transaction B records SUCCEEDED/FAILED and nullable usage metadata.
Cancellation best-effort records CANCELLED and propagates. Provider content is
returned in memory only. Missing usage stays null; malformed response/usage,
rejection, timeout and connection errors map to stable safe error codes.

The partial unique execution index scopes keys by tenant/capability. SHA-256 of
canonical semantic request/routing input excludes credentials, secret references,
DB URL and correlation ID. Same key/fingerprint returns existing metadata with
`duplicate=true`, no content replay and no second provider call. Different
fingerprint conflicts. Running/failed/cancelled claims also deduplicate.
Phase 7 repairs stale RUNNING metadata without provider replay; provider/DB
atomicity remains unresolved. Never silently retry an operation after uncertain
finalization. Phase 2 downgrade to
the old narrower key uniqueness can fail with newer cross-capability data; it
never deletes business data to force rollback.

## AI-owned context ingestion and retention

Models: `app/models/context.py`. Internal application port:
`ContextIngestionService` in `app/services/context_ingestion.py`.
Input: tenant, symbolic source type, external source/document IDs, opaque source
version, optional title, bounded content and optional timezone-aware expiry.
No database URL, source URL, SQL or authorization token is accepted.

These records are derived snapshots, not authoritative source-domain state.
Only approved/minimized retrieval-relevant text should be supplied. Do not ingest
passwords, keys, JWTs, authorization headers, source-object dumps or DB exports.
A narrow guard rejects obvious credential/private-key/token/header patterns;
it is **not a complete DLP system**. Integration-side content approval remains
unresolved until the external contracts are established.

Normalize CRLF/CR to LF, trim outer whitespace, reject blank/NUL text and enforce
normalized size. No rewriting/translation/summarization occurs. Document and
chunk hashes are SHA-256 over normalized document/exact chunk UTF-8 bytes.
Character chunks prefer nearby whitespace and preserve configured overlap;
long single words still stay bounded. `ceil(character_count / 4)` is only an
approximate deterministic token estimate, not provider token usage.

Ingestion locks the tenant-owned source and commits source/document/chunks
atomically. Same source/document/version and hash returns the existing projection;
different content conflicts as `AI_CONTEXT_VERSION_CONFLICT`. Title/expiry are
not overwritten on replay. An unseen version creates new rows and deactivates
previous active versions. Versions are opaque: latest accepted unseen version
wins, not lexical/numeric version comparison. Replaying an older version never
reactivates it; an inactive source is not implicitly reactivated by ingestion.

`deactivate_source(tenant_id, source_type, external_source_id)` is tenant-scoped.
Inactive sources/documents, expired documents and superseded versions are excluded
from retrieval. Historical rows/chunk text remain unless explicit Phase 7
retention purge is enabled; expiry alone is eligibility, not immediate erasure.
No external domain state is mutated. Phase 6 adds service-authenticated HTTP
ingestion/deactivation adapters without changing these projection semantics.

## PostgreSQL lexical retrieval and grounded execution

`ContextRetriever` in `app/services/context_retriever.py` returns normalized
`ContextHit` DTOs, not ORM objects. `PostgresContextRetriever` in
`app/services/postgres_context_retriever.py` performs matching/ranking in PostgreSQL:
`plainto_tsquery('simple', query)`, indexed TSVECTOR `@@`, `ts_rank_cd` descending,
then document ID/chunk index for deterministic ties. Tenant, query, categories
and limit are parameterized. No load-all/Python substring search is used.

Every production retrieval joins chunk → document → source and filters the
requested tenant, active source, active document and NULL/future expiry.
Optional symbolic source categories narrow results; no global/cross-tenant
fallback. `simple` is a multilingual lexical baseline, not stemming/semantic
similarity. No embeddings, pgvector or vector database is implemented.

`create_grounded_execution_service` in `app/services/grounded_execution.py`
composes retrieval with the existing execution service; it does not duplicate
provider HTTP logic. A grounded request adds retrieval query/top_k/source types.
Context is always required: no eligible or fitting chunk → `AI_CONTEXT_NOT_FOUND`
before any provider call. Plain Phase 2 internal execution remains available.

The trusted grounding instruction is a system message. Ranked reference items
are separate user-role JSON data in `[CONTEXT n]` / `[END CONTEXT n]` blocks.
JSON escapes quotes/newlines; delimiter characters are escaped inside data so
retrieved text cannot fabricate a closing block. Source provenance is included,
without exposing internal IDs in the prompt. This is structural untrusted-data
separation, **not a claim of complete prompt-injection defense**; deeper security
Phase 7 supplies raw body/capacity/recovery bounds; these do not prove complete
prompt-injection immunity or remove upstream content approval responsibilities.

Select a rank-order prefix of complete chunks within max context characters,
counting encoded provenance/delimiters. No oversized chunk is silently truncated.
SHA-256 of actual selected chunk IDs/content hashes/source versions/rank order
becomes `context_fingerprint`; selected count becomes `retrieved_chunk_count`.
Grounded request fingerprint also includes normalized query/options and context
fingerprint. Same context/request/key deduplicates; changed context version with
the same key produces `AI_IDEMPOTENCY_CONFLICT` without another provider call.
Executions never retain raw/augmented messages, context text or provider response.
Only bounded projection chunks retain the approved context text.

Safe context errors: `AI_CONTEXT_INVALID_INPUT`, `AI_CONTEXT_DOCUMENT_TOO_LARGE`,
`AI_CONTEXT_VERSION_CONFLICT`, `AI_CONTEXT_NOT_FOUND`,
`AI_CONTEXT_PERSISTENCE_UNAVAILABLE`. Raw database/provider failures are suppressed.
Configuration errors use sanitized pydantic validation; Phase 2 codes are unchanged.

## Candidate projections and deterministic recommendations

Models: `app/models/matching.py`; DTOs: `app/schemas/matching.py`. Internal ports:
`CandidateProjectionService` (`candidate_projection.py`), `MatchingService`
(`matching_service.py`) and `RecommendationService` (`recommendation_service.py`)
under `app/services/`. Phase 6 exposes authenticated internal recommendation and
candidate ingestion/deactivation adapters; no Company-service client exists.
Candidate type is exactly COMPANY; external matching subjects are NEED/OPPORTUNITY.
These projections/results are advisory, not authoritative Company or subject state.

Candidate input: tenant, COMPANY, external candidate ID, opaque source version,
optional display name, bounded profile and timezone-aware expiry. Only approved
matching text is stored, never entire Company objects, payment records, credentials
or arbitrary JSON dumps. Reuse Phase 3 normalization and obvious-secret rejection
(not complete DLP): CRLF/CR to LF, outer trim, reject blank/NUL/oversized text;
SHA-256 hashes normalized UTF-8 profile. No rewriting/summarization/translation.

Version UNIQUE: tenant/type/external ID/source version. Same version/hash replays
existing projection without metadata overwrite; different profile conflicts with
`AI_MATCH_CANDIDATE_VERSION_CONFLICT`. An unseen version deactivates older active
versions atomically and retains history. Versions are opaque; latest accepted
unseen version wins. Replaying old versions never reactivates them. Transaction-
scoped advisory identity locks serialize ingestion even before any row exists;
partial UNIQUE on tenant/type/external ID WHERE is_active is the DB guard.
Tenant-scoped `deactivate_candidate` affects future matching. Inactive/expired
profiles remain stored and are excluded unless eligible for explicit Phase 7
purge; recommendation-referenced snapshots are always preserved.

Stored/generated TSVECTOR uses `simple`, with a GIN index. Parameterized
`plainto_tsquery` + `@@` + `ts_rank_cd` run in PostgreSQL. Every ranking filters
tenant, COMPANY, active and NULL/future expiry. Only positive scores qualify.
Order: score DESC, external candidate ID ASC, source version ASC, candidate ID ASC;
top_k applies after eligibility/scoring. No global fallback, load-all/Python
ranking, embeddings, vector DB, external search engine, provider call or LLM rank.
Score kind LEXICAL_FTS and reason LEXICAL_MATCH are lexical ranking metadata,
never probability/confidence/compatibility percentage. No natural-language AI
explanation is generated in Phase 4; no external domain state is modified.

Recommendation input: tenant, NEED/OPPORTUNITY, external subject ID/version,
transient query, optional idempotency key/top_k. Validate/normalize before DB work.
Request fingerprint: SHA-256 of canonical semantic fields, effective top_k and
COMPANY. Selected-set fingerprint: ordered candidate IDs/external IDs, versions,
profile hashes, ranks and exact float hexadecimal score representation. Neither
includes timestamps/DB password/provider secrets. Runs store only query SHA-256,
fingerprints and metadata; results store run/candidate IDs, rank/score/kind/reason.
No raw query or profile is duplicated in either table. Response includes safe
run/tenant/subject identity, duplicate/count/status and candidate identity/version/
display/rank/score/kind/reason DTOs, without profile body.

One bounded transaction ranks an eligible statement snapshot, claims RUNNING,
saves selected results, marks SUCCEEDED and commits. Partial UNIQUE on tenant/
subject type/external subject/idempotency key WHERE key IS NOT NULL arbitrates
concurrent requests. Same request AND selected set returns the persisted run and
results as duplicate; changed request OR selected set conflicts with
`AI_RECOMMENDATION_IDEMPOTENCY_CONFLICT`, never silently replays stale results.
Six synchronized real transactions proved one winner and five duplicate results.
Replay lookup scopes both run and candidate tenant. Rank and candidate are each
UNIQUE within a run; FKs RESTRICT; ranks >=1 and scores finite/nonnegative.

Zero match: SUCCEEDED, candidate_count 0, empty results. Unkeyed requests create
new runs. Schema statuses RUNNING/SUCCEEDED/FAILED are supported; this local atomic
workflow rolls back DB failure rather than separately persisting FAILED/partial
runs. An induced result constraint failure proved no partial run/result remained.
Raw SQL exceptions are suppressed as `AI_MATCH_PERSISTENCE_UNAVAILABLE`. Other
safe errors: `AI_MATCH_INVALID_INPUT`, `AI_MATCH_CANDIDATE_TOO_LARGE`,
`AI_MATCH_CANDIDATE_VERSION_CONFLICT`. Configuration uses sanitized pydantic
validation. Query/profile logging is absent, including DEBUG marker scans.

## Internal Phase 5 advisory capabilities

`app/prompts/registry.py` contains immutable `PromptContract` values in a read-only
registry: `recommendation.explanation`, `assistant.grounded`, `engagement.analysis`,
all **v1**. Material instruction changes after this baseline require a version
increment. Capability request schemas (`app/schemas/advisory.py`) forbid extra
fields, including caller system prompts, prompt key/version, model/provider/URL
or credential overrides. Internal code selects the contract; no prompt admin API.

`app/services/output_validation.py` validates provider content **before SUCCEEDED**.
Plain text must be nonblank, normalized, bounded, without NUL or HTML tags;
it remains untrusted text, never safe HTML. Engagement uses bounded `json.loads`
with duplicate-key rejection, exactly `engagement_level` and `rationale`, allowed
labels **LOW/MEDIUM/HIGH/UNKNOWN**, and a nonblank bounded plain-text rationale.
Arrays, malformed JSON, extra members, unsupported labels and invalid rationale
fail safely. No eval/exec, numeric confidence or probability semantics.

Execution claims commit before provider IO. Validation is in memory; transaction
B finalizes execution and inserts the approved explanation/analysis together.
Invalid content produces FAILED with `AI_EXPLANATION_INVALID_RESPONSE`,
`AI_ASSISTANT_INVALID_RESPONSE` or `AI_ENGAGEMENT_INVALID_RESPONSE`, with no derived
row. A result insert failure rolls back SUCCEEDED/result together and attempts a
safe FAILED finalization with `AI_ADVISORY_PERSISTENCE_UNAVAILABLE`. Existing plain
and grounded callers keep their behavior and may leave prompt trace NULL.

`create_recommendation_explanation_service(database, settings).explain(request)`
accepts tenant, run/result IDs, transient subject text, correlation ID and optional
key. It joins run/result/candidate with tenant ownership, requires a SUCCEEDED run,
normalizes subject exactly as Phase 4 matching and verifies SHA against
`query_sha256`; mismatch fails before provider IO. Persisted rank/score/kind/reason
and candidate version/profile are reference data. Instructions forbid re-ranking,
re-scoring and unsupported facts; the service never updates recommendation state.
The input hash includes identities, query/profile hash, candidate version/display,
rank, exact hexadecimal score, kind/reason and prompt key/version. Only approved
normalized explanation, SHA, input fingerprint, execution/prompt/relationship IDs,
key and UTC creation metadata are persisted. No subject/profile duplicate or raw
provider envelope. DB text ceiling is 8000; application default is 3000.

`create_grounded_assistant_service(database, settings).answer(request)` accepts
tenant, user message, retrieval query/options, correlation/key; it composes the
existing GroundedExecutionService. Eligible tenant context is mandatory; no
context yields `AI_CONTEXT_NOT_FOUND` without a provider call. The trusted prompt
requires evidence or an insufficient-information answer and forbids authorization
or business actions. Existing context fingerprint/chunk metadata and prompt v1
are recorded; user message and answer remain in memory. No conversation/session/
history table. Duplicate returns existing execution metadata with **content=NULL**;
it cannot replay an answer intentionally not retained. Changed context conflicts.

`create_engagement_analysis_service(database, settings).analyze(request)` accepts
tenant, symbolic subject type/external ID/version, transient interaction summary,
retrieval query/options, correlation/key. Summary normalization uses LF/trim with
blank/NUL/size/obvious-secret rejection. It reuses grounded preparation/execution;
context is tenant-scoped and required. The input fingerprint includes subject
identity/version, summary SHA, retrieval options, actual context hash and prompt
key/version. Persisted metadata contains approved label/rationale/SHA, fingerprints,
chunk count, execution/prompt IDs and UTC time; no summary or raw response envelope.
Labels are advisory derivatives, never Connection/Meeting/Outcome/Membership state.

Explanation partial UNIQUE: `(tenant_id, recommendation_result_id, idempotency_key)`.
Engagement partial UNIQUE: `(tenant_id, subject_type, external_subject_id, idempotency_key)`.
Both apply when key is non-NULL and have UNIQUE execution ID plus RESTRICT internal
FKs. Scoped execution claim keys prevent concurrent duplicate provider calls.
Same input/context returns the persisted approved result; changed fingerprint
fails with `AI_EXPLANATION_IDEMPOTENCY_CONFLICT` or `AI_ENGAGEMENT_IDEMPOTENCY_CONFLICT`.
Concurrent losers poll using bounded, short fresh reads without holding a DB
transaction across a wait/provider call. Unfinished claims return
`AI_ADVISORY_IN_PROGRESS` after the bounded wait, never automatically resend.
Phase 7 repairs stale RUNNING executions; it does not replay provider work.

Subject/profile/user/interaction inputs use JSON-escaped data blocks; context uses
the existing CONTEXT blocks. Delimiter characters are escaped so data cannot close
or forge sections. No untrusted input enters the system instruction. This is a
structural boundary, **not complete prompt-injection immunity**. Frontend output
rendering/sanitization is separate. Production capabilities have no content logs.

## Phase 6 service trust and HTTP integration

### Verified repository evidence and adopted contract

READ ONLY inspection of `origin/feature/implementation_IAMService` at
`2c55962d12a2f4dfd9622aa3c3687e7244e53619` found `JwtTokens.cs`,
`BearerAuthentication.cs`, Development settings and README JWT documentation:
RS256, expected kid, issuer `https://localhost:5100`, audience `bizconnect.local`,
account `sub`, `sid`/`sst`, access lifetime 15 minutes and clock skew 30 seconds.
**This IAM revision does not issue backend-service JWTs.** Its account token
cannot authenticate an AI integration call.

After this gap was reported, the user authorized a reasonable implementation.
AI adopts the existing Billing service verifier's identity/time pattern from
`JwtBillingServiceIdentityVerifier.cs`: `sub` equals explicit `service`, numeric
iat/nbf/exp, nbf=iat, lifetime <=300 seconds, nonempty UUID jti, 15-second skew.
Company's Billing credentials/client were inspected read-only; Notification uses
dedicated service keys rather than proving an IAM service-token issuer.
These are source patterns, **not proof of deployed IAM service-token issuance**.
AI's accepted contract is implemented/tested; real issuance, approved subjects,
public trust material and external provisioning remain operational dependencies.
An externally configured issuer must mint this contract before live integration.
No sibling service was changed and AI never possesses a signing key.

Verifier: `app/auth/service_jwt.py`. Signature algorithm is hard-pinned RS256;
header cannot select HS256/none. Exact kid/typ=JWT, issuer, single audience,
required sub/service/iat/nbf/exp/jti, expiration and not-before are verified.
`sub==service` must exactly match the configured allowlist. Account claims sid/sst
are rejected even if an account subject was mistakenly allowlisted. No substring
or wildcard matching, no request-supplied key/path, no JWKS/key-fetch network call.
Configured public key is loaded once before startup; Production fails closed with
`AI_AUTH_CONFIGURATION_INVALID` if trust/key/allowlist is missing or invalid.
Development/Test without trust can expose health/docs but business calls fail
closed (missing token 401; supplied token with absent trust 503). There is no bypass.
Phase 7 supports overlapping local public keys selected by exact kid, with
configuration update plus controlled restart for rotation. Legacy single-key
configuration remains supported. Private key PEM configuration is rejected.

Middleware verifies every `/internal/ai/**` call before JSON parsing/business
work; router dependency documents and reuses that verified identity. Tokens and
claims are neither logged nor forwarded to the AI provider. Provider Authorization
continues using its separate transient `env://` secret. Health requires no IAM
network availability; PostgreSQL remains the readiness dependency.

### Integration operations

All accept `application/json`, a valid service Bearer token, required
`X-Correlation-Id` and optional `Idempotency-Key`. Header values use existing
execution-safe syntax `[A-Za-z0-9._:-]`, 1–128 characters; duplicate headers,
CR/LF, blank or oversized values are rejected. Correlation is echoed in response
headers/safe errors and passed into execution capabilities. Headers, not body,
carry correlation/key. Context/candidate versions remain their replay mechanism;
no redundant key columns or correlation schema are introduced.

| Method / route | JSON fields / application mapping |
| --- | --- |
| PUT `/internal/ai/context/documents` | tenant_id, source_type, external_source_id, external_document_id, source_version, content; optional title/expires_at → ContextIngestionService |
| POST `/internal/ai/context/sources/deactivate` | tenant_id, source_type, external_source_id → tenant-scoped deactivate_source |
| PUT `/internal/ai/match-candidates` | tenant_id, external_candidate_id, source_version, profile_text; optional display_name/expires_at → CandidateProjectionService; COMPANY set internally |
| POST `/internal/ai/match-candidates/deactivate` | tenant_id, external_candidate_id → tenant-scoped COMPANY deactivation |
| POST `/internal/ai/recommendations` | tenant_id, subject_type NEED/OPPORTUNITY, external_subject_id, subject_version, query_text; optional top_k → RecommendationService |
| POST `/internal/ai/recommendations/explain` | tenant_id, recommendation_run_id, recommendation_result_id, subject_text → RecommendationExplanationService |
| POST `/internal/ai/assistant/answer` | tenant_id, user_message, retrieval_query; optional top_k/source_types → GroundedAssistantService |
| POST `/internal/ai/engagement/analyze` | tenant_id, subject_type, external_subject_id, subject_version, interaction_summary, retrieval_query; optional top_k/source_types → EngagementAnalysisService |

Transport DTOs forbid additional fields, caller score/rank/prompt/model/provider/
secret/status/activation overrides, source URLs, SQL and file uploads. Projection
responses contain identity/version/hash/replay metadata, not raw content/profile.
Candidate result reports actual is_active, including old inactive-version replay.
Recommendation items now include their AI-owned `recommendation_result_id`, so
callers can request an explanation without querying a database. This identity is
per-run response metadata and does not alter ranking-value equality or persistence.
Explanation returns normalized output/IDs/prompt trace. Assistant returns execution
metadata/prompt trace/chunk count plus transient content; duplicate content stays
NULL. Engagement returns approved label/rationale and safe subject/prompt metadata.
Deactivation responses are idempotent `{is_active:false}`; history is preserved.

AI verifies **backend service identity**, not end-user authority. The caller must
authenticate/authorize its user and determine the permitted tenant before calling
AI. The allowlist does not grant end users tenant rights; AI-owned queries still
scope resource ownership by supplied tenant. There is no user role graph, browser
login flow, generic `/internal/ai/execute`, CORS bypass or authority mutation.

Safe error envelope: `{code, message, correlation_id}`. Invalid correlation becomes
NULL; no validation input, SQL/provider exception, token, key path or stack leaks.
400 input/header/domain validation; 401 missing/invalid token; 403 valid forbidden
caller; 404 missing eligible context; 409 version/idempotency conflict/in-progress;
413 configured document/profile size; 415 non-JSON; 422 schema/malformed JSON;
502 provider rejection/invalid output; 503 unconfigured/dependency unavailable;
504 provider timeout. Existing bounded inputs/outputs/top_k/timeouts remain enforced.
Distributed rate limiting remains external infrastructure; the Phase 7 gate is
process-local provider concurrency control, not a cluster or tenant billing quota.

### Event discovery

Inspected current `contracts/events/README.md`, CompanyMembership remote contracts/
producer code, B2BNetworking and CommunityEvent scaffold event directories, and
PlatformTenant remote billing contracts. Platform defines
`platform.v1.PlatformSubscriptionInvoiceRequested` and
`billing.v1.PlatformSubscriptionPaymentVerified` for financial lifecycle integration;
these are not authoritative AI projection source contracts. No stable AI source
schema with producer ownership, exchange/routing key, event identity/version and
projection semantics was found for the relevant services in the inspected refs.
**EVENT-BASED SOURCE INGESTION DEFERRED — PRODUCER CONTRACT NOT YET AUTHORITATIVE.**
No RabbitMQ consumer/inbox/migration or event schema is invented. Authenticated HTTP
ingestion is the supported Phase 6 contract; teammate services remain read-only.

## Phase 7 operational hardening

Trust rotation (`app/auth/service_jwt.py`): externally supply, for example,
`AI_IAM_TRUSTED_KEYS_JSON=[{"kid":"key-a","public_key_path":"/keys/key-a.pem"},{"kid":"key-b","public_key_path":"/keys/key-b.pem"}]`.
Files must contain RSA public PEM, >=2048 bits and <=16 KiB each. A configured ring
completely overrides the legacy kid/path pair; absent ring falls back to that pair.
Empty/malformed ring, duplicate/blank/wildcard kid, extra fields, missing/unreadable
or non-RSA/private/weak key fail configuration. Keys load once before startup.
Deploy overlapping old/new public keys, restart, rotate the external issuer, wait
for old-token lifetime/skew to pass, then remove the old key and restart. Both
trusted kids verify during overlap; unknown kid or mismatched signature returns
401. No JWKS fetch, watcher or signing key exists in AI. IAM issuance remains
NOT IMPLEMENTED / NOT VERIFIED IN INSPECTED IAM.

Recovery (`app/services/execution_recovery.py`) attempts one bounded batch at every
startup, independent of maintenance enablement. A row is stale only if RUNNING
and non-null started_at is older than the UTC threshold. Up to 1000 locked rows
per invocation become FAILED with completed_at/updated_at and
`AI_EXECUTION_STALE_RECOVERED`. Fresh RUNNING, null-started RUNNING and terminal
statuses stay untouched. SKIP LOCKED and guarded UPDATE make concurrent/repeated
recovery safe. Late completion cannot overwrite a recovered execution or write
an advisory success row. There is no provider replay or automatic reuse of the
old key; an owning caller may deliberately issue a new idempotency key. PENDING
is not recovered: this implementation commits its claim directly as RUNNING.
Startup DB failure logs only a safe event and preserves liveness; later direct
operational recovery or enabled maintenance can repair rows after DB recovery.
Choose the stale threshold above expected queue+provider+finalization time to
avoid classifying slow live work as stale; no cross-replica heartbeat is claimed.

Capacity (`app/providers/capacity.py`) uses a shared asyncio bounded semaphore per
application process, immediately around outbound provider I/O. Default maximum
8 and queue timeout 2 seconds; timeout returns `AI_PROVIDER_CAPACITY_EXCEEDED`
(HTTP 503). JWT validation, retrieval and unrelated DB operations do not hold a
permit. Success, failure, timeout and cancellation release it in finally. This
is not distributed rate limiting, tenant quota or a circuit breaker. Cancelling
an HTTP request cannot guarantee that a remote provider stops processing it.
No provider retry/fallback is added and provider/DB atomicity remains unresolved.

Body protection (`app/api/middleware.py`) applies only to `/internal/ai/**`.
Oversized Content-Length is rejected immediately; actual streamed bytes are
counted even without/with false Content-Length. Reading stops at the ceiling;
only a bounded body is replayed for authentication/JSON parsing. Default 256 KiB
returns safe 413 `AI_REQUEST_TOO_LARGE`, no body echo/log/mutation/provider call.
Both raw UTF-8 byte limits and existing semantic character limits apply; Unicode
content can reach the raw ceiling first. Ingress timeout/connection limits still
belong to deployment infrastructure. Internal success/error responses use
`Cache-Control: no-store`; container uvicorn disables access and Server headers.

Maintenance (`app/services/maintenance.py`) creates one sequential asyncio loop
only when `AI_MAINTENANCE_ENABLED=true`; default interval 3600 seconds. Shutdown
cancels/joins it before closing the DB. Failures log a safe event and a later cycle
can try maintenance again; this does not retry an AI provider operation.
Physical purge additionally requires positive `AI_PROJECTION_PURGE_AFTER_DAYS`;
zero disables it, including direct service invocation. Each transactional batch
locks up to 100 documents and 100 candidates with SKIP LOCKED. Updated_at must be
older than the cutoff AND the row must be inactive or have expiry older than the
cutoff. Recent edits and active/unexpired rows survive. Delete context chunks
before documents, retain source metadata, and delete candidates only if no
recommendation result references them. RESTRICT FKs remain intact. Maintenance
may cover AI-owned tenants globally but never deletes unrelated current rows.
Execution/recommendation/explanation/engagement/configuration history is never
purged. No maintenance HTTP endpoint exists.

After purge, historical executions retain fingerprints/counts, not guaranteed
reconstructable old context text. Physically purged projection versions also no
longer provide indefinite replay deduplication; upstream integrations must honor
their retention horizon. Purging projections never changes authoritative source
records. Explicit operational retention approval/provisioning is still needed;
the default does not impose an invented business retention period.

## Runtime, tests and Docker verification

```powershell
# 18080 is a temporary example, not a canonical public port.
$env:AI_ENVIRONMENT = "Development"
python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 18080 --no-access-log
```

Canonical public port **UNRESOLVED**; gateway **NOT ROUTED YET**. Shared Compose
and gateway files are unchanged. Public GET routes remain `/health`,
`/health/ready`, `/api/system/info`. Development/Test `/swagger` and
`/swagger/v1/swagger.json` expose **11 paths / 11 operations**, including the eight internal service operations. Production docs,
OpenAPI and ReDoc return 404. System info contains only service/version/environment.

Actual Phase 7 temporary verification ports: Development **55994**, Production
Docker smoke **55805** (then **62432** after outage restart). Development health/ready/info/Swagger/OpenAPI return 200;
Production health/ready/info return 200 and all docs endpoints return 404.
Stopping only disposable PostgreSQL gives health 200/readiness 503 in both
environments; Production also starts while DB is unavailable and later recovers
readiness 200. SMTP/LLM/RabbitMQ are not readiness
dependencies. These ephemeral ports are historical verification evidence, not
deployment configuration; the test resources were removed after verification.

For tests, create disposable DBs owned by non-superuser `ai_user`:
`ai_test_migration`, `ai_test_readiness`, `ai_test_seed`, `ai_test_execution`,
`ai_test_context`, `ai_test_rag`, `ai_test_candidates`, `ai_test_recommendations`,
`ai_test_explanation`, `ai_test_assistant`, `ai_test_engagement`, `ai_test_auth`,
`ai_test_integration`. Set `AI_TEST_ISOLATED_DB=true` and an externally
supplied `AI_TEST_DB_CONNECTION` ending in `/ai_test` (base name only, never
queried). Workflows can downgrade their isolated DBs; do not use shared data.

```powershell
python -m pytest --collect-only -q -p no:cacheprovider
python -m pytest -q -p no:cacheprovider
```

Phase 5 historical result: **13/13 PASS**, 65.05s. Phase 1–5 regression before the
local checkpoint passed **13/13**, 54.90s; dependency/import/static/scans also passed.
Historical Phase 6 result: **15 discovered / 15 passed / 0 failed / 0 skipped**, **78.19s**,
using `python -m pytest -q -p no:cacheprovider --tb=short` against isolated real
PostgreSQL and controlled HTTP providers. The fresh Phase 6 pre-checkpoint
regression passed **15/15**, **74.11s**, with dependency/import/static/scans,
clean/repeated migration/drift and Docker Production smoke PASS. Phase 6 adds
exactly two broad workflows; existing assertions remain (OpenAPI
inventory and configured Production bootstrap are updated for the new boundary).
The final total stays below the 16-test maximum. `pip check`, import/AST checks,
clean/repeated migration, `alembic check` and `git diff --check` pass. All five
migration hashes match the pre-checkpoint baseline. Production source scan found
no sibling DB connection, eval/exec, private PEM, token logging or TLS bypass;
test-only secret/key generation and illustrative placeholders are intentional.

Current authoritative Phase 7 result: **16 discovered / 16 passed / 0 failed /
0 skipped**, **89.64s**, command `python -m pytest -q -p no:cacheprovider --tb=short`.
Exactly one discovered workflow is added; the existing auth workflow now verifies
two-key overlap, retirement after reload, unknown/mismatched kid, duplicate/private/
weak/missing key rejection and legacy precedence. Runtime observed maximum outbound
provider concurrency is 2; saturation returns 503, failure/timeout/cancellation
return capacity. Streamed requests without/with false Content-Length reject at
413 without mutation/provider calls. Recovery is concurrent/idempotent and never
replays; fresh/terminal/null-started rows stay unchanged. Concurrent purge deletes
2 eligible documents and their 2 chunks, plus 1 unreferenced inactive candidate;
current rows in two tenants, source metadata, referenced candidates and all
execution/advisory/recommendation history survive. Second recovery/purge changes
zero eligible previously processed rows. Enabled periodic recovery and clean
cancellation/join, disabled defaults and DB outage startup are verified.

| Test | Coverage |
| --- | --- |
| `test_service_safety_workflow` | Safe metadata/config/logging, minimal OpenAPI, Production closure |
| `test_readiness_workflow` | PostgreSQL available/failure/recovery |
| `test_persistence_migration_workflow` | Five revisions, preserved historical inventories, clean/repeat upgrade, catalog/GIN/drift, new pair/partial constraints |
| `test_development_seed_workflow` | Opt-in, idempotency, concurrency, non-destructive edits |
| `test_provider_selection_and_secret_policy_workflow` | Model/URL/secret policy, no override, fingerprints |
| `test_provider_execution_idempotency_and_failure_workflow` | Real loopback HTTP + PG, success/failures/concurrency/cancellation, transient secrets |
| `test_context_ingestion_version_and_retention_workflow` | Normalization/chunks/hashes, concurrent replay/version conflict, tenant/expiry/deactivation |
| `test_context_retrieval_and_grounded_execution_workflow` | PG ranking/GIN/isolation/limits, actual grounded HTTP request, changed-context conflict, no raw execution retention/logging |
| `test_candidate_projection_versioning_and_tenant_matching_workflow` | Version/hash/concurrency, lifecycle/tenant filters, positive FTS/ties, GIN plan, limits |
| `test_recommendation_ranking_idempotency_and_concurrency_workflow` | NEED/OPPORTUNITY, replay/conflicts, six transactions/one winner, atomic rollback, empty results, no raw query/profile logs or provider calls |
| `test_recommendation_explanation_preserves_ranking_and_idempotency_workflow` | Ownership/subject SHA, exact ranking preservation, escaped data, trace/output SHA, replay/conflict/concurrency/call counts, invalid output FAILED, atomic DB rejection |
| `test_grounded_assistant_context_boundary_and_idempotency_workflow` | Immutable prompt/no overrides, tenant data boundary, transient answer/message, replay/context conflict/no-context/call counts, invalid input/output |
| `test_engagement_analysis_structured_output_and_tenant_safety_workflow` | All four labels, strict JSON/shape/rationale rejection, trace/context, tenant isolation, replay/version/input/context conflict, concurrency, transient summary/raw envelope |
| `test_service_authentication_and_internal_api_contract_workflow` | Real ephemeral RS256, all eight route guards, signature/issuer/audience/kid/time/identity failures, HMAC confusion, allowlist, startup/key failure, headers/JSON/error safety, zero unauthorized mutation/provider calls |
| `test_authenticated_projection_and_ai_capability_integration_workflow` | Real PG+FastAPI+controlled HTTP provider, all eight operations, tenant filters/deactivation, replay/conflict/call counts, ranking preservation, correlation, safe provider errors, no token forwarding/log leaks |
| `test_security_reliability_and_maintenance_hardening_workflow` | Stale/concurrent/startup/periodic recovery and late completion, shared capacity/queue/failure/cancel, streamed body ceiling, FK-safe concurrent purge across tenants, disabled defaults and clean lifecycle/outage |

Normal tests use controlled loopback HTTP, not paid/public AI endpoints. Real
external provider connectivity/output quality remain **NOT VERIFIED**.

```powershell
docker build -t bizconnect-ai:local .
# First provision the five trust variables above and a public PEM externally.
# AI_IAM_PUBLIC_KEY_PATH must refer to the mounted container path.
docker run --rm -p 127.0.0.1:18080:8080 -v "${env:AI_PUBLIC_KEY_DIRECTORY}:/keys:ro" -e AI_IAM_ISSUER -e AI_IAM_AUDIENCE -e AI_IAM_EXPECTED_KID -e AI_IAM_PUBLIC_KEY_PATH -e AI_ALLOWED_SERVICE_SUBJECTS -e ConnectionStrings__DefaultConnection bizconnect-ai:local
```

Use a DB hostname reachable from the container. Phase 7 build/Production smoke PASS:
missing/invalid token 401, valid forbidden service 403, valid allowed service 200;
unauthorized calls create no DB mutation/provider call. Two ephemeral public PEMs
are mounted read-only. Key A/B both authenticate; unknown kid or known kid with
wrong signer returns 401. In-image context ingestion/assistant/replay make one
controlled private test-network provider call; two additional simultaneous requests
prove max concurrency 2 and a third queued request returns safe capacity 503.
Streamed oversized body returns 413 with zero mutation/provider calls; ingress JWT
is not forwarded. Both private signing keys stay only in the separate test harness.
Private material is absent from the final application image/key mount.
Unconfigured Production startup fails closed as `AI_AUTH_CONFIGURATION_INVALID`.
Health/readiness/info return 200; Production Swagger/OpenAPI/ReDoc return 404.
Runtime **app / UID1654 / container HTTP8080**;
no DB/vector/RabbitMQ server or provider secret baked in. Cached official base
images were reused. Legacy builder deprecation warning and pip update notice
were informational; TLS verification/shared Docker configuration stayed intact.

## Scope and continuation

Completed: **1 foundation, 2 provider/model core, 3 context/retrieval/RAG,
4 deterministic matching/recommendation, 5 explanation/grounded assistant/engagement**;
Phase 6 supplies the service-authenticated HTTP boundary. No direct frontend API,
service-token issuer or event consumer is implemented. Other services remain
read-only. Report 5 belongs to Phase 8. Local checkpoint chain:
`f80521115b7f2480c1b9dba870dc278997942de0` (Phases 1–5) ->
`334cc2c5ffdf715eb91f1bccc4013e548d39826a` (Phase 6).
Phase 7 changes remain unstaged/uncommitted; neither checkpoint is pushed here.

Phase 7 hardens trust, transport/resource limits, execution recovery and optional
derived projection retention. Phase 8 should finalize the audit/runbook/Report 5
source and publication. Live service-token issuance, external source/event adoption,
provider vendor/endpoint/credentials and canonical routing remain unresolved;
owning services retain domain authority. Lexical quality/fairness or
semantic matching is not claimed verified by the controlled automated suite.
