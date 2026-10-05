# AI Service Backend Integration

These are **backend-to-backend APIs**, not direct frontend APIs. Upstream owners
authenticate end users, authorize business actions and verify tenant access. AI
verifies the calling backend service and scopes AI-owned data by tenant; a supplied
tenant_id is not proof of user authorization. AI never mutates authoritative
Membership/Connection/Event/Payment/IAM state or accesses sibling databases.

## Transport and authentication

For optional local provider testing, see the
[Ollama Docker guide](AI-SERVICE-OLLAMA-DOCKER-GUIDE.md). No API contract changes:
all eight operations still require verified service JWT. The local signing script
is developer tooling, NOT an IAM issuer; never mount its private key into AI.
Recommendation ranking makes zero provider calls; explanation/assistant/engagement
use the configured model. Local Ollama `qwen2.5:3b` E2E and outage/recovery pass
on `bizconnect-local`; production Internet provider remains unverified.
No JWT is forwarded to the provider; LOCAL without credential adds no Authorization.

Base URL is deployment-provisioned; canonical host port unresolved and gateway
not routed yet. Container HTTP 8080 sits behind external ingress/TLS.

All eight operations require:
- Authorization: Bearer <externally issued service JWT>.
- X-Correlation-Id: one required 1–128 character ASCII symbolic value
  (`A-Z a-z 0-9 . _ : -`).
- Content-Type: application/json.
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
Raw bytes default <=262144; stricter semantic limits also apply.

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
default5/max10), source_types (1–32 symbolic categories, each1–64).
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
absolute prompt-injection immunity. Output <=4000 plain text is **transient**;
no answer/chat history persisted. Metadata/hash/usage remain. Key scope tenant+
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

## Common failures and caller responsibilities

| HTTP | Codes/categories |
| --- | --- |
| 401 | AI_AUTH_REQUIRED / AI_AUTH_INVALID_TOKEN |
| 403 | AI_AUTH_CALLER_FORBIDDEN |
| 400 | AI_INVALID_HEADERS, AI_INVALID_INPUT or capability INVALID_INPUT |
| 404 | AI_CONTEXT_NOT_FOUND |
| 409 | immutable-version/idempotency conflicts, AI_ADVISORY_IN_PROGRESS |
| 413 | AI_REQUEST_TOO_LARGE, document/profile TOO_LARGE |
| 415 | AI_JSON_REQUIRED |
| 422 | AI_INVALID_REQUEST: malformed JSON/schema/extra fields |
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
