# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY contracts/grpc/ contracts/grpc/
COPY services/insights-audit-service/ services/insights-audit-service/
RUN dotnet restore services/insights-audit-service/BizConnect.InsightsAudit.sln
RUN dotnet publish services/insights-audit-service/src/BizConnect.InsightsAudit.API/BizConnect.InsightsAudit.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends fonts-dejavu-core && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /var/lib/bizconnect/exports && chown app:app /var/lib/bizconnect/exports
WORKDIR /app
ENV Exports__Root=/var/lib/bizconnect/exports
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.InsightsAudit.API.dll"]

