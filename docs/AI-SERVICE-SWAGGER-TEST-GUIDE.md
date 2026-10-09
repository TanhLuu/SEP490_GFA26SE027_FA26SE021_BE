# AI Service Swagger Test Guide (Development only)

Local HTTP API uses port5901; private gRPC uses port5900. No public Gateway AI route exists.
Start with external ai_db connection and trust configured per runbook:
`python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header`.
Open http://127.0.0.1:5901/swagger; JSON /swagger/v1/swagger.json.
Current inventory: **22 paths / 23 operations**, including **20 internal operations**
(13 business,7 admin), plus3 health/system operations.
Production /swagger, /swagger/v1/swagger.json, /redoc, /docs, /openapi.json: **404**.

These are backend-service tests; Swagger is not a frontend authorization path.
An IAM account login token is invalid here. Real IAM service-token issuance is
NOT IMPLEMENTED / NOT VERIFIED IN INSPECTED IAM. No X-Role or auth bypass.

## Controlled test trust

A separate Development test harness may generate an ephemeral RSA >=2048 key and
sign a short service token. Keep its PRIVATE material outside source and AI image;
AI receives only its PUBLIC PEM. Do not use production trust or credentials.

Example harness logic, with no key/token embedded:

```python
from time import time
from uuid import uuid4
import jwt
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.primitives import serialization
key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
public_pem = key.public_key().public_bytes(
    serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo)
# Write public_pem to an external test PUBLIC path; keep key in harness memory.
now = int(time())
token = jwt.encode({
    "iss": "https://localhost:5100", "aud": "bizconnect.local",
    "sub": "test-b2b-networking-service", "service": "test-b2b-networking-service",
    "iat": now, "nbf": now, "exp": now + 120, "jti": str(uuid4())
}, key, algorithm="RS256", headers={"kid": "test-key", "typ": "JWT"})
# Transfer token privately to your Development client; never commit/log it.
```

Configure AI environment externally:
AI_ENVIRONMENT=Development; AI_IAM_ISSUER=https://localhost:5100;
AI_IAM_AUDIENCE=bizconnect.local; AI_ALLOWED_SERVICE_SUBJECTS=test-b2b-networking-service;
AI_IAM_EXPECTED_KID=test-key; AI_IAM_PUBLIC_KEY_PATH=<EXTERNAL_TEST_PUBLIC_PEM>.
Alternatively use the public-key ring. Restart after trust changes. In Swagger
Authorize, enter the harness token (HTTPBearer UI supplies Bearer). No private key
is entered in Swagger. Token expires after 120s in this example; regenerate only
in the separate harness.

Every internal request needs Content-Type application/json and one required
X-Correlation-Id, e.g. smoke-1. Optional Idempotency-Key, e.g. recommend-1.
Both headers: 1–128 ASCII alphanumeric/dot/underscore/colon/hyphen. Swagger may
not show middleware headers as parameters: use your HTTP client's request-header
support when needed; the integration guide is the authoritative header contract.
Do not put headers/routing/credentials inside JSON.

## Preparation

Use disposable/local approved AI data. Enable CHAT model/provider and tenant
configuration through trusted AI database administration; seed remains disabled/
unusable metadata. Use only a controlled OPENAI_COMPATIBLE HTTP fixture for the
automated smoke. A successful fixture is not real Internet provider evidence.
Use tenant 11111111-1111-4111-8111-111111111111 only if you have authorized it in the
test harness. Substitute an approved test tenant otherwise.

## Complete sequence

All example JSON is placeholder Development data. Successful operations return
200, X-Correlation-Id and Cache-Control: no-store. Save actual returned UUIDs.

1. **PUT /internal/ai/context/documents**
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","source_type":"APPROVED","external_source_id":"source-1","external_document_id":"doc-1","source_version":"v1","content":"solar approved collaboration evidence"}
```
Check source_id/document_id/chunk_count/hash. Repeat =>duplicate true; same version
with different content =>409. New version preserves old row inactive.

2. **PUT /internal/ai/match-candidates**
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_candidate_id":"company-1","source_version":"v1","display_name":"Reference","profile_text":"solar solar approved company profile"}
```
Check candidate_id/hash/is_active. Repeat =>duplicate true; changed same version
profile=>409. Candidate type is always COMPANY; adding candidate_type=>422.

3. **POST /internal/ai/recommendations**, Idempotency-Key=recommend-1
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","subject_type":"NEED","external_subject_id":"need-1","subject_version":"v1","query_text":"solar","top_k":5}
```
Save recommendation_run_id and first recommendation_result_id. Positive lexical
score/rank; no provider call. Repeat =>same run/duplicate; changed query or selected
candidate snapshot with same key=>409. No match=>200 with empty recommendations.
OPPORTUNITY also allowed; score is not confidence.

4. **POST /internal/ai/recommendations/explain**, Idempotency-Key=explain-1
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","recommendation_run_id":"<ACTUAL_RUN_UUID>","recommendation_result_id":"<ACTUAL_RESULT_UUID>","subject_text":"solar"}
```
Replace both placeholders. Check explanation/execution IDs, plain text, hash,
prompt recommendation.explanation/v1. Repeat=>persisted text, no second provider
call. Verify original rank/score unchanged; altered subject=>400.

5. **POST /internal/ai/assistant/answer**, Idempotency-Key=assistant-1
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","user_message":"Explain the solar evidence","retrieval_query":"solar","source_types":["APPROVED"],"top_k":5}
```
Check execution ID, SUCCEEDED, grounded content and retrieved count.
Repeat=>duplicate/content=null, no second provider call. Changed semantic request
with same key=>409. Missing eligible context=>404 before provider.

6. **POST /internal/ai/engagement/analyze**, Idempotency-Key=engagement-1
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","subject_type":"SYMBOLIC_INTERACTION","external_subject_id":"interaction-1","subject_version":"v1","interaction_summary":"Limited approved interaction evidence.","retrieval_query":"solar"}
```
Controlled provider must return exactly engagement_level and rationale. Check
LOW/MEDIUM/HIGH/UNKNOWN, validated rationale/hash/context fingerprint, prompt v1.
Repeat=>same analysis, no second provider call; changed summary/context=>409.
Invalid label/extra confidence/malformed JSON/HTML=>502, failed execution, no result.

7. **POST /internal/ai/context/sources/deactivate**
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","source_type":"APPROVED","external_source_id":"source-1"}
```
Check is_active false; repeat safe. Assistant with a new test key now=>404 if this
was its only eligible context. Do not expect ingestion to reactivate the source.

8. **POST /internal/ai/match-candidates/deactivate**
```json
{"tenant_id":"11111111-1111-4111-8111-111111111111","external_candidate_id":"company-1"}
```
Check is_active false; repeat safe. Recommend without old key=>empty if this was
the only candidate. Old recommendation history remains; old key may=>409 because
the current selected-set fingerprint changed.

## Grouped negative checks

| Scenario | Expected |
| --- | --- |
| Missing/malformed/none/HS256/wrong signature/issuer/audience/kid, expired/future/invalid jti/account JWT | 401 |
| Valid signer, non-allowlisted service | 403 |
| Valid token A/B during overlap; retired key after restart | success / 401 |
| Missing/invalid correlation or idempotency | 400 |
| Non-JSON; malformed JSON or extra model/provider/URL/prompt fields | 415 / 422 |
| Another tenant | Only that tenant's AI projections; upstream must authorize the tenant |
| Raw body over configured ceiling | 413 AI_REQUEST_TOO_LARGE, no mutation/provider call |
| Disabled/missing tenant/model/provider/secret | safe 503 |
| Controlled provider rejection/invalid response | safe 502; raw failure absent |
| Controlled provider timeout | 504 AI_PROVIDER_TIMEOUT |
| Gate saturated (default8, queue2s) | 503 AI_PROVIDER_CAPACITY_EXCEEDED |
| DB down then restored | health200, ready503 → ready200 |
| Old RUNNING metadata | recovery FAILED/AI_EXECUTION_STALE_RECOVERED; no provider resend |

Do not manually load test the live provider or weaken TLS. Automated grouped
workflows cover cancellation, false/missing Content-Length, tenant isolation,
concurrency, stale recovery and purge. Output remains advisory and untrusted.
Maintenance is disabled by default; no durable provider retry or token replay cache.

Current implemented scope is verified; real IAM issuance, Internet provider, live
producer events and canonical routing are not. Local Ollama is separately verified.
See integration/runbook; Report 5 master retains historical release evidence.

## Event Planning

Use `POST /internal/ai/events/plan`. Authorize with an allowed **service JWT**, send
one `X-Correlation-Id`, optionally `Idempotency-Key`; no admin subject or role header
is required. Upstream owns end-user/tenant authorization. No document upload needed.

```json
{
  "tenant_id": "11111111-1111-4111-8111-111111111111",
  "objective": "Organize an offline event connecting manufacturing and technology companies to discuss ERP, automation and digital transformation.",
  "event_format": "OFFLINE",
  "expected_attendees": 100,
  "context": {
    "member_segments": [
      {"label":"Manufacturing","count":28},
      {"label":"Software / IT","count":35},
      {"label":"Logistics","count":15}
    ],
    "business_signals": [
      {"source_type":"NEED","summary":"ERP modernization"},
      {"source_type":"NEED","summary":"Automation integration"},
      {"source_type":"OPPORTUNITY","summary":"Cloud transformation"}
    ]
  }
}
```

This tenant is only the explicitly configured Development tenant. Substitute your
authorized tenant for other environments. Provider/model defaults must be enabled;
the inherited output allowance must be enough for JSON (2048 used in real verification).
For local configuration changes use existing admin APIs with an admin-allowlisted
service JWT; record and restore original settings. Never enter a credential into source.

| Check | Expected |
|---|---|
| Valid request/context |200; advisory/human_review_required true; title/topics/agenda/audience/checklist/risks/rationale |
| Only tenant/objective supplied |Supported; no RAG/document/history requirement |
| Missing/bad JWT, unallowlisted service |401,401,403; X-Role/X-Admin do not grant access |
| Missing/duplicate/invalid correlation |400; safe error |
| Empty objective, invalid format/UUID/count, arrays/aggregate over bounds |422; no provider call |
| provider/model/secret/response_format/response_schema/unknown field override |422 |
| Secret-pattern/NUL text or escaped final message beyond execution limit |400 AI_EVENT_PLANNING_INVALID_INPUT |
| Budget exhausted |429 AI_TOKEN_BUDGET_EXCEEDED; no model call |
| Same key/input/configuration replay |200; duplicate true, same execution ID, proposal null, no new charge |
| Same key with changed objective/configuration |409 AI_IDEMPOTENCY_CONFLICT |
| Invalid/truncated/extra-field/duplicate-key/HTML proposal or agenda alias keys |502 AI_EVENT_PLANNING_INVALID_RESPONSE; no raw envelope, repair or retry |
| Provider rejection/timeout |502/504; existing release/uncertain-reservation recovery semantics |

Inspect usage through authorized `GET /internal/ai/admin/tenants/{tenant_id}/token-usage`;
valid actual usage raises used_tokens and clears reserved_tokens. Missing usage charges
the existing conservative estimate, not fabricated actual tokens. Proposal and input
are transient. Execution status is not Event status. Review/edit/confirm is mandatory;
AI cannot create/publish/register/pay. Community & Event apply-to-DRAFT and B2B
producers are not integrated. Model suggestions are not guarantees of attendance or availability.

The backend supplies a strict DTO-derived JSON schema to the provider; callers do
not choose it. Rebuild the AI image to use the stabilization fix. Real local Ollama
verification passed3/3: manufacturing/technology932tokens, online SME874tokens,
hybrid logistics935tokens. Each made one model call; replay made none, reserved0.
This used temporary2048 output limits, restored to model512/tenant256 afterwards.
Do not expect an ordinary256-token allowance to fit every complete proposal.

## Company/Membership projection checks

Bootstrap using the [Company operator command](AI-SERVICE-RUNBOOK.md#companymembership-bootstrap)
and externally provisioned trust. Swagger tests require a verified Company service
JWT; do not use a user login token. `PUT /internal/ai/company-memberships` body:
tenant_id/company_id/membership_id/company_version/membership_version/eligible plus
optional public display_name/description/industries/capabilities/products. See the
[exact contract](AI-SERVICE-INTEGRATION.md#companymembership-smart-context).

| Check | Expected |
| --- | --- |
| No token / bad signature or account JWT |401 |
| Other allowlisted service, even X-Role SUPER_ADMIN |403 |
| Unknown private/bank field, invalid UUID/version, >20 labels, inactive with profile data |422 |
| Valid current snapshot |200 APPLIED |
| Exact replay |200 DUPLICATE; no new candidate version |
| Any stale version component |200 STALE_IGNORED; active state unchanged |
| Changed content at identical versions |409 AI_MATCH_CANDIDATE_VERSION_CONFLICT |
| Higher membership version, eligible false, profile null/arrays empty |200 APPLIED; excluded from matching/aggregate |
| Generic candidate write/deactivate external ID starting cm: |400 AI_MATCH_INVALID_INPUT |
| Event plan with local members and explicit caller context |Both sources retained, one provider call |
| Event plan with no local members |Existing behavior, projection not required |
| Tenant A planning after Tenant B sync |No Tenant B labels/counts |
| Combined context exceeds bound |400 before provider call (oversized request DTO422) |

Sync/bootstrap/aggregate require **zero model calls and token charges**. Aggregate
is internal planning context, not a new public read/export endpoint. Real-local
Ollama verification does not verify live IAM issuance, Internet AI or production deployment.
