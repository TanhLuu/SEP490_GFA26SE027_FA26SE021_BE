# InsightsAudit Service

- Responsibility: Insights, reporting projections and audit records.
- Database: `insights_audit_db` (exclusive ownership).
- Technology: .NET 8, ASP.NET Core controllers, EF Core 8, PostgreSQL 18.
- Status: foundation only; business behavior is not implemented.

## Layers

Domain contains domain code only, with no framework dependencies.
Application references Domain. Infrastructure references Application and Domain.
API composes Application and Infrastructure.
UnitTests reference Domain and Application; IntegrationTests reference API and Infrastructure.
No project or database dependencies on other services are permitted.

## Local commands

Run from this service directory:

```powershell
dotnet restore BizConnect.InsightsAudit.sln
dotnet build BizConnect.InsightsAudit.sln --no-restore
dotnet test BizConnect.InsightsAudit.sln --no-build
dotnet run --project src/BizConnect.InsightsAudit.API -- --environment Development --urls http://localhost:5107
```

Endpoints: `/health`, `/api/system/info`, and `/swagger` (Development only).
The health endpoint is a process liveness check and does not check PostgreSQL.
Tests require no running database.
Development credentials are local placeholders. In other environments set
`ConnectionStrings__DefaultConnection` through environment variables or a secret store.
No startup database creation or migrations run. HTTPS redirection is opt-in via
`HttpsRedirection__Enabled=true` when TLS is configured.

## Docker

Run from the repository root:

```powershell
docker build -f services/insights-audit-service/Dockerfile -t bizconnect-insights-audit .
```

The build context is the repository root to include Directory.Build.props.
The image builds only this service and listens on port 8080.
The root .dockerignore controls this build context.

