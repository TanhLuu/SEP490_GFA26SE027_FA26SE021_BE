# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY contracts/grpc/ contracts/grpc/
COPY services/notification-service/ services/notification-service/
RUN dotnet restore services/notification-service/BizConnect.Notification.sln
RUN dotnet publish services/notification-service/src/BizConnect.Notification.API/BizConnect.Notification.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
# HTTPS listener is enabled only by the optional external-certificate Compose override.
EXPOSE 8080 8081
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.Notification.API.dll"]
