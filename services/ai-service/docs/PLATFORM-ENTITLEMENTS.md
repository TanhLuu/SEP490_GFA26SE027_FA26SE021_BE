# Platform-derived provider access

`PUT /internal/ai/entitlements` is a private service-only projection endpoint. It accepts the resolved Platform `AI_ACCESS` boolean; it never derives rights from plan names, price, invoices, payment, quotas or Company context. Gateway remains unchanged and does not expose AI.

The existing RS256 service-token validator, exact service allowlist and `X-Correlation-Id` contract apply. Only signed `platform-tenant-service` may write. Set `AI_PLATFORM_ENTITLEMENT_KEY_ID` to its dedicated key ID in the existing `AI_IAM_TRUSTED_KEYS_JSON` public-key ring, and retain existing issuer/audience/other service subjects. The endpoint requires this key in addition to the fixed subject; another trusted signing key cannot impersonate the writer. A missing key configuration fails closed503, invalid token401 and forbidden identity/key403. Role/admin/tenant headers do not grant authority. Keys remain public on AI; never mount a Platform private key here.

## Snapshot and storage

```json
{
  "tenant_id": "<uuid>",
  "capability_code": "AI_ACCESS",
  "is_entitled": true,
  "effective_from": "<UTC timestamp>",
  "effective_until": "<UTC timestamp>",
  "source_subscription_id": "<uuid>",
  "source_plan_version_id": "<uuid>",
  "source_revision": 42,
  "source_evaluated_at": "<UTC timestamp>"
}
```

The dedicated `ai_entitlement_projections` table has composite PK `(tenant_id, capability_code)`, those nine snapshot columns plus `synced_at`, and no external FK. Migration `c83a420f1901` follows the seven preserved migrations. All timestamps require a timezone and normalize to UTC. Revisions are positive BIGINTs; unknown fields/capabilities and coerced booleans/revisions are rejected. Allowances require finite expiry and source IDs. Validity cannot extend more than3600 seconds beyond evaluation; evaluation cannot be more than15 seconds in the future. An expired late snapshot may be stored but cannot authorize execution.

Ingestion and reservation admission share the existing tenant advisory transaction lock, including the first projection insert. Revision smaller than current returns `STALE`200 without mutation. Equal revision and identical normalized payload returns `REPLAY`200 without refreshing `synced_at` or validity. Equal revision with contradictory content returns `AI_ENTITLEMENT_SOURCE_CONFLICT`409. A larger revision replaces the projection only; it never modifies operational configuration, usage, execution or conversation history.

## Execution order and expiry

Authenticated service request → tenant projection → purchased package model/token policy and provider checks → token budget reservation → one provider call → existing reconciliation.

The shared `ExecutionService` checks entitlement before model selection, then checks again under the tenant lock before execution insertion and reservation. Missing/false/future/expired grants return safe `AI_ENTITLEMENT_DENIED`403. At `now >= effective_until`, admission denies even if no new Platform sync has arrived. Denial creates zero executions/reservations, invokes zero providers, and changes no usage counters. There is no separate Tenant operational enabled flag; package/entitlement denial and provider disable remain fail-closed, while budget exhaustion remains429.

This boundary covers grounded assistant, provider-backed recommendation explanation, engagement analysis and Event Planning. Deterministic lexical matching/ranking, context projection and ingestion remain zero-provider operations and do not require this allowance. Cached advisory replay paths which make no provider call do not create a new provider entitlement. In-flight work admitted before an expiry/revocation may finish and reconcile its actual usage; no network call holds an ORM transaction or tenant advisory transaction lock.

Event Planning keeps local Company smart context, the existing strict EventPlanProposal schema, strict output validation and advisory-only behavior; ordered package failover applies only to provider availability failures. Entitlement changes/renewals never reset daily/monthly usage or conversation/execution history. Development Ollama seed configures the operational provider only; it does not create entitlement. Apply an authoritative Platform snapshot before using provider-backed development tenants.

Deploy both migrations and the dedicated public trust/key pin, configure Platform's private destination, then run its bounded bootstrap/periodic operator. See [Platform operator procedure](../../platform-tenant-service/docs/AI-ENTITLEMENT-SYNC.md). Scheduling failures cause expired grants to deny safely; monitor reconciliation coverage before expiry. Production Swagger/OpenAPI/ReDoc policy remains404.

## Deployment inputs and readiness

The external `ai.env` must preserve `ConnectionStrings__DefaultConnection` (AI-owned normal role), `AI_IAM_ISSUER`, `AI_IAM_AUDIENCE`, existing exact `AI_ALLOWED_SERVICE_SUBJECTS`, and existing public key ring. Add exactly `platform-tenant-service`, its dedicated public `kid`/`public_key_path` entry in `AI_IAM_TRUSTED_KEYS_JSON`, and matching `AI_PLATFORM_ENTITLEMENT_KEY_ID`. Mount public files read-only under `/run/secrets`; never include the Platform private key. Safe templates are under [deploy/ai-entitlements](../../../deploy/ai-entitlements/); copy and complete them outside Git.

Apply migration explicitly with the targeted Compose `run --rm ai-migrate` operator before starting the API. Production never silently migrates on startup. Development Ollama inputs stay explicit (`DevelopmentSeed__Enabled`, `AI_DEV_OLLAMA_ENABLED`, base URL, model and tenant UUID); these configure operational execution only and never seed Platform entitlement. Production requires the existing private HTTPS transport and externally provisioned operational/provider configuration.

Scheduler interval defaults30 seconds with complete keyset continuation, target all-tenant revisit30–60 seconds and lease120 seconds. See the [migration, scheduling, monitoring and key rotation commands](../../platform-tenant-service/docs/AI-ENTITLEMENT-SYNC.md#deployment-configuration-and-explicit-migrations). AI `/health/ready` checks its owned DB and remains independent of a particular tenant's grant. A missing/expired grant returning403 is an authorization result, not global readiness failure. If all grants expire, inspect sidecar health/log completions, TLS, public key path, issuer/audience and exact kid pin; never bypass entitlement or manufacture a local grant. Fresh sync restores access only if Platform currently grants it.


## Package model priority extension

Migration `e91ac042f773` adds nullable JSONB `ai_entitlement_projections.ai_models` and a
bounded-array CHECK. Snapshot `ai_models` is either NULL for a legacy package or an ordered
list of at most 8 distinct `{provider_code, model_code}` references. It is covered by the
existing signed snapshot, revision fence, admission lock and expiry lease. Same-revision
reordered/changed policy conflicts; a newer revision cannot alter/erase a non-NULL policy
for the same immutable source PlanVersion. A different purchased version may supply a new
policy. Stale/replay snapshots never extend expiry or reset usage.

After entitlement and purchased package policy checks, selection walks the ordered policy,
checks catalog presence, CHAT kind, enabled model/provider, supported adapter, safe base URL
and resolvable secret reference, and selects the first eligible model before a provider call.
NULL denies execution until a valid package policy is synced. [] or no eligible model yields AI_MODEL_NOT_CONFIGURED before
execution/reservation/provider I/O. Tenant default selection cannot override a package list.
The selected model is checked against the latest policy again under the admission lock.
Provider failures (timeout/network, HTTP 401/403/408/429/5xx) may advance to the next
eligible model in that same purchased list. Each candidate is attempted at most once;
no health probe runs during execution. HTTP 400/other non-retryable failures, malformed
successful responses, strict business/output validation, cancellation, authorization,
quota or persistence failures never cause another generation call. There is no legacy Tenant default fallback. Identical application messages and response schema are
used for every attempt under one execution/idempotency claim; the final model is recorded.

Before another attempt, the admission lock rechecks entitlement, purchased token policy,
model allowance and available token budget. Explicit generation rejection reuses the
existing reservation. Timeout/network/408/5xx may have spent tokens: reserve additional
estimated input + bounded output before trying another model. The reservation accumulates
in the original admission's daily/monthly UTC windows, including a boundary crossing.
Terminal accounting charges uncertain attempts conservatively plus final provider usage;
accounting_source is ESTIMATED_RESERVATION if any estimate is included. Execution token
fields describe the final returned completion, while usage counters include failed-attempt
estimates. Crash/stale recovery charges the accumulated reservation and never resumes
failover. No new quota tables or columns are needed.
Purchased output/day/month limits apply; existing usage and reservations are preserved.

Super Admin connection probes go through Platform's private admin bridge. Provider test
GETs normalized `/v1/models`; model test also checks its exact provider model name. Timeout,
TLS/auth/redirect/invalid-body errors return safe codes without credentials/raw upstream body.
No chat/embedding completion or token reservation is made. An HTTP metadata success does
not assert generation compatibility or content quality. Both root and `/v1` base URLs are
normalized once for probes and completions.

Matching ranking remains deterministic (no model). Existing provider-backed explanations,
assistant, engagement analysis and event planning use this shared selection policy. No B2B
workflow adapter was introduced in this change.


## Package token policy and statistics

AI migration f30b98e176a4 adds nullable JSONB ai_token_policy to the existing signed entitlement
projection, with an object-type CHECK. Fields: max_output_tokens, daily_total_token_budget,
monthly_total_token_budget. NULL means policy unavailable, not unlimited; a validated object with
null fields is an explicit unlimited package ceiling. Zero denies further usage. Missing model
or token policy fails closed. No legacy AiTenantConfiguration lookup is part of execution,
reservation or failover. The historical table is retained without deleting any old data.
Platform exports the purchased PlanVersion quotas AI_OUTPUT_TOKENS / AI_TOKENS_PER_DAY /
AI_TOKENS_PER_MONTH. A newer revision cannot mutate a non-NULL policy for the same PlanVersion.
The gRPC extension ai_token_policy_json requires token_policy_applied acknowledgement, with
secure REST fallback for older receivers. Existing service authentication/pins remain unchanged.

Private GET /internal/ai/admin/statistics returns all-time model execution groups and total
final-accounted reservation tokens. Tenant token-usage also includes these groups, without
requiring a configuration or current grant. It remains Tenant-filtered and read-only. Final
execution tokens and conservative reservation accounting are different metrics; unknown failed
attempts are never falsely attributed to a final model. No provider request is issued by a
statistics read. Per-Tenant configuration GET/PUT routes and command/query handlers are removed.
