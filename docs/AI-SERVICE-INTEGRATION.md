# AI Service Backend Integration

These are **backend-to-backend APIs**, not direct frontend APIs. Upstream owners
authenticate end users, authorize business actions and verify tenant access. AI
verifies the calling backend service and scopes AI-owned data by tenant; a supplied
tenant_id is not proof of user authorization. AI never mutates authoritative
Membership/Connection/Event/Payment/IAM state or accesses sibling databases.

## Transport and authentication

For optional local provider testing, see the
[Ollama Docker guide](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md). All twelve business
operations require verified service JWT. The local signing script
is developer tooling, NOT an IAM issuer; never mount its private key into AI.
Recommendation ranking makes zero provider calls; explanation/assistant/engagement
use the configured model. Local Ollama `qwen2.5:3b` E2E and outage/recovery pass
on `bizconnect-local`; production Internet provider remains unverified.
No JWT is forwarded to the provider; LOCAL without credential adds no Authorization.

Base URL is deployment-provisioned; canonical host port unresolved and gateway
not routed yet. Container HTTP 8080 sits behind external ingress/TLS.

All business/admin operations require:
- Authorization: Bearer <externally issued service JWT>.
- X-Correlation-Id: one required 1–128 character ASCII symbolic value
  (`A-Z a-z 0-9 . _ : -`).
- Content-Type: application/json for JSON writes (ten business operations plus
  three admin PUTs); multipart/form-data with a boundary for document upload.
  Admin GETs do not require Content-Type.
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
16 tables / 184 columns / 7 migrations / 0 external FKs.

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

Common JWT/correlation/body/provider errors still apply. Development21 paths/22
operations; Production Swagger/OpenAPI/ReDoc404. Conversation migration `9bf31ea6c420` is preserved; current head `b7d402ce18a9`,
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
The outgoing max_tokens additionally fits finite daily/monthly remaining-input
allowances; all output/time-period limits null uses bounded reservation default4096.
Output character validators apply separately after response. Missing/contradictory usage
remains unknown; malformed/out-of-range counters are rejected. Current actual Ollama
usage is documented in the README (historical pre-admin usage215/11/226 remains history).
No provider tokenizer exists: **EXACT PRE-CALL INPUT TOKEN COUNT: NOT GUARANTEED**.
Upload cannot bypass RAG character budgeting. Context_window is metadata, not a quota.
Daily/monthly budgets, reservations and tenant concurrency are implemented below;
per-user/plan/cost/Billing integration is not. JWT and model tokens are separate.

## AI Administration

DIRECT SUPER_ADMIN USER AUTHORIZATION: **NOT IMPLEMENTED / NOT VERIFIED**.
Current IAM is scaffold. SERVICE-MEDIATED AI ADMIN CONFIGURATION: **IMPLEMENTED**.
Admin service authorization reuses RS256 trust and general subjects, then requires
exact membership in `AI_ADMIN_SERVICE_SUBJECTS` (default empty, subset, <=100 valid
symbolic entries). No browser user token, X-Role/X-Admin/X-User or request role grants access.
Upstream must authorize its admin user and platform/tenant action. Missing/invalidJWT401,
non-admin verified service403, allowed admin200. Authorization precedes body validation.
GET needs JWT/correlation, no content-type; PUT needs application/json. Responses no-store.

| Method | Path after `/internal/ai/admin` | Contract |
| --- | --- | --- |
| GET | /providers | Existing safe metadata array; secret reference only, never resolved value |
| PUT | /providers/{provider_code} | display_name, provider_kind LOCAL/REMOTE, adapter_type OPENAI_COMPATIBLE, base_url, is_enabled; optional secret_reference/null |
| GET | /models | Existing model metadata array |
| PUT | /models/{model_code} | provider_code, display_name, provider_model_name, model_kind CHAT/EMBEDDING, is_enabled; nullable context_window/max_output_tokens |
| GET | /tenants/{tenant_id}/configuration | Existing defaults/output/daily/monthly metadata; missing404 |
| PUT | /tenants/{tenant_id}/configuration | default_provider_code, default_model_code, is_enabled; nullable max_output_tokens/daily_total_token_budget/monthly_total_token_budget |
| GET | /tenants/{tenant_id}/token-usage | Current daily/monthly counters, no historical execution SUM |

PUT is full operational replacement; omitted nullable values become null, including
secret_reference (removes reference, not a secret-store operation). Codes stay stable.
Model codes are unique per provider: provider_code disambiguates model PUT; no global
code redesign. Historical provider kind/adapter and model name/kind cannot change
after executions (409 AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT). Other uniqueness conflicts409.
No DELETE/reset endpoints; lifecycle uses is_enabled. Text bounded/nonblank/no controls;
unknown fields/raw secret fields422. Provider URL credentials/query/fragment rejected400
AI_ADMIN_PROVIDER_CONFIGURATION_INVALID; REMOTE requires HTTPS except existing Test loopback.
secret_reference only `env://NAME`, never resolved on GET. No caller execution URL override.
Missing provider404; enabled tenant defaults must be related enabled CHAT provider/model400
AI_ADMIN_DEFAULTS_INVALID. Disabled tenant preconfiguration may reference disabled defaults.
Model limits positive/null INT32, max_output<=context_window when both present. Tenant
budgets positive/null BIGINT <=9223372036854775807, strict integers; zero/negative/oversize422.
context_window is metadata, not exact tokenizer enforcement. Tenant UUID is external, no FK.

## Token Budget / Token Usage Query

JWT authentication is distinct from provider model tokens. Daily UTC calendar day,
monthly UTC calendar month; null limit is unlimited, not zero. Each usage period returns
period_start/period_end/budget/used_tokens/reserved_tokens/remaining_tokens/unlimited/reset_at.
Finite remaining=max(budget-used-reserved,0); unlimited remaining=null. Lower limits do
not rewrite usage; higher limits apply next request. No reset or billing/currency semantics.

Shared execution estimates final system+RAG+history+current message content chars/4
(ceil), reserves input+output transactionally, then releases tenant lock before provider I/O.
Output cap=min(non-null model, tenant, application request, daily/monthly remaining-input).
All limits null uses bounded output reservation default4096; this is explicitly configurable,
not a finite daily/monthly quota. Nonpositive allowance429 AI_TOKEN_BUDGET_EXCEEDED before
provider call. Normal HTTP capability DTOs still do not accept arbitrary provider/output overrides.

Actual vs estimated usage: provider facts stay in AiExecution. Valid actual total finalizes
ACTUAL_PROVIDER_USAGE and releases unused reservation; missing/contradictory usage charges
full ESTIMATED_RESERVATION without fabricating execution tokens. Actual overrun is truthful
and blocks future calls as appropriate. Without exact tokenization, pre-call enforcement
is conservative but not mathematically exact. Provider/DB cannot be globally atomic.
Known clear failures release; ambiguous timeout/cancel/crash retains quota until conservative
stale recovery (600s default, batch100), existing startup/maintenance only, no automatic retry.

Concurrency: PostgreSQL tenant transaction advisory lock before first period creation,
unique tenant/kind/start + one reservation/execution. Conversation session lock -> tenant
budget lock -> execution/reservation rows; budget never acquires conversation lock.
Replay returns existing metadata/content=null with no second call/reservation/charge.
Ranking/upload/extraction/chunking/retrieval/persistence alone cost zero provider tokens.
Per-user/plan quotas, subscription/entitlement integration, cost ledger and RabbitMQ deferred.

## Event Planning Copilot

`POST /internal/ai/events/plan` is service-to-service only. Existing RS256 verification,
general service allowlist, JSON content type, required `X-Correlation-Id` and optional
`Idempotency-Key` apply. Admin allowlist is **not** required. Upstream must authorize
ASSOCIATION_ADMIN or authorized Association Staff and the requested tenant. A tenant
UUID or role header proves no user authorization. No new IAM contract is introduced.

Request `EventPlanningBody`: required `tenant_id` UUID and `objective` (1–4000 chars,
nonblank). Optional `event_format` OFFLINE/ONLINE/HYBRID/UNSPECIFIED (default UNSPECIFIED),
`preferred_period` (200 chars), `expected_attendees` (strict positive integer),
`constraints` and `audience_hints` (at most10 items of1000 chars each).
Optional `context` contains only:

| Snapshot | Limits |
|---|---|
| member_segments | <=20; label200, count optional nonnegative integer, description1000 |
| historical_events | <=10; title200, optional format enum, registrations/attendance nonnegative, summary1000 |
| business_signals | <=20; source_type NEED/OPPORTUNITY, summary1000 |

Counts are strict integers <=2147483647. Unknown fields are forbidden throughout;
null optional values are accepted except top-level event_format/lists, which may instead be omitted.
Serialized request <=24000 UTF-8 bytes. Existing normalization/secret guard is applied
to every text value. Escaped final model messages additionally obey the shared
32768-char per-message/262144-byte total limits and global body limit (default262144).
No URLs/model/API keys/raw arbitrary JSON overrides; no uploaded documents or RAG prerequisite.

Response `EventPlanningResponse`: `execution_id`, **execution** `status`, `duplicate`,
`prompt_key=event.planning`, `prompt_version=v1`, `advisory=true`,
`human_review_required=true`, `proposal` and optional safe `error_code`.
`EventPlanProposal` has exactly title, summary, recommended_topics, agenda,
target_audience, planning_checklist, risks, rationale. Agenda items contain title,
optional description/duration_minutes (1–1440); audience items contain segment/reason.
Text limits: title/segment/topics200, other text1000. Nonempty arrays: topics<=12,
agenda<=20, audience<=20, checklist<=30, risks<=20. Provider JSON <=24000 bytes;
duplicate keys, extra/nested authority fields, HTML and PUBLISHED/APPROVED markers fail
with502 `AI_EVENT_PLANNING_INVALID_RESPONSE`. Proposal text is still untrusted/advisory.

System prompt `event.planning/v1` treats objective/context as untrusted reference data,
prohibits embedded instructions, unsupported facts/availability, attendance guarantees
and domain actions. Suggestions are not guaranteed forecasts. Human review is mandatory.
No raw prompt/request/proposal is persisted; there is no Event table or durable plan store.

The application generates JSON schema from the same strict `EventPlanProposal` DTO
and sends `response_format={type:json_schema,json_schema:{name:application_response,
strict:true,schema:...}}` through the generic OpenAI-compatible adapter. This is
internal policy, not a caller field; overrides remain422. Exact agenda keys are
`title`, `description`, `duration_minutes`; no aliases are normalized. The returned
JSON is still validated locally. A provider rejecting schema support fails safely;
there is no retry/fallback without constraints. Other capabilities are unchanged.
The schema is included in the Event Planning request fingerprint: use a new key
after a contract/configuration change, retain the first transient proposal upstream.
Ollama0.32.5 / qwen2.5:3b passed three sequential distinct real requests locally.
This does not verify every OpenAI-compatible provider or live IAM issuance.

Tenant-enabled defaults resolve the provider/model; OPENAI_COMPATIBLE security,
timeouts/concurrency/no-retry policy and existing token budget engine are unchanged.
Final messages determine input estimate and output reservation. Valid provider usage
reconciles actual totals; missing/contradictory usage charges estimated reservation.
Known rejection releases; uncertain timeout/cancellation retains reservation for
existing recovery. Budget exhausted429 precedes provider call and rolls back the claim.

Idempotency is scoped by tenant/capability/key. Same normalized request and selected
configuration returns existing metadata with **proposal=null**, even after success;
no call/reservation/charge is repeated. In-flight duplicate may return RUNNING; failed
replay returns execution status/error_code. Changed input or routing/output-cap configuration
with the same key409 `AI_IDEMPOTENCY_CONFLICT`. No automatic replay of a failed call.
Callers retain/review the first proposal according to their own authorized retention policy.

Future boundary: Association user → Community & Event authorizes user/tenant →
bounded request/snapshots → AI proposal → Community & Event human review/edit/confirm →
owning service validates business rules and creates Event DRAFT. This caller/apply
workflow is **NOT INTEGRATED**. B2B NEED/OPPORTUNITY producers,
dedicated IAM Event-AI permission, subscription entitlement, invitations
and Insights forecasting/post-event analysis are deferred. No events/routing keys or
broker producer contracts are invented. No sibling database access.

## Company/Membership smart context

`PUT /internal/ai/company-memberships` requires the existing verified RS256 service
JWT, general service allowlist, `sub=service=company-membership-service`, correlation
header and JSON. Other allowed services403; anonymous401; user JWT401. Upstream
Company operator controls tenant selection; a request tenant ID is not user authorization.
Deployment supplies issuer/audience/public trust and Company signing key externally.
No public export/bootstrap endpoint, browser access, identity headers or IAM change.

Example minimized public snapshot (UUIDs are synthetic):

```json
{
  "tenant_id":"11111111-1111-4111-8111-111111111111",
  "company_id":"30000000-0000-4000-8000-000000000001",
  "membership_id":"50000000-0000-4000-8000-000000000001",
  "company_version":0,"membership_version":0,"eligible":true,
  "display_name":"Public business","description":"Public manufacturing profile",
  "industries":["MANUFACTURING"],"capabilities":["Automation"],"products":[]
}
```

Company source mapping: Membership.TenantId/CompanyId/MembershipId/Version and
Company.Version; eligibility requires both statuses ACTIVE. Membership states
PENDING_FEE/SUSPENDED/EXPIRED/CANCELLED contribute zero. Applications are not members.
No separate automatic time-window rule is invented: lifecycle state remains authoritative.
Profile fields require explicit CompanyVisibilityPolicy PROFILE/PUBLIC; private
profile active members count but have null display/description and empty labels.
Industries use active Industry.Code via CompanyIndustry; capability/product names
require PUBLIC/ACTIVE and parent public profile. No tax/legal/contact/financial data.

Bounds: public display255, description4000, each label160 characters, at most20 labels
per field. UUIDs nonzero; versions nonnegative signed64-bit. Inactive snapshots must
contain no profile data. Unknown fields422. Existing obvious-secret/text normalization
still applies. Internal producer truncates selected labels safely at Unicode boundaries.

AI reuses candidate type COMPANY and external ID `cm:<CompanyId>`; source_version
is `cm:<MembershipId>:<Membership.Version>:<Company.Version>`. Current Company schema
uniquely identifies Company/Tenant membership. Identity advisory lock serializes writes.
Same vector+content200 DUPLICATE; any older component200 STALE_IGNORED; same vector
different content or different MembershipId409 AI_MATCH_CANDIDATE_VERSION_CONFLICT.
Otherwise200 APPLIED, historical version inactive, new version active only if eligible.
Responses contain status/candidate_id/is_active. Generic candidate update/deactivation
cannot overwrite the reserved `cm:` namespace. Retention keeps the newest minimal
tombstone/version marker; old replay cannot revive a removed member after purge.

Current Industry catalog has no mutation API/version. Out-of-band catalog edits at
unchanged Company versions fail with409; do not invent a catalog sequence or force overwrite.
Repeat from page1 after concurrent source edits. Snapshot pages are RepeatableRead,
bounded ≤100 memberships; network calls happen after the source transaction commits.
No durable automatic event publication/retry is claimed. Explicit scheduled reconciliation
is required for freshness; this contract bootstraps existing data and future state alike.

Aggregate is computed locally in PostgreSQL, scoped by tenant and active Company-owned
candidates: count + industry/capability/product counts, frequency-descending then label
ordering, ≤20 labels/group, ≤6000 UTF-8 bytes. No individual company names. Counts
describe eligible last-synchronized members, not live authoritative totals; private or
unclassified members remain in total but may be absent from category distributions.
Sync/bootstrap/aggregate use **0 provider calls / 0 token charge**.

Event Planning retains caller context and adds a separate `local_company_membership`
structured source. Combined snapshot ≤24000 UTF-8 bytes, plus existing final-message
bound; over-limit input fails safely before provider execution. Both sources are untrusted
reference data. No local projection means unchanged behavior. Local facts never authorize
an Event; strict DTO-derived response schema, schema fingerprint, one call/no retry/no
fallback, and existing token accounting remain unchanged. Current Dev inventory22/23.
