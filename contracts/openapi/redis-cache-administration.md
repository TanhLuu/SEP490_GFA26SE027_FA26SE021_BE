# SA AI cache administration

Public routes are Gateway paths under `/platform-tenant/api/admin/platform/ai`.
Both controller and application service require live authenticated `SUPER_ADMIN`.
No Web/Mobile client connects directly to Redis. No session/RBAC response is cached.

## GET `/cache?tenantId=<optional UUID>`

Returns `enabled`, `available`, `hits`, `misses`, `writes`, `errors`, `processErrors`,
`statisticsScope` (`all` or `tenant`). Counters are transient operational statistics;
they are not billing, token accounting, or proof of model accuracy. Errors are process
local (`processErrors`); cross-process hit/miss/write counters are stored in control Redis.
No key names, prompts, payloads, endpoints, passwords or tokens are exposed.

## POST `/cache/reset?tenantId=<optional UUID>`

Body: `{ "requestId": "<nonempty UUID>" }`.
The Backend injects the current SA account ID; client-supplied actor identity is not used.
Returns `{ "cleared": true, "tenantId": "<UUID or null>", "requestId": "<UUID>" }`.
The same request ID with a different actor or scope is rejected with 409.
Unknown tenant returns 404. AA/Business are forbidden before downstream dispatch.

Rotates the selected tenant/global AI cache generation and deletes the corresponding
PostgreSQL shared-answer cache rows. Expired generation data is unreachable and expires
by its original TTL; reset is logical invalidation, not immediate byte erasure. Document
purge also scans/unlinks its tenant payload keys; a Redis cleanup outage returns a retryable
deletion failure. Its tombstone remains durable in PostgreSQL.
Cache resets are audited in `ai_cache_resets` (request ID, tenant, SA, timestamp).
Original documents, vector indexes, conversations, payment state and token usage are kept.
Retries with the same ID return the recorded successful reset without rotating again.
Redis unavailable while enabled returns 503; no false success is reported.

Internal equivalents (only trusted Platform admin service key):
`GET /internal/ai/admin/cache?tenant_id=...` and
`POST /internal/ai/admin/cache/reset` with `request_id`, `actor_account_id`, `tenant_id`.

## Read-cache boundaries

.NET read caches contain DTO snapshots only. Existing live authorization runs before cache
lookup. Native transaction/row constraints and payment/token idempotency stay in PostgreSQL.
Only AI matching ranking payloads are cached, not recommendation run identities; every request
still uses current candidate exclusions and publishes a separately persisted run.

Measurement-unit list now uses an immutable read DTO with the same JSON properties as before
(including ID, code, name, active flag, version and timestamps); domain private setters are
not bypassed to deserialize a cached entity. Web/Mobile wire contracts are unchanged.
