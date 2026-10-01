# Platform & Tenant Service

Owns platform plans and immutable plan-version snapshots, association registration,
tenant onboarding/workspace/lifecycle, subscription terms, effective entitlements,
usage snapshots, scoped support and export metadata. Phase 7 is the final API baseline.

Domain → Application → Infrastructure → API; .NET 8, EF Core, PostgreSQL.
Only `platform_tenant_db` is owned here. No IAM/Billing/other-service database access.

## Run and verify

From repository root, configure connection/JWT settings through environment or secret store:

```powershell
dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
dotnet build services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-restore
dotnet test services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-build
dotnet ef database update --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure
dotnet run --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- --environment Development --urls http://localhost:5101
```

Swagger: `http://localhost:5101/swagger` (Development only).
Gateway routes prepend `/platform-tenant`. Health: `/health/live`, `/health/ready`, `/health`.
Readiness includes the owned database. No automatic migration or production data seeding.

## Configuration

| Key (environment uses double underscores) | Purpose/default |
|---|---|
| ConnectionStrings:DefaultConnection | Required PostgreSQL connection; never committed |
| Jwt:Issuer / Audience / SigningKey | Required runtime token validation configuration |
| Jwt:SigningAlgorithm | HS256 by default |
| Jwt:AccountIdClaim / RoleClaim / TenantIdClaim / PermissionClaim | sub / role / tenant_id / permission |
| Jwt:SuperAdminRole | SUPER_ADMIN |
| TenantDefaults:Timezone / Locale | Asia/Ho_Chi_Minh / vi-VN |
| IamGrpc:Address / TimeoutSeconds | Runtime integration endpoint / 10 seconds |
| OutboxProcessor:Enabled | false; controls IAM dispatcher only |
| OutboxProcessor:BatchSize / PollingDelaySeconds | 20 / 10 |
| OutboxProcessor:MaxRetryCount / BaseRetryDelaySeconds / MaxRetryDelaySeconds | 8 / 5 / 900; bounded exponential retry |
| SubscriptionTransition:Enabled | false; controls effective-time term transitions |
| SubscriptionTransition:PollingSeconds / BatchSize | 30 / 50; bounds 1..3600 / 1..500 |
| HttpsRedirection:Enabled | false; enable with configured TLS |

Initial provisioning starts the first subscription period at activation time. Renewal/change
periods preserve planned dates and require both verified payment and effective time.
Worker delay can leave no current subscription temporarily; query handlers do not activate terms.
AutoRenew remains false; automatic renewal invoice scheduling is not implemented.
END_OF_TERM cancellation does not refund.

## API and QA documentation

- [Frontend contract](../../contracts/api/PLATFORM_TENANT_API_FOR_FE.md)
- [Swagger test guide and 40 representative Report 5 cases](PLATFORM_TENANT_SWAGGER_TEST_GUIDE.md)
- [OpenAPI snapshot](../../contracts/api/platform-tenant.openapi.json)
- [Invoice-request event contract](../../contracts/events/billing/PlatformSubscriptionInvoiceRequested.v1.md)

Refresh the OpenAPI snapshot by setting `PLATFORM_TENANT_OPENAPI_OUTPUT` to the local
artifact path and running `ContractAuditTests.PublicContract_ContainsSubscriptionsAndNoTrustedCallbacks`.
Registration/support array routes remain compatible; paged alternatives are available.
New subscription list endpoints always use the paged envelope.

## Release dependencies

- PostgreSQL connection absent at delivery: migrations/model generated and checked;
  physical schema/FK/JSONB/index/concurrency execution still unverified.
- IAM skeleton lacks production Account/Role/TenantAssignment/JWT issuance and preparation/
  activation gRPC server. Resource-server/client boundary and test adapters exist.
- Billing skeleton lacks invoice request transport/payment consumer. Billing Outbox messages
  remain PENDING and never enter the IAM dispatcher.
- Tenant export storage provider: NOT CONFIGURED / integration required. Metadata,
  state machine, storage abstraction and test fake exist.
- Refund/reconciliation, proration, automatic renewal scheduling, restart-after-expiry
  purchase flow and cross-service export are not implemented here.
- Legacy large array endpoints should be retired through an agreed versioning change;
  use paged routes for new frontend work.

Do not label the service production-ready until real dependency/database verification is complete.

