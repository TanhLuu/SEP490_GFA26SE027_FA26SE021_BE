# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY contracts/grpc/ contracts/grpc/
COPY services/platform-tenant-service/ services/platform-tenant-service/
COPY services/company-membership-service/contracts/package-capabilities.json services/company-membership-service/contracts/package-capabilities.json
COPY services/community-event-service/contracts/package-capabilities.json services/community-event-service/contracts/package-capabilities.json
COPY services/insights-audit-service/contracts/package-capabilities.json services/insights-audit-service/contracts/package-capabilities.json
COPY services/ai-service/contracts/package-capabilities.json services/ai-service/contracts/package-capabilities.json
COPY services/b2b-networking-service/contracts/package-capabilities.json services/b2b-networking-service/contracts/package-capabilities.json
RUN dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
RUN dotnet publish services/platform-tenant-service/src/BizConnect.PlatformTenant.API/BizConnect.PlatformTenant.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM build AS migration-build
RUN dotnet tool install --tool-path /tools dotnet-ef --version 8.0.8
# Factory requires a syntactically valid address to build metadata; no connection
# is opened and no credential is baked into the bundle.
RUN ConnectionStrings__DefaultConnection="Host=unused.invalid;Database=platform_tenant_db;Username=platform_tenant_user" /tools/dotnet-ef migrations bundle --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --configuration Release --output /app/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.PlatformTenant.API.dll"]

# Explicit operator image; normal API startup never applies migrations.
FROM runtime AS migrate
COPY --from=migration-build --chown=app:app /app/efbundle /app/efbundle
ENTRYPOINT ["/app/efbundle"]

# Keep the default Docker build an API image.
FROM runtime AS final

