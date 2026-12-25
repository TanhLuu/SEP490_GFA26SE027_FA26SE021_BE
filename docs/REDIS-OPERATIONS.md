# Redis integration and operations

## Ownership

PostgreSQL remains authoritative for authentication, revocation, RBAC, membership,
payments/webhooks, conversation history, monthly AI question/analysis allowances, audit, durable
recommendations, document versions/tombstones and indexed vectors. RabbitMQ/outbox and
file storage keep their existing roles. Redis loss cannot authorize an operation.

Two independent Redis instances are configured in `deploy/docker-compose.redis.yml`:

| Instance | Purpose | Memory policy | Persistence |
|---|---|---|---|
| cache | Disposable DTOs, AI query vectors/history/ranking | allkeys-lru | disabled |
| control | Generation markers, distributed abuse counters, SignalR channels/metrics | noeviction | AOF every second |

Logical Redis databases are not memory/eviction isolation. Do not put control keys on an
evicting cache instance. A control outage switches enabled distributed rate limits to
per-instance windows with the same limit: with one instance the limit is unchanged, with N
instances each enforces it on its own share of the traffic. Requests are never let through
unlimited and the platform does not return 503 because Redis is down. AOF is not the
financial/security system of record.
SignalR Pub/Sub has no delivery history; clients reconnect and reload messages/notifications
from their authorized APIs. Backplane is isolated by environment and application channel.

## Actual cache locations

| Service | Data | Default retention |
|---|---|---|
| AI | query embedding batches, bound to live selected model/package | existing query-cache setting, 300 seconds |
| AI | recent history snapshot after ownership/lifecycle + DB message count check | 300 seconds |
| AI | ranking payload, current candidate/unit/model manifest + exclusions | 120 seconds |
| B2B | measurement unit read DTOs after live role checks | 120 seconds |
| Company | SA industry/document-type lists; anonymous landing display DTOs | 120 / 30 seconds |
| Platform | applicant plan list, public tenant-site display | 30 seconds |
| Community | public event/article landing display | 30 seconds |
| Billing | SA association revenue report DTO, after live SA authorization | 15 seconds |
| Insights | scoped report DTO, after live permissions | 30 seconds |
| IAM | login-session validity (account, security stamp, idle time, device); never roles or permissions | 30 seconds |
| IAM/Gateway/Notification | enabled distributed abuse counters | existing policy windows |
| B2B/Notification | optional SignalR backplane | transient Pub/Sub |

Web/Mobile keep existing API/SSE/SignalR behavior; neither stores Redis credentials or
connects to Redis. Mobile has no SA
surface, and its existing wire DTOs are unchanged. Preserve its loading label `Đang trả lời`.

## Invalidation and consistency

.NET read entries include environment, service, scope, feature, request digest and random
generation markers. EF committed-save/transaction interceptors rotate the service generation
for both API and background writes. Successful non-GET HTTP writes provide a second invalidation
hook for raw commands. Old in-flight writes only populate the old, unreachable generation.
Read-only or unrelated committed transactions can conservatively invalidate more entries.
This favors correctness/simplicity over maximum hit rate; refine by entity only after measuring.
EF saves that only touch integration plumbing (`OutboxMessage`, `InboxMessage`, `DeliveryAttempt`)
do not invalidate, so background dispatch loops no longer reset every cached read. Explicit
transactions still invalidate on every commit, because raw SQL and bulk updates inside them are
invisible to the change tracker. Synchronous EF hooks record the write and rotate the generation
in the background instead of blocking the request thread.

Writes committed while Redis control is unreachable are counted, not lost: the first read after
Redis recovers rotates the generation before reading any entry, so this instance never serves a
pre-outage value for data it changed. Other instances keep the TTL bound described below.

IAM login sessions use their own generation. Every write to an account, credential, security stamp,
session or device replaces it before and after the commit, so logout, revocation, a password change
or an account lock applies to the next request. If Redis misses such a write, this IAM instance
ignores cached sessions and reads PostgreSQL until a new generation is stored. With several IAM
instances, one that did not see the write is bounded by the 30-second TTL.

If a process crashes after DB commit before invalidation, or control Redis is unavailable,
.NET DTOs have bounded staleness up to the configured TTL. Live authorization still runs on
every request; registration capacity/payment/check-in decisions never use these DTOs. Public
scheduled starts/ends and time-dependent pricing may also be reflected up to that TTL later.
Do not use display-cache DTOs for purchase price acceptance or entitlement admission.

AI checks current source/model manifests and allowed document sets. Redis cache is a hot payload layer, not a replacement for these guards.
Document purge rotates the tenant generation and removes tenant payload keys from Redis after
removing authoritative rows. Redis cleanup failure is reported as retryable deletion failure.
Writers check generation before/after publication. Manual cache reset is logical invalidation;
old generation bytes expire by TTL. Durable tombstones remain in PostgreSQL. Existing PG advisory locks and
transaction guards continue to serialize conversation turns.

Assistant answers are never shared or reused between members. Existing token budget policy remains in force on misses.
Cache hits avoid the provider call, but still have authorization/DB/network cost. Redis does
not accelerate an uncached LLM generation or guarantee reasoning accuracy.

## Local setup

Generate two random hex secrets of at least 32 characters in an untracked env file outside
the repository, using the keys in `deploy/redis.env.example`.

```powershell
docker compose -p bizconnect-redis --env-file <private-env-file> -f deploy/docker-compose.redis.yml up -d --wait
./deploy/local-dev/Configure-Redis.ps1 -SecretsFile <private-env-file> -EnableDistributedRateLimits -EnableSignalRBackplane
```

The configuration script stores a protected `redis.environment.json` in the existing
LocalApplicationData/BizConnect/DevelopmentInfrastructure directory. Local service launchers
load it, then restore environment variables when they exit. Restart through `Start-Ai.ps1`
and `Start-Service.ps1` to activate changes. Running `dotnet run` directly does not load this
file automatically; use equivalent untracked env/user-secrets settings if preferred.

AI migration `a21e7d640b98` added `ai_cache_resets`; `f4a8c2d6e917` removed it together with the manual SA cache reset.
Review the current migration revision first; do not apply unrelated pending migrations blindly.
The existing migration `7c84d2a109ef` has a driver compatibility fix: LOCK and DO execute as
separate prepared commands in the same transaction, with the original nonempty-data guard kept.

For all-Docker deployments, compose the existing base/completed/external overrides as usual,
then append `docker-compose.redis.yml` and **last** `docker-compose.redis-services.yml`.
The service overlay assumes the protected same-host private Docker network. Remote production
Redis requires TLS, per-service ACL credentials/namespaces, protected secret injection and
appropriate backup/access controls. The local cache/control password pair is not an ACL policy
for an untrusted multi-operator production installation. No Redis public Gateway route exists.
Configure session affinity when required by the chosen SignalR transport/load-balancer setup.

## Configuration

.NET, environment variables use `__` for `:`:

- `Redis:Cache:Enabled`, `Redis:Control:Enabled`: defaults false.
- `Redis:Cache:Connection`, `Redis:Control:Connection`: never logged/returned.
- `Redis:RateLimits:Enabled`, `Redis:SignalR:Enabled`: independently opt-in.
- `Redis:Sessions:Enabled` (IAM only, needs control Redis), `Redis:Sessions:Seconds` (1..300, default 30).
- `Redis:KeyPrefix` (default bizconnect), `Redis:TimeoutMilliseconds` (50..3000, default 500).
- `Redis:AllowInsecure`: explicit protected-private-network opt-in for Production without TLS.
- `Redis:Cache:Durations:<feature>`: 0 disables an individual read cache; max 3600 seconds.
  Features: `measurement-units`, `industries`, `document-types`, `public-landing`, `public-events`,
  `public-articles`, `public-plans`, `tenant-sites`, `revenue-reports`, `reports`.

The demo server (`deploy/compose.server.yml`) enables sessions for IAM and read caches for Company
Membership and Community Event only. Set those `Enabled` values to `"false"` to turn them off.

Python AI:

- `AI_REDIS_CACHE_ENABLED`, `AI_REDIS_CACHE_URL`, `AI_REDIS_CONTROL_URL`.
- `AI_REDIS_KEY_PREFIX`, `AI_REDIS_TIMEOUT_SECONDS` (default .25), `AI_REDIS_ALLOW_INSECURE`.
- `AI_REDIS_FAILURE_COOLDOWN_SECONDS` (default 5), `AI_REDIS_MAX_VALUE_BYTES` (default 524288).
- `AI_REDIS_HISTORY_SECONDS` (0..3600), `AI_REDIS_MATCHING_SECONDS` (0..3600).
- Provider credentials, connection endpoints and memory/eviction settings are deployment-owned.

## Monitoring and failure behavior

.NET Meter `BizConnect.Redis` is exported with the service metrics (OpenTelemetry → Prometheus):
`bizconnect_redis_operations_total{service, operation, outcome}` with outcome `hit`, `miss`,
`coalesced` (served by another request's in-flight load) or `error`, and
`bizconnect_redis_duration_milliseconds`. Labels are the service key prefix and the fixed feature
name only. Hit rate of a feature over 1 hour:
`sum(increase(bizconnect_redis_operations_total{outcome="hit",operation="industries"}[1h])) /
sum(increase(bizconnect_redis_operations_total{outcome=~"hit|miss",operation="industries"}[1h]))`.
Measure this before tuning or removing a read cache. AI SA status has transient shared hit/miss/write counters and
separate process-local error count. These are not exact token-savings measurements. Existing
durable AI execution statistics continue to report provider/token usage.

Cache failures use a bounded cooldown (5 seconds) and original DB/provider source. When the
cooldown ends exactly one request probes Redis; the others keep using the source until that probe
succeeds or fails, so a long outage does not add a timeout to every request every 5 seconds. Writes
during the cooldown do not wait for Redis. Concurrent misses of the same .NET entry share one
source load per process (each caller receives its own copy), so a cold or unreachable cache does
not multiply database work. The AI cache does not coalesce in process. Source/business errors are never
swallowed as cache misses. Enabled distributed rate counters fall back to per-instance windows
(`RATE_LIMITED`, 429, Retry-After) while control is unreachable. Existing local limiters remain
additional per-process protection. AI readiness stays 200 when DB is ready but cache is degraded;
it reports `cache: degraded`. Normal disabled Redis deployments retain prior health bodies.

### Availability

Cache and control run as one instance each, which suits the single-host deployment: losing either
degrades speed, never correctness or availability (see above). SignalR Pub/Sub has no delivery
history; clients reconnect and reload messages/notifications from their authorized APIs, so a
backplane outage delays realtime delivery without losing data. Add a replica with Redis Sentinel or
a managed Redis service only when a service runs on more than one host; until then a replica adds
operations work without removing the single host as the failure point.

## Rollback and cleanup

Disable cache, backplane or distributed limits independently in deployment configuration,
then restart affected services. This restores pre-Redis paths and existing local rate limits.
Do not flush control Redis or remove PostgreSQL history to roll back. Keep the audit table.
Only the newly introduced Redis containers/volume belong to this feature; do not remove
existing PostgreSQL, RabbitMQ or Ollama containers. Never use FLUSHALL in operational scripts.

Full ORM migration suites run only against explicitly disposable test databases. The Redis
tests use randomized key prefixes and delete only their own namespaces. CI runs actual Redis
cache/counter tests and a two-server SignalR delivery test. Test/deployment credentials must
stay outside Git. Root changes are applied only after hash comparison against the preserved
pre-task baseline, retaining unrelated/concurrent changes.
