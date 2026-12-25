# Redis read caches

No Web/Mobile client connects directly to Redis. IAM keeps login-session validity there for at
most 30 seconds and drops it on every revocation; roles and permissions are never cached.
AI caches expire by TTL and are invalidated when their sources change; there is no manual
SA cache status or reset API.

## Read-cache boundaries

.NET read caches contain DTO snapshots only. Existing live authorization runs before cache
lookup. Native transaction/row constraints and payment/token idempotency stay in PostgreSQL.
Only AI matching ranking payloads are cached, not recommendation run identities; every request
still uses current candidate exclusions and publishes a separately persisted run.

Measurement-unit list now uses an immutable read DTO with the same JSON properties as before
(including ID, code, name, active flag, version and timestamps); domain private setters are
not bypassed to deserialize a cached entity. Web/Mobile wire contracts are unchanged.
