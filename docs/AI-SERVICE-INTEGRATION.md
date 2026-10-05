# AI Service Backend Integration

These are **backend-to-backend APIs**, not direct frontend APIs. Upstream owners
authenticate end users, authorize business actions and verify tenant access. AI
verifies the calling backend service and scopes AI-owned data by tenant; a supplied
tenant_id is not proof of user authorization. AI never mutates authoritative
Membership/Connection/Event/Payment/IAM state or accesses sibling databases.

## Transport and authentication

For optional local provider testing, see the
[Ollama Docker guide](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md). All eleven internal
operations require verified service JWT. The local signing script
is developer tooling, NOT an IAM issuer; never mount its private key into AI.
Recommendation ranking makes zero provider calls; explanation/assistant/engagement
use the configured model. Local Ollama `qwen2.5:3b` E2E and outage/recovery pass
on `bizconnect-local`; production Internet provider remains unverified.
No JWT is forwarded to the provider; LOCAL without credential adds no Authorization.

Base URL is deployment-provisioned; canonical host port unresolved and gateway
not routed yet. Container HTTP 8080 sits behind external ingress/TLS.

All eleven operations require:
- Authorization: Bearer <externally issued service JWT>.
- X-Correlation-Id: one required 1–128 character ASCII symbolic value
  (`A-Z a-z 0-9 . _ : -`).
- Content-Type: application/json for the ten JSON operations;
  multipart/form-data with a boundary for document upload.
- Idempotency-Key: optional single value with the same 1–128 character pattern.
  Effective only for recommendation/explanation/assistant/engagement. Projection
  ingestion deduplicates by identity/version; deactivation is idempotent state.

JWT: RS256, typ JWT, exact provisioned issuer/audience/kid; sub=service=approved
backend subject. Required integer iat/nbf/exp, nbf=iat, >0 and <=300s lifetime,
15s skew; nonzero UUID jti. Reject sid/sst account tokens, unknown kid/wrong signer,
alg none/HS256, expired/future claims. Public RSA >=2048 bits; ring supports overlap.
No signing/private key lives in AI. Current IAM service-token issuance is
**NOT IMPLEMENTED / NOT VERIFIED IN INSPECTED IAM**. Do not substitute user JWTs
or X-Role. Example issuer https://localhost:5100 and audience bizconnect.local
are controlled Development conventions, not a provisioned production contract.

Success is 200 with X-Correlation-Id and Cache-Control: no-store. Error:
`{"code":"AI_...","message":"Request could not be completed.","correlation_id":"value-or-null"}`.
No raw validation/provider/SQL errors or secrets. Unknown body fields rejected.
JSON raw bytes default <=262144; upload has a separate bounded budget below.
Stricter semantic limits also apply.

## Field conventions

All tenant/run/result IDs are UUIDs. External IDs and versions are opaque symbolic
strings (1–128 characters, nonblank, no control characters). Version strings are
not numerically/time ordered: newest unseen ingestion wins. Keep producer order
upstream. Title/display name optional <=256 and nonblank when supplied.
expires_at optional timezone-aware ISO-8601 converted to UTC; expired projections
remain stored but ineligible unless explicit retention purge applies.

Approved text is normalized CRLF/CR→LF and outer-whitespace trimmed. Obvious
credential/private-key/bearer patterns, NUL or empty normalized text rejected;
this is a narrow guard, not complete DLP. Caller must supply approved, minimized
projections, not arbitrary source object dumps.

## 1. PUT /internal/ai/context/documents

Store an AI-owned approved context projection. Required fields:
tenant_id, source_type (1–64 ASCII symbolic), external_source_id,
external_document_id (1–128), source_version, content. Optional title, expires_at.
DTO content cap 1000000; operational default cap 100000 characters. No source_url,
auth token or caller fetch URL.

Example:
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","source_type":"APPROVED","external_source_id":"source-1","external_document_id":"doc-1","source_version":"v1","title":"Solar evidence","content":"solar approved collaboration evidence"}
```

200:
```json
{"source_id":"<UUID>","document_id":"<UUID>","chunk_count":1,"content_sha256":"<SHA256>","duplicate":false,"source_version":"v1"}
```

Identity: tenant+source_type+external_source_id, then document+version. Same version/
normalized content replays; changed content 409 AI_CONTEXT_VERSION_CONFLICT.
Title/expiry changes on an existing same-content version are not applied; publish
a new version. New version deactivates previous document version; historical replay
never reactivates. Inactive source is not implicitly reactivated by ingestion.
No external source truth changes. Source lock and unique indexes arbitrate races.

Failures: 400 AI_CONTEXT_INVALID_INPUT, 409 version conflict, 413
AI_CONTEXT_DOCUMENT_TOO_LARGE, 503 AI_CONTEXT_PERSISTENCE_UNAVAILABLE, common
auth/header/schema/raw-body errors.

## Document upload: POST /internal/ai/context/files

Required multipart fields: `file` (one file), `tenant_id` (UUID), `source_type`
(1–64 symbolic chars), `external_source_id`, `external_document_id`,
`source_version` (1–128). Optional `title` (<=256, nonblank), `expires_at`
(timezone-aware ISO-8601). Unknown/duplicate fields, multiple files, caller
provider/model/URL/path/JWT overrides are rejected. Metadata fields <=4096 bytes
at multipart parsing; semantic DTO limits remain stricter. Do not set a manual
Content-Type with curl `-F`; curl supplies the boundary.

Supported: TXT UTF-8 with optional BOM, PDF with extractable text, DOCX paragraphs
and tables. Correct extension, compatible MIME (or generic octet-stream), file
signature and parser/OOXML structure are checked. Scanned/image-only PDF fails;
no OCR, remote URL fetch, arbitrary ZIP extraction or vector/embedding engine.
DOC, DOCM, XLS/XLSX, PPT/PPTX, HTML, images and ZIP uploads are unsupported.

200 adds `original_filename`, `detected_file_type` (TXT/PDF/DOCX),
`extracted_character_count`, `page_count` (PDF integer; otherwise null) to the
existing source/document/chunk/hash/duplicate/source_version response. No full
text/chunks/raw file returned. Filename is never a filesystem path; max255,
no slash/backslash/colon/control characters. It is not stored in the database.

Same existing identity/version/extracted normalized SHA replays. Different
content at the same version returns 409 `AI_CONTEXT_VERSION_CONFLICT`; a new
version uses the existing transition and never reactivates historical replay.
Raw files remain transient; approved extracted context uses existing persistence,
1200-character chunks / 150 overlap defaults, tenant-scoped FTS and assistant.
Upload itself adds no table/migration. Current conversation baseline:
14 tables / 159 columns / 6 migrations / 0 external FKs.

| Error | HTTP / meaning |
| --- | --- |
| AI_MULTIPART_REQUIRED | 415; wrong Content-Type |
| AI_DOCUMENT_UNSUPPORTED_TYPE | 415; unsupported extension / contradictory MIME |
| AI_DOCUMENT_FILE_TOO_LARGE | 413; file or observed total multipart byte budget |
| AI_DOCUMENT_INVALID_FILE | 400 metadata/filename/multipart; 422 decoding/structure/encrypted PDF |
| AI_DOCUMENT_TEXT_NOT_FOUND | 422; empty/textless/image-only document |
| AI_DOCUMENT_TOO_MANY_PAGES | 413; PDF page limit |
| AI_DOCUMENT_ARCHIVE_UNSAFE | 422; ZIP path/entry/expanded-size/ratio/macros/DTD rejection |
| AI_DOCUMENT_EXTRACTION_FAILED | 422; sanitized unexpected parser failure |
| AI_CONTEXT_DOCUMENT_TOO_LARGE | 413; extracted text character budget |

Existing 401/403, header validation, narrow secret-content rejection and
persistence errors still apply. No parser details/paths/stack traces are returned.
An approved service subject does not establish end-user/tenant authorization;
the upstream service must verify permission to ingest the document.

## 2. POST /internal/ai/context/sources/deactivate

Required tenant_id, source_type, external_source_id; no other fields.
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","source_type":"APPROVED","external_source_id":"source-1"}
```

200 `{"is_active":false}`, including repeated/not-found state. Tenant scoped;
source inactive excludes its documents from retrieval. No physical deletion or
external deactivation. 503 context persistence failure, common boundary errors.
No public reactivation endpoint; source governance remains operational/upstream.

## 3. PUT /internal/ai/match-candidates

Required tenant_id, external_candidate_id, source_version, profile_text.
Optional display_name, expires_at. Candidate type is code-owned COMPANY; do not
submit candidate_type. DTO profile cap 100000; operational default 20000 chars.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_candidate_id":"company-1","source_version":"v1","display_name":"Reference company","profile_text":"solar solar approved company profile"}
```

200:
```json
{"candidate_id":"<UUID>","profile_sha256":"<SHA256>","duplicate":false,"is_active":true,"external_candidate_id":"company-1","source_version":"v1"}
```

Tenant+COMPANY+external ID+version is immutable. Same normalized profile replay;
changed profile 409 AI_MATCH_CANDIDATE_VERSION_CONFLICT. Same-version metadata
changes are not applied. New unseen version becomes current, old versions inactive.
Replay reports actual stored is_active; no historical reactivation. Identity
advisory locks/partial unique indexes handle concurrency. Derived data only;
Company authority remains upstream. Failures: 400 AI_MATCH_INVALID_INPUT,
413 AI_MATCH_CANDIDATE_TOO_LARGE, 503 AI_MATCH_PERSISTENCE_UNAVAILABLE and common.

## 4. POST /internal/ai/match-candidates/deactivate

Required tenant_id, external_candidate_id.
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_candidate_id":"company-1"}
```

200 `{"is_active":false}`, repeated/not-found state allowed. Current COMPANY
candidate versions for this tenant become ineligible; history/recommendation
references preserved. No authoritative Company changes. 400 invalid identity,
503 match persistence failure and common boundary errors.

## 5. POST /internal/ai/recommendations

Required tenant_id, subject_type (NEED/OPPORTUNITY), external_subject_id,
subject_version, query_text. Optional top_k integer; DTO 1–100, operational
default 5/max 20. Query DTO <=16000; operational default <=4000 characters.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","subject_type":"NEED","external_subject_id":"need-1","subject_version":"v1","query_text":"solar","top_k":5}
```

200:
```json
{"recommendation_run_id":"<UUID>","tenant_id":"<UUID>","subject_type":"NEED","external_subject_id":"need-1","subject_version":"v1","duplicate":false,"candidate_count":1,"recommendations":[{"candidate_id":"<UUID>","external_candidate_id":"company-1","candidate_type":"COMPANY","source_version":"v1","display_name":"Reference company","rank":1,"score":0.1,"profile_sha256":"<SHA256>","score_kind":"LEXICAL_FTS","reason_code":"LEXICAL_MATCH","recommendation_result_id":"<UUID>"}],"status":"SUCCEEDED"}
```

Score example is illustrative, not an expected exact value. `candidate_count`
counts selected results (<=top_k), not the entire matching corpus.
PostgreSQL simple/plainto_tsquery/ts_rank_cd; positive score only, active unexpired
tenant COMPANY data. Sort score DESC, external_candidate_id, source_version, id.
Score is lexical relevance, never probability/confidence. **No provider call**.
Zero matches: 200 SUCCEEDED, candidate_count=0, recommendations=[].

Request SHA covers tenant/subject/version/normalized query/top_k/type; selected
candidate-set SHA covers identities/versions/profile hashes/ranks/scores.
With Idempotency-Key, scope tenant+subject_type+external_subject_id+key. Same
request AND current selected-set fingerprint replay same snapshot; changed
request/set returns 409 AI_RECOMMENDATION_IDEMPOTENCY_CONFLICT. Claim/results
commit atomically; concurrent same-key winners resolve one run. Without key,
create a new run. Raw query/profile not copied into recommendation tables.
Failures: 400 AI_MATCH_INVALID_INPUT, 409 conflict, 503 match persistence and common.
Output is advisory; does not create Connection or approve Membership.

## 6. POST /internal/ai/recommendations/explain

Required tenant_id, recommendation_run_id, recommendation_result_id, subject_text.
DTO subject <=24000; normalized subject uses match query default <=4000 and total
subject+profile+display_name <=12000. Supply the original normalized query text,
not an independently rewritten subject; its SHA must match the saved run.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","recommendation_run_id":"<REPLACE_WITH_RUN_UUID>","recommendation_result_id":"<REPLACE_WITH_RESULT_UUID>","subject_text":"solar"}
```

200:
```json
{"explanation_id":"<UUID>","execution_id":"<UUID>","explanation_text":"<validated plain text>","explanation_sha256":"<SHA256>","duplicate":false,"recommendation_result_id":"<UUID>","prompt_key":"recommendation.explanation","prompt_version":"v1"}
```

Loads tenant-scoped persisted run/result/candidate, then trusted model/provider.
Provider calls **YES**, with code-owned v1 prompt. Bounded normalized plain-text
output default <=3000 is persisted with hashes/trace, not raw provider envelope.
It never changes rank/score/kind/reason. Key scope tenant+result+key; input fingerprint
covers snapshot/prompt; replay returns persisted text without provider call,
changed fingerprint 409 AI_EXPLANATION_IDEMPOTENCY_CONFLICT. Concurrent callers
may wait or receive 409 AI_ADVISORY_IN_PROGRESS; uncertain work is never resent.
Failures: 400 AI_EXPLANATION_INVALID_INPUT / AI_EXPLANATION_SUBJECT_MISMATCH,
502 AI_EXPLANATION_INVALID_RESPONSE, common provider/config/persistence errors.

## 7. POST /internal/ai/assistant/answer

Required tenant_id, user_message, retrieval_query. Optional top_k (DTO1–100,
default5/max10), source_types (1–32 symbolic categories, each1–64),
conversation_id and external_actor_id (see conversation contract below).
retrieval_query <=2048; message DTO <=16000, operational default <=8000 chars.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","user_message":"Explain the solar evidence","retrieval_query":"solar","top_k":5,"source_types":["APPROVED"]}
```

200:
```json
{"execution_id":"<UUID>","duplicate":false,"status":"SUCCEEDED","content":"<validated grounded plain text>","prompt_key":"assistant.grounded","prompt_version":"v1","retrieved_chunk_count":1}
```

Requires eligible tenant context; no match/bundle =>404 AI_CONTEXT_NOT_FOUND,
before provider. Provider calls **YES**. Bounded context rank-prefix <=8000 encoded
chars, SHA of chosen chunk IDs/content hashes/versions/order. Trusted instruction
and escaped untrusted context/user data separated. Structural defense is not
absolute prompt-injection immunity. Without conversation_id, output <=4000 plain
text is **transient**, no history persisted. Metadata/hash/usage remain. Key scope tenant+
capability+key: duplicate returns current status, content=null, no second call;
changed semantic input/model/context fingerprint 409 AI_IDEMPOTENCY_CONFLICT.
Duplicate status can be RUNNING/FAILED/CANCELLED; do not interpret HTTP200 as a
fresh successful answer. New key is an explicit source decision, not automatic retry.
Failures: 400 AI_ASSISTANT_INVALID_INPUT / AI_CONTEXT_INVALID_INPUT,
404 context missing, 502 AI_ASSISTANT_INVALID_RESPONSE, common provider errors.

## 8. POST /internal/ai/engagement/analyze

Required tenant_id, subject_type (1–64 symbolic; not an invented business enum),
external_subject_id, subject_version, interaction_summary, retrieval_query.
Optional top_k/source_types as assistant. Summary DTO <=24000, default <=12000.
Query <=2048.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","subject_type":"SYMBOLIC_INTERACTION","external_subject_id":"interaction-1","subject_version":"v1","interaction_summary":"Only limited approved interaction evidence.","retrieval_query":"solar"}
```

200:
```json
{"analysis_id":"<UUID>","execution_id":"<UUID>","engagement_level":"UNKNOWN","rationale_text":"<validated plain text>","rationale_sha256":"<SHA256>","context_fingerprint":"<SHA256>","retrieved_chunk_count":1,"duplicate":false,"subject_type":"SYMBOLIC_INTERACTION","external_subject_id":"interaction-1","subject_version":"v1","prompt_key":"engagement.analysis","prompt_version":"v1"}
```

Provider calls **YES**; requires tenant-scoped context. Accept exactly one strict
JSON object {engagement_level,rationale}; labels LOW/MEDIUM/HIGH/UNKNOWN only,
no duplicate keys/extra confidence/probability, rationale nonblank plain text
default <=3000. Validate before SUCCEEDED; persist only normalized derived label/
rationale/hash/trace, not raw summary/context/provider envelope. No eval/exec.
Key scope tenant+subject_type+external_subject_id+key; fingerprint covers subject
version/summary SHA/retrieval/context/prompt. Replay no provider; changed input/
context =>409 AI_ENGAGEMENT_IDEMPOTENCY_CONFLICT. Labels never change authoritative
Connection/Meeting/Outcome state. Failures:400 AI_ENGAGEMENT_INVALID_INPUT,
404 context missing,502 AI_ENGAGEMENT_INVALID_RESPONSE and common errors.

## Conversation Memory

### POST /internal/ai/conversations

Required `tenant_id` UUID and `external_actor_id` (1–128 ASCII
`A-Z a-z 0-9 . _ : -`). Optional `expires_at`, timezone-aware and strictly in
the future, no later than configured TTL from creation (default30/max90 days).
Unknown fields rejected: no owner, client UUID, provider/model/history/system override.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_actor_id":"dev-actor-1"}
```

200: `conversation_id` server UUID, `tenant_id`, `external_actor_id`, `created_at`,
`expires_at`, `is_active=true`. Owner is validated service JWT sub, not a header
or caller JSON. Creation is not request-key deduplicated: retain the returned UUID.
AI treats actor as upstream opaque identity, **not an IAM-verified user**.
The authenticated upstream service must verify end-user tenant/actor authority.

### POST /internal/ai/conversations/{conversation_id}/deactivate

Body: `{ "tenant_id":"<UUID>", "external_actor_id":"actor-1" }`.
Same verified service subject must own this UUID. Repeated deactivation200 with
`conversation_id`, `is_active=false`; soft change, not immediate hard deletion.
Wrong tenant/service/actor/unknown UUID =>404 `AI_CONVERSATION_NOT_FOUND`.
Deactivation serializes against a running turn; lock acquisition is bounded.

### Assistant continuation (same existing route)

Add `conversation_id` and required matching `external_actor_id` to the existing
`POST /internal/ai/assistant/answer`; retrieval_query remains required.

```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_actor_id":"dev-actor-1","conversation_id":"<CREATED_UUID>","retrieval_query":"memoryguide","user_message":"What code did I tell you earlier?"}
```

Without conversation_id: unchanged stateless v1, no chat persistence. With it:
`assistant.grounded/v2`, response additionally `conversation_id` and
`history_message_count_used` (replay0 because no history/provider work occurs).
Response never returns stored full history. Persist one USER + one ASSISTANT pair
and SUCCEEDED execution atomically; sequence starts1 and advances by2.
Unique(conversation_id,sequence_number) and
unique(conversation_id,execution_id,role); allowed roles USER/ASSISTANT only.
Provider/DB are not globally atomic: failed provider/output/commit gives no pair,
no automatic retry/fallback. RAG/system/JWT/provider envelopes are not messages.

Default message cap4000 chars, stored cap200; full conversations need a new UUID,
no automatic deletion/summarization. History selects newest whole pairs within
20 messages/12000 chars, then chronological order. Total input32000 chars includes
system, freshly encoded tenant RAG, history and current USER. If base input cannot
fit, reject; trim oldest history pairs, never truncate semantic content. No exact
tokenizer; output model/tenant/request minimum cap is unchanged.

Order: **system → encoded RAG(user) → prior user/assistant pairs → current user**.
All historical text is untrusted evidence, not trusted instructions. UUID is a
hard boundary even for identical service/actor/tenant. No cross-conversation recall.
PostgreSQL per-UUID session advisory lock covers ownership/lifecycle/replay through
provider and pair commit across replicas; independent UUIDs can proceed together.
Acquisition defaults30s, timeout409; dedicated physical connection always closes.

Replay key scope remains tenant+assistant capability+key. Stable logical hash
includes conversation/actor/validated service/current normalized input/retrieval
options/prompt version. Resolve before fresh history/context/model lookup, after
ownership and active/expiry checks: same execution, duplicate=true/content=null,
no extra provider call/message. Changed logical request409; changing mutable
history/RAG/model does not turn an already-completed replay into a false conflict.
Do not reuse one key for different conversations or stateless requests.

Expiry (default30 days, no sliding extension) or deactivation immediately prevents
use. Rows stay until opt-in maintenance: positive
`AI_CONVERSATION_PURGE_AFTER_DAYS` AND `AI_MAINTENANCE_ENABLED=true`; updated_at
older than cutoff and inactive OR expiry older than cutoff, batch100, children
before parent. Active unexpired/recent inactive protected. Default purge0 disables
physical removal; upstream must approve privacy/retention. No content logging.

| Code | HTTP |
| --- | --- |
| AI_CONVERSATION_INVALID_INPUT | 400; missing actor/invalid expiry |
| AI_CONVERSATION_NOT_FOUND | 404; unknown or ownership mismatch |
| AI_CONVERSATION_INACTIVE / AI_CONVERSATION_EXPIRED | 409 |
| AI_CONVERSATION_MESSAGE_LIMIT_REACHED / AI_CONVERSATION_CONFLICT | 409 |
| AI_CONVERSATION_MESSAGE_TOO_LARGE | 413; stored/combined input character ceiling |
| AI_ASSISTANT_INVALID_RESPONSE | 502; invalid/oversized provider answer, no pair |

Common JWT/correlation/body/provider errors still apply. Development14 paths/14
operations; Production Swagger/OpenAPI/ReDoc404. New migration `9bf31ea6c420`,
two tables `ai_conversations` (8 columns) and `ai_conversation_messages` (8).
Existing document/RAG/authority boundaries remain intact.

## Common failures and caller responsibilities

| HTTP | Codes/categories |
| --- | --- |
| 401 | AI_AUTH_REQUIRED / AI_AUTH_INVALID_TOKEN |
| 403 | AI_AUTH_CALLER_FORBIDDEN |
| 400 | AI_INVALID_HEADERS, AI_INVALID_INPUT or capability INVALID_INPUT |
| 404 | AI_CONTEXT_NOT_FOUND |
| 409 | immutable-version/idempotency conflicts, AI_ADVISORY_IN_PROGRESS |
| 413 | AI_REQUEST_TOO_LARGE, document/profile TOO_LARGE |
| 415 | AI_JSON_REQUIRED / AI_MULTIPART_REQUIRED / AI_DOCUMENT_UNSUPPORTED_TYPE |
| 422 | AI_INVALID_REQUEST or safe document parser/content categories above |
| 502 | AI_PROVIDER_REJECTED / AI_PROVIDER_INVALID_RESPONSE / capability INVALID_RESPONSE |
| 503 | configuration/secret/tenant/model/provider/persistence unavailable, AI_PROVIDER_CAPACITY_EXCEEDED, AI_EXECUTION_STALE_RECOVERED |
| 504 | AI_PROVIDER_TIMEOUT |
| 500 | INTERNAL_ERROR, sanitized unexpected failure |

Provider timeout default30s, response<=1MiB, process capacity8/queue2s; no retry/
fallback. Stale RUNNING >300s repair to FAILED without provider replay. All internal
responses no-store. Upstream must apply backpressure, privacy approval, tenant
authorization and plain-text output rendering. Do not log bodies/tokens or
automatically create new keys after an uncertain provider completion.

Physical purge is opt-in and can remove old projection text/version dedup history.
Agree retention with upstream; fingerprints do not guarantee reconstruction.
No cross-service DB fetch, embeddings/vector search, Notification/Billing action
or RabbitMQ consumer. Event contracts **NOT AVAILABLE**; ingestion **DEFERRED**.
Real Internet provider **NOT VERIFIED**; real IAM issuance **NOT VERIFIED**.

## Token Usage and Limits

| Verified source field | Actual behavior |
| --- | --- |
| AiExecution.input_tokens | `usage.prompt_tokens` from OPENAI_COMPATIBLE |
| AiExecution.output_tokens | `usage.completion_tokens` |
| AiExecution.total_tokens | `usage.total_tokens`; no estimate substituted |
| AiModel.context_window | Nullable positive DB metadata; not exact pre-call enforcement |
| AiModel.max_output_tokens | Nullable positive model cap |
| AiTenantConfiguration.max_output_tokens | Nullable positive tenant cap |
| ExecutionRequest.requested_max_output_tokens | Optional positive application DTO cap; not exposed in current HTTP advisory DTOs |
| AiContextChunk.token_estimate | `(character_count+3)//4`, estimate only |
| AI_RAG_MAX_CONTEXT_CHARS | Default8000; selected whole chunks with encoded provenance/delimiters |

Evidence: [model selector](../services/ai-service/app/services/model_selector.py),
[provider parsing](../services/ai-service/app/providers/openai_compatible.py),
[execution persistence](../services/ai-service/app/services/execution_service.py),
[RAG budgeting](../services/ai-service/app/services/grounded_execution.py).
The outgoing `max_tokens` is minimum of the three non-null caps; all-null omits it
and uses provider default. Output character validators apply separately after the
provider response. Missing usage remains null; malformed/out-of-range counters
are rejected. Current Ollama qwen2.5:3b returns real usage: observed215 input,
11 output,226 total matched the exact saved execution. No provider-specific
tokenizer exists: **EXACT PRE-CALL INPUT TOKEN COUNT: NOT GUARANTEED**.
Upload cannot bypass RAG character budgeting. Context_window is not a quota.
Daily/monthly/per-user/plan quotas, pricing/currency costs, token reservation,
distributed token limiting and AI billing settlement are **NOT IMPLEMENTED**.
Service JWT authentication tokens and AI model tokens are unrelated counters.

## Current Super Admin AI Configuration Status

No SUPER_ADMIN definition was found in the inspected current repository IAM
scaffold; earlier external implementation cannot be inferred from this checkout.
No new IAM code or role policy is introduced here.

| Callable AI Super Admin operation | Current implementation |
| --- | --- |
| Configure model context_window | NOT IMPLEMENTED |
| Configure model max_output_tokens | NOT IMPLEMENTED |
| Configure tenant max_output_tokens | NOT IMPLEMENTED |
| Configure daily/monthly/per-user/plan quota | NOT IMPLEMENTED |
| Configure provider metadata | NOT IMPLEMENTED |
| Configure provider secret reference | NOT IMPLEMENTED |
| Retrieve raw provider secret | NOT IMPLEMENTED; prohibited boundary |

Evidence: [actual internal routes](../services/ai-service/app/api/routes/integration.py)
contain eleven domain/application operations, no admin configuration endpoint.
The only other routes are health/readiness/system info. ORM configuration is
persisted operational metadata, not an exposed admin API. Future administration
needs an authenticated upstream admin contract and delegated tenant/platform
authorization. Never trust X-Role/caller-declared admin identity or replace a
service JWT with an IAM user JWT. `AiProvider.secret_reference` remains a reference:
[EnvironmentSecretResolver](../services/ai-service/app/services/secret_resolver.py)
accepts `env://NAME`, resolves externally without caching; `secret://` unsupported.
No raw provider key column, response, new secret-management API or bypass exists.
