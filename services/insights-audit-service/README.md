# Insights & Audit Service

Implemented audit evidence, fixed metric projections, authorized reports, asynchronous exports and private AI-owned engagement scoring. The core and real AI engagement integration are verified; deployment still requires external trust/configuration and explicit reconciliation scheduling.

.NET 8, ASP.NET Core, MediatR 12.5, EF Core 8 and PostgreSQL. Four independent layers, no cross-service ProjectReference or database access. Owned `insights_audit_db`: 8 business tables / 86 columns / one initial migration. Source adapters query each owner's private HTTP API; those owners read only their own database.

## Run and verify

From repository root, inject the normal owned connection through the environment or a secret store, then run the explicit operator:

```powershell
dotnet build services/insights-audit-service/BizConnect.InsightsAudit.sln -c Release
dotnet run --project services/insights-audit-service/src/BizConnect.InsightsAudit.API -c Release --no-build -- database-migrate
dotnet run --project services/insights-audit-service/src/BizConnect.InsightsAudit.API -c Release --no-build -- --urls https://localhost:5800
# INSIGHTS_TEST_DB_CONNECTION must identify a disposable normal-role owned DB.
dotnet test services/insights-audit-service/BizConnect.InsightsAudit.sln -c Release
```

API startup does not migrate. The migration operator also seeds the 20 controlled catalog definitions with stable IDs and an advisory lock; reruns do not duplicate rows. Capture retains deterministic registration as a fallback, never arbitrary metric codes. No credentials or private keys are checked in.

Local Gateway prefix `/insights-audit/{path}` forwards to `https://localhost:5800/{path}`; Docker downstream is `insights-audit-service:8080`, host port 5800. Configure trusted TLS for native operation. Existing Gateway internal-path blocking applies. AI internal routes remain private. The completed-services Compose still treats Insights as optional until final gates pass.

`/health/live` checks the process; `/health/ready` and `/health` check owned DB connectivity and presence of the eight tables. Development Swagger only; Production Swagger/OpenAPI/ReDoc return 404. Controller surface: 18 paths / 18 operations; health endpoints are additional. The unused static `/api/system/info` endpoint was removed; it did not measure readiness.

## Public routes

All routes require genuine IAM identity and live authorization. Tenant prefix is `/api/insights/tenants/{tenantId}`; SuperAdmin prefix is `/api/admin/insights`.

SA reports now include optional tenant breakdowns and observed-window trends on the existing report endpoint. Gauge totals use the latest state per tenant; recaptured flow windows are counted once. Tenant report responses do not include platform breakdowns. No schema or endpoint was added. See [SA platform statistics](../../docs/update/SA-PLATFORM-STATISTICS.md) for scope, UI drill-down and data limits.

| Method | Suffix | Permission / behavior |
| --- | --- | --- |
| GET | `/reports/{code}` | INSIGHTS_REPORT_READ; PAYMENT uses INSIGHTS_FINANCIAL_READ; PLATFORM is SuperAdmin only |
| GET | `/audit` | INSIGHTS_AUDIT_READ; admin reads platform and tenant evidence, tenant route remains exact-tenant; bounded filters/paging |
| POST | `/report-exports` | INSIGHTS_EXPORT plus report/finance permission; 202 QUEUED |
| POST | `/audit-exports` | INSIGHTS_EXPORT plus INSIGHTS_AUDIT_READ; 202 QUEUED |
| GET | `/report-exports/{id}` or `/audit-exports/{id}` | Current export permission, matching requester and scope |
| GET | `/report-exports/{id}/download` or `/audit-exports/{id}/download` | Recheck current family/finance permission, requester/scope, READY, checksum and expiry |
| GET | tenant-only `/engagement` | INSIGHTS_REPORT_READ, paging and optional exact LOW/MEDIUM/HIGH `riskLevel` |
| POST | tenant-only `/engagement/{companyId}/analyze` | INSIGHTS_REPORT_READ; private owner metadata ? AI calculation ? latest reporting projection |

Fixed codes: MEMBERSHIP, EVENT_AND_COMMUNICATION, TRADE_PROMOTION, PAYMENT, ENGAGEMENT, PLATFORM. Admin reports support PLATFORM and synchronized tenant aggregates MEMBERSHIP, EVENT_AND_COMMUNICATION, TRADE_PROMOTION. PAYMENT and ENGAGEMENT require tenant scope; PLATFORM is not a tenant report. Unsupported combinations return 400 REPORT_NOT_SUPPORTED_IN_SCOPE after authorization. Periods are UTC half-open intervals, maximum 366 days. Audit pages at most 100, reports/exports at most 5000 rows. Unsupported codes/filters reject; absent observations report NOT_AVAILABLE. ENGAGEMENT reports latest AI-owned scores with LATEST_AI_PROJECTION, or NOT_AVAILABLE without observations; it does not reconstruct historical trends.

Authorized admin audit reads refresh Platform tenant lifecycle evidence using the existing authenticated owner adapter, coalescing requests for five seconds and bounding reconciliation to eight seconds. The optional `synchronization` field reports UPDATED, UNAVAILABLE or NOT_CONFIGURED with the last successful time. Failures retain existing evidence. Other producers still synchronize through the scheduled worker; this field does not certify their freshness. Tenant audit reads do not trigger global synchronization. No new public ingest endpoint or schema changes.

See [integration contract](docs/INTEGRATION.md) for source mappings, deployment trust, reconciliation, export safety and known gaps.

See [engagement integration](docs/ENGAGEMENT.md) and the AI service ENGAGEMENT-RISK.md for the explicit deterministic score policy, additive AI migration and dedicated private trust. Insights keeps its original eight-table schema.
