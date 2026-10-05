# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props ./
COPY contracts/grpc/iam/v1/association_admin_access.proto contracts/grpc/iam/v1/
COPY services/platform-tenant-service/ services/platform-tenant-service/
RUN dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
RUN dotnet publish services/platform-tenant-service/src/BizConnect.PlatformTenant.API/BizConnect.PlatformTenant.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.PlatformTenant.API.dll"]

