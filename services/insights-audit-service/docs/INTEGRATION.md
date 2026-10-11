# Insights integration contract and limits

## Identity and scope

End users present the same IAM RS256 token through Gateway. Insights verifies pinned RSA trust, issuer/audience/kid/lifetime and the session-shaped token, then calls IAM `api/accounts/me` and `api/accounts/me/permissions` with the original token and correlation. No authority comes from X-Role/X-Tenant/X-Permission. IAM outage yields 503; revoked/invalid identity yields 401; insufficient role/permission/scope yields 403. No cached authorization fallback.

Only current SUPER_ADMIN, tenant ASSOCIATION_ADMIN with MFA, or explicitly granted CUSTOM tenant roles can report. BUSINESS_OWNER gains no administrative reporting access. Finance is a separate permission. Four new IAM catalog permissions are custom-assignable at PLATFORM/TENANT scope; this does not automatically create a staff role or assignment. Tenant URL scope is route-bound, never overridden by a query parameter. SuperAdmin platform reports do not implicitly union every tenant's private evidence.

## Owner-private read contract

Six owners expose GET `api/internal/insights/snapshot` and GET `api/internal/insights/evidence`. Gateway blocks those paths. They use a dedicated independent machine scheme: fixed subject/service `insights-audit-service`, RS256 >=2048-bit pinned key, exact owner audience, `insights.read`, UUID jti, bounded token lifetime and signed `tenant` UUID (or PLATFORM for IAM/Platform global reads). No end-user token conversion. Only Insights holds the external private key; owners receive public trust.

Snapshot query: tenantId when scoped, start/end UTC midnight for one day. Rows contain producer/code/tenant, typed dimension, numeric value and period/capture times. Evidence query: tenantId, allowlisted channel, original UUID `after`, size <=100. The response carries a bounded items list and next cursor. No arbitrary metadata bag, raw SQL/query language or public ingest API exists.

| Owner | Metrics | Evidence channels / actual source |
| --- | --- | --- |
| Company | ACTIVE, SUSPENDED, CREATED membership; active tier breakdown | membership-history; actual immutable MembershipHistory identity/type/time/actor |
| Community | created events, confirmed registrations, attendance, published content, survey response counts | event-created and attendance; no response contents, ballots or voter identity |
| B2B | needs, opportunities, connected connections, meetings, outcomes | connection-history / meeting-history, scoped through explicit tenant contexts existing at history time; no private messages, files or contract values |
| Billing | PAID/unpaid invoice counts; successful PAYMENT allocation amounts | invoice-history, minimized status/time; actor unavailable is SYSTEM; no provider payload, refund or revenue inference |
| Platform | ACTIVE tenants/current ACTIVE subscriptions | tenant-history, original tenant/actor/status/time |
| IAM | no speculative metric | allowlisted existing immutable outbox security/admin evidence; only declared tenant scopes, no raw secret-bearing payload |

Current-state metrics are captured only for the current day; past current-state gauges are not reconstructed from today's state. Daily flow counts sum across observed periods; gauges select latest observed capture per dimension. CapturedAt is source database transaction time; stale snapshots cannot replace newer ones, contradictory equal capture conflicts. Missing historical observations are not proof of zero activity. PAYMENT_COLLECTED is gross verified local payment allocations, **not** company revenue or refund-adjusted cashflow.

Evidence is pulled from existing canonical owner history/outbox rows. Source event IDs and original version/type are preserved where available; history channels have fixed v1 envelopes. There are no new business mutation paths, source migrations or broker consumers. Not every lifecycle action is covered: Community publish/cancel transitions, B2B referral/intro actions, Billing payment-actor history and all Notification delivery events are not claimed as complete audit coverage. Existing rows discarded by owner retention cannot be recovered by Insights.

## Explicit reconciliation operator

Configure Insights environment keys:

- ConnectionStrings__DefaultConnection: normal role owned insights_audit_db.
- InsightsUserAuthentication__Issuer/Audience/KeyId/PublicKeyPem: real IAM end-user trust.
- InsightsUserAuthentication__IamBaseUrl/AllowedAuthority: exact trusted HTTPS IAM authority.
- OwnerSync__Issuer/KeyId/PrivateKeyPath: dedicated external Insights machine key.
- OwnerSync__<producer>__BaseUrl/AllowedAuthority: exact owner HTTPS address/authority.
- Each owner's InsightsReadAuthentication__Issuer/KeyId/PublicKeyPem: matching dedicated machine public trust.
- Exports__Root: external writable directory, not repository or database; LifetimeMinutes defaults 60, permitted 1..10080; MaxOutstandingPerAccount defaults 10, permitted 1..1000; WorkerEnabled defaults true; PdfFontFamily defaults Arial on Windows / DejaVu Sans on Linux.

```powershell
dotnet run --project services/insights-audit-service/src/BizConnect.InsightsAudit.API -c Release --no-build -- --sync-insights --source=company-membership-service --tenant=<tenant-uuid> --start=2026-10-08T00:00:00Z --end=2026-10-09T00:00:00Z --max-pages=100
```

Use each listed producer and tenant explicitly. Only IAM/Platform allow omitted tenant. Operator mode opens no HTTP listener. Daily periods <=366 days, at most 120 metric rows per source response, evidence page100, max-pages1..10000, 512KiB response bound. It scans original UUID keysets from the beginning each run to recover late committed rows; Inbox performs durable dedup. An exhausted page limit fails SOURCE_SCAN_INCOMPLETE rather than silently asserting complete coverage. No application retry is added. The optional OwnerSyncWorker runs configured sources and tenant IDs through the same adapter; it defaults off and must be configured and monitored. Partial successful captures remain durable if a later source/page fails; rerunning is safe.

Production requires HTTPS and exact configured authority, no redirects. Development HTTP requires explicit AllowLocalHttp and loopback or the fixed owner DNS. Configure TLS/keys via external environment/secret mounts; do not write signing material into appsettings or commit it. Native source DNS and Docker container DNS differ. Existing Compose network/ports remain; Insights is optional until full integration gates pass.

## Append-only and exports

Inbox ingestion and AuditEvent insertion share a transaction; concurrent identical event replay yields one row, conflicting same event fails409. AuditEvent update/delete/truncate are rejected by PostgreSQL triggers and EF mutation guards. This protects normal DML, not a malicious database owner capable of changing DDL. No audit deletion/retention policy is guessed. Minimized typed envelopes exclude passwords, tokens, private chat, survey answers, ballots and raw provider payloads.

Exports QUEUED -> PROCESSING -> READY or FAILED run every5 seconds in a background worker. A PostgreSQL session advisory lock holds job ownership across generation; PROCESSING jobs recover after crash. Authorization and requester/tenant matching apply at queue/status/download; downloads recheck family finance permissions and current IAM authority. SHA256 and expiry are checked. Expired files are denied immediately; the worker removes them and marks EXPIRED. Filesystem failures mark FAILED, never false READY. CSV escapes formulas; XLSX uses text cells; PDF embeds supported Unicode font. Docker installs DejaVu Sans. Stored keys are generated GUIDs with closed extensions; path traversal and reparse ancestors/files are rejected. Local storage is a real external filesystem adapter, not S3/cloud storage or shared multi-host HA storage. Production workers/API require the same durable mounted directory.

Queueing exports and SuperAdmin searches through an explicit tenant route record minimized privileged-access evidence. Ordinary admin searches do not create AUDIT_SEARCH noise. The authorized admin audit route reads both platform and tenant evidence; tenant routes remain exact-tenant. SA audit exports use the same oversight query, with requester and scope checks unchanged. Outbox table is reserved infrastructure: no invented export notification is emitted. Current Notification lacks an agreed ready/failed export template contract; DEFERRED, polling works.

On admin audit reads, Insights reconciles Platform tenant-history through the existing authenticated owner adapter before querying local evidence. Requests coalesce for five seconds and reconciliation is bounded to eight seconds. Optional PageResult.synchronization reports UPDATED, UNAVAILABLE or NOT_CONFIGURED plus nullable lastSynchronizedAt. On a failed or incomplete scan, existing evidence remains readable; partial idempotent ingestion is not announced as a complete successful scan. Other owner services synchronize via the opt-in OwnerSyncWorker schedule, whose configuration is documented in docs/update/INSIGHTS-AUDIT-SIMPLIFICATION.md. No new HTTP sync/ingest endpoint, source business mutation or migration.

Admin reports and report exports support PLATFORM, MEMBERSHIP, EVENT_AND_COMMUNICATION and TRADE_PROMOTION only. PAYMENT and ENGAGEMENT remain tenant reports, and PLATFORM is not available in tenant scope. Invalid combinations return 400 REPORT_NOT_SUPPORTED_IN_SCOPE after authorization. The static Insights /api/system/info endpoint was removed; /health/live and /health/ready remain operational checks.

## AI engagement contract

The private AI-owned `engagement-risk-v1` calculation and authorized Insights adapter are implemented. Company and Community expose minimized scoped engagement metadata reads; Insights passes the strict metadata allowlist to AI, validates the structured result and persists only the latest projection. See [ENGAGEMENT.md](ENGAGEMENT.md) and AI docs/ENGAGEMENT-RISK.md for score policy, dedicated key pin, ordering and failure handling. This deterministic calculation uses no provider or private chat and triggers no business transition. Existing provider-backed qualitative engagement analysis remains unchanged.

## Verification boundaries

Current SA cleanup verification: 21 unit cases and 6 focused gRPC/refresh integration cases passed. PostgreSQL fixture suites were not run against the user's existing databases because they migrate/write fixtures; real ReportingStore scope checks used an explicit READ ONLY transaction instead. See docs/update/INSIGHTS-SA-AUDIT-CLEANUP.md for this run and its limits. No browser E2E or external payment calls were made. These read-only/runtime checks are separate evidence, not invented runner cases.

Earlier native verification used real owner APIs with isolated source-domain fixtures, signed sync, real IAM sessions/MFA/live permissions and real Gateway. Those fixtures did not prove complete public owner lifecycle or external payment settlement. Report5 preserves historical results; the earlier integration evidence below is not a fresh full-suite result for this change.

Real engagement verification uses preexisting isolated Company/Membership baseline records, then actual authorized Event creation, registration and check-in APIs. Four distinct attended events changed the actual AI score from20/HIGH through35/HIGH to80/LOW. Replay, stale T1 after T2, cross-tenant403, invalid/fake-header401, private Gateway blocking and AI outage preserving latest projection passed. This does not claim a full public Company onboarding or external LLM run.
