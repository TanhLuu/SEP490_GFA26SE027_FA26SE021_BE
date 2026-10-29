# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY contracts/grpc/ contracts/grpc/
COPY services/b2b-networking-service/ services/b2b-networking-service/
RUN dotnet restore services/b2b-networking-service/BizConnect.B2BNetworking.sln
RUN dotnet publish services/b2b-networking-service/src/BizConnect.B2BNetworking.API/BizConnect.B2BNetworking.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
RUN mkdir -p /app/App_Data/PrivateMessageFiles && chown app:app /app/App_Data /app/App_Data/PrivateMessageFiles
USER app
ENTRYPOINT ["dotnet", "BizConnect.B2BNetworking.API.dll"]

