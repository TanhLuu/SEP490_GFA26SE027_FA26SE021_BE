# BizConnect Backend Monorepo

Nine microservices: eight .NET 8 services and a Python/FastAPI AI placeholder.
A separate Ocelot .NET 8 API Gateway routes HTTP requests; it is not a business service.
Every .NET service owns a solution, four Clean Architecture layers, two test projects and a Dockerfile.
No root solution, shared domain entities, cross-service ProjectReference, or business logic is included.

## Structure

```text
gateway/
  BizConnect.Gateway.sln
  src/BizConnect.Gateway/
    Program.cs
    ocelot.json
    appsettings.json
    BizConnect.Gateway.csproj
    Dockerfile
services/
  iam-service/
  platform-tenant-service/
  company-membership-service/
  community-event-service/
  b2b-networking-service/
  billing-payment-service/
  notification-service/
  insights-audit-service/
  ai-service/
contracts/
  events/
  api/
deploy/
  postgres/init/01-create-databases.sql
  .env.example
  docker-compose.yml
Directory.Build.props
.dockerignore
.gitignore
README.md
```

Each .NET service contains:
```text
BizConnect.<Service>.sln
src/
  BizConnect.<Service>.API/
  BizConnect.<Service>.Application/
  BizConnect.<Service>.Domain/
  BizConnect.<Service>.Infrastructure/
tests/
  BizConnect.<Service>.UnitTests/
  BizConnect.<Service>.IntegrationTests/
Dockerfile
.dockerignore
README.md
```

## Services and routes

| Service | Database | Database role | Docker published port | Gateway prefix |
| --- | --- | --- | --- | --- |
| IAM | iam_db | iam_user | 5100 | /iam |
| PlatformTenant | platform_tenant_db | platform_tenant_user | 5101 | /platform-tenant |
| CompanyMembership | company_membership_db | company_membership_user | 5102 | /company-membership |
| CommunityEvent | community_event_db | community_event_user | 5103 | /community-event |
| B2BNetworking | b2b_networking_db | b2b_networking_user | 5104 | /b2b-networking |
| BillingPayment | billing_payment_db | billing_payment_user | 5105 | /billing-payment |
| Notification | notification_db | notification_user | 5800 | /notification |
| InsightsAudit | insights_audit_db | insights_audit_user | 5107 | /insights-audit |
| AI (placeholder) | ai_db | ai_user | - | Not routed yet |

Gateway local development uses `https://localhost:5000` (HTTPS launch profile).
Docker uses HTTP `5000:8080`. For example, `/iam/api/system/info` forwards to IAM
`/api/system/info`, and `/iam/health` forwards to IAM `/health`.
Gateway `/health` reports its own process health.
Direct IAM Development and Swagger use HTTPS `https://localhost:5100`.
Local Ocelot targets IAM over HTTPS `localhost:5100`; Compose overrides the scheme to HTTP and target to `iam-service:8080`.
Docker publishes IAM on HTTP `localhost:5100`; local IAM and Docker share the host port and run separately.
All service health endpoints are liveness checks, not database readiness checks.
Gateway forwards Authorization and X-Correlation-ID; downstream services authorize requests.
Public `/notification/api/internal/*` paths return 404 before proxying.
CORS uses exact configured origins with an empty default; the frontend origin is not defined yet.
Gateway rate limiting and downstream timeout overrides are opt-in configuration facilities;
production business numeric values are not defined. Rate limiting defaults disabled.
Automatic retries, circuit breakers and Swagger aggregation are not implemented.
Local downstreams use HTTPS on the develop port sequence 5100-5107 by the current user decision.
Start scaffolds with external `--urls https://localhost:<port>` in Development; no service launch profiles are defined.
Docker uses HTTP service DNS on port 8080. This branch still
contains only downstream scaffolds; their source is not imported or updated.
See [Gateway documentation](gateway/README.md) for evidence and current test results.

## Service boundaries

- Domain has no framework dependencies.
- Application references Domain.
- Infrastructure references Application and Domain.
- API references Application and Infrastructure.
- UnitTests reference Domain and Application; IntegrationTests reference API and Infrastructure.
- Each solution contains only its own projects. Gateway has no service project references.
- Each service accesses only its own database. No cross-database queries, cross-service foreign keys,
  shared DbContexts, or references to another service's Domain.
- Future communication uses HTTP APIs, integration events or owned read projections.
  Contracts contain integration schemas, never database entities.

## Existing postgres-pgvector container (current local setup)

The local `deploy/.env` contains the admin password supplied for the existing container.
It is ignored by Git. Service accounts retain their separate development credentials;
APIs never use the PostgreSQL superuser. All nine service databases have been initialized
in the existing container. Local API Development settings connect to localhost:5432.

To run APIs and gateway in Docker against this existing database container:

```powershell
docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f deploy/docker-compose.external.yml up --build -d
```

The override uses postgres-pgvector:5432 on the external bizconnect-local Docker network and disables the managed PostgreSQL service
unless the managed-db profile is explicitly enabled. Keep postgres-pgvector running.
Do not enable managed-db while that container occupies port 5432.
The base Compose file remains available for a separate, fresh PostgreSQL 18 setup.
Do not copy .env.example over your configured .env.

## PostgreSQL 18 and Docker

Compose runs one `postgres:18` container with nine independent service databases.
Each database has a dedicated non-superuser owner. PUBLIC database access is revoked;
services do not receive the PostgreSQL admin credential.
The admin-only `postgres` maintenance database and PostgreSQL templates also exist.
No business schema, EF migrations or startup database creation is included.

From the repository root:

```powershell
Copy-Item deploy/.env.example deploy/.env
docker compose --env-file deploy/.env -f deploy/docker-compose.yml up --build -d
docker compose --env-file deploy/.env -f deploy/docker-compose.yml down
```

Copy the example only if `deploy/.env` does not already exist. The example values are local
development placeholders. Supply real credentials outside source control for other environments.
PostgreSQL is exposed only on `127.0.0.1:5432`; Gateway is on 5000;
API host mappings are 5100-5107 except Notification on 5800.
AI has a database reserved but no container or gateway route.

PostgreSQL 18 stores data in the named `postgres18-data` volume mounted at
`/var/lib/postgresql`. Init SQL runs only when the volume is empty.
Changing init SQL or environment passwords does not modify an already initialized cluster.
Existing PostgreSQL 16 volumes are not reused or deleted; migrate existing data explicitly if needed.

## Build and test

Install a .NET SDK that can target net8.0, and .NET/ASP.NET Core 8 runtimes.
NuGet access is required for the initial restore.

```powershell
dotnet restore gateway/BizConnect.Gateway.sln
dotnet build gateway/BizConnect.Gateway.sln --no-restore
dotnet test gateway/BizConnect.Gateway.sln --no-build
```

These commands target Gateway only: one production project and one xUnit test project,
with controlled downstreams independent of IAM/Notification implementations.
The eight scaffold services have their own solutions and tests. `scripts/verify.ps1`
is not present in this base checkout; it cannot be used as a current verification command.

## Run APIs and gateway directly

Start PostgreSQL alone if database access is needed:

```powershell
docker compose --env-file deploy/.env -f deploy/docker-compose.yml up -d postgres
dotnet run --project services/iam-service/src/BizConnect.IAM.API --launch-profile BizConnect.IAM.API
```

In another terminal:

```powershell
dotnet dev-certs https --trust
dotnet run --project gateway/src/BizConnect.Gateway --launch-profile https
Invoke-RestMethod https://localhost:5000/health
```

IAM requires its [local secrets configuration](services/iam-service/README.md#local-development-secrets).
Direct IAM Swagger: `https://localhost:5100/swagger/index.html`; health: `https://localhost:5100/health`.
The profile binds HTTPS `localhost:5100` for Swagger and Gateway routing. If needed, trust the standard
ASP.NET Core development certificate with `dotnet dev-certs https --trust`; do not commit certificates.
Frontend uses the Gateway base URL `http://localhost:5000/iam` for IAM routes.
Run IAM through Visual Studio/CLI or Docker at a time: both execution modes use host port 5100.

Start other APIs on their listed ports as needed. Local `ocelot.json` targets localhost;
Compose overrides downstream hosts and ports using environment configuration.
Service Development settings match the default credentials in .env.example. If you customize
passwords, also set `ConnectionStrings__DefaultConnection` when running an API directly.
Swagger is available directly at scaffold APIs' `/swagger` in Development; Gateway has no Swagger UI.
HTTPS redirection is opt-in through `HttpsRedirection__Enabled=true` after configuring TLS.

References: [Ocelot setup](https://ocelot.readthedocs.io/en/24.0/introduction/gettingstarted.html)
and [PostgreSQL official image](https://hub.docker.com/_/postgres).

