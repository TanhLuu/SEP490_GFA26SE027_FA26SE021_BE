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

Authenticated service request → tenant projection → AI operational configuration/model/provider checks → token budget reservation → one provider call → existing reconciliation.

The shared `ExecutionService` checks entitlement before model selection, then checks again under the tenant lock before execution insertion and reservation. Missing/false/future/expired grants return safe `AI_ENTITLEMENT_DENIED`403. At `now >= effective_until`, admission denies even if no new Platform sync has arrived. Denial creates zero executions/reservations, invokes zero providers, and changes no usage counters. Operational `is_enabled=false` remains a separate deny; existing budget exhaustion remains429.

This boundary covers grounded assistant, provider-backed recommendation explanation, engagement analysis and Event Planning. Deterministic lexical matching/ranking, context projection and ingestion remain zero-provider operations and do not require this allowance. Cached advisory replay paths which make no provider call do not create a new provider entitlement. In-flight work admitted before an expiry/revocation may finish and reconcile its actual usage; no network call holds an ORM transaction or tenant advisory transaction lock.

Event Planning keeps local Company smart context, the existing strict EventPlanProposal schema, exactly one provider call per admitted execution, no retry/fallback and advisory-only behavior. Entitlement changes/renewals never reset daily/monthly usage or conversation/execution history. Development Ollama seed configures the operational provider only; it does not create entitlement. Apply an authoritative Platform snapshot before using provider-backed development tenants.

Deploy both migrations and the dedicated public trust/key pin, configure Platform's private destination, then run its bounded bootstrap/periodic operator. See [Platform operator procedure](../../platform-tenant-service/docs/AI-ENTITLEMENT-SYNC.md). Scheduling failures cause expired grants to deny safely; monitor reconciliation coverage before expiry. Production Swagger/OpenAPI/ReDoc policy remains404.
