# Local service ports

| Component | Native HTTPS | Native HTTP / Docker published HTTP |
| --- | ---: | ---: |
| Gateway | 5000 | 5001 |
| IAM | 5100 | 5101 |
| PlatformTenant | 5200 | 5201 |
| CompanyMembership | 5300 | 5301 |
| CommunityEvent | 5400 | 5401 |
| B2BNetworking | 5500 | 5501 |
| BillingPayment | 5600 | 5601 |
| Notification | 5700 | 5701 |
| InsightsAudit | 5800 | 5801 |

AI uses separate private listeners: gRPC5900 (`AI_GRPC_PORT`), HTTP API5901. Start its HTTP API with `python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header`. gRPC remains disabled until explicitly configured. TLS keys/certificates are supplied externally; HTTPS AI clients require a TLS-enabled API on5901. Plaintext is allowed only through the existing explicit Development options; this cleanup does not enable them.

Native .NET `https` profiles bind both ports; `http` profiles bind only the HTTP port. Start with `dotnet run --launch-profile https` for existing HTTPS/gRPC callers. Trust the normal local development certificate; no certificate-validation bypass is introduced. Configuration still requires the existing external credentials/trust.

Gateway loads `ocelot.json` (container DNS, HTTP8080), then the optional `ocelot.{Environment}.json`, then environment variables/command-line overrides. `ocelot.Development.json` uses the native HTTPS ports. Container deployments keep service-name DNS and internal HTTP8080; base Compose publishes the HTTP host ports. Do not run native and Docker listeners on the same host ports concurrently. Production has no local Gateway destinations. AI private APIs/gRPC remain blocked from public Gateway access.

Database5432, RabbitMQ, Ollama11434 and frontend5173 are independent infrastructure ports and unchanged. Test-only ephemeral ports and unreachable test destinations are not service listeners.
