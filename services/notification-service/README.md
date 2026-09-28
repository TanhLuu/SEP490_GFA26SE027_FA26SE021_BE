# Notification Service

- Responsibility: Notification delivery and preferences.
- Database: `notification_db` (exclusive ownership).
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
dotnet restore BizConnect.Notification.sln
dotnet build BizConnect.Notification.sln --no-restore
dotnet test BizConnect.Notification.sln --no-build
dotnet run --project src/BizConnect.Notification.API -- --environment Development --urls http://localhost:5106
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
docker build -f services/notification-service/Dockerfile -t bizconnect-notification .
```

The build context is the repository root to include Directory.Build.props.
The image builds only this service and listens on port 8080.
The root .dockerignore controls this build context.

