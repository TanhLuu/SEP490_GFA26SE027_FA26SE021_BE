# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Build.targets ./
COPY building-blocks/ building-blocks/
COPY contracts/grpc/ contracts/grpc/
COPY services/billing-payment-service/ services/billing-payment-service/
RUN dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
RUN dotnet publish services/billing-payment-service/src/BizConnect.BillingPayment.API/BizConnect.BillingPayment.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "BizConnect.BillingPayment.API.dll"]

