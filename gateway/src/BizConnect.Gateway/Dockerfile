# Build from the repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY gateway/ gateway/
RUN dotnet restore gateway/BizConnect.Gateway.sln
RUN dotnet publish gateway/src/BizConnect.Gateway/BizConnect.Gateway.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.Gateway.dll"]
