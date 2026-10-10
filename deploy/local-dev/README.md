# Local Development trust setup

This setup is for native Windows .NET/Visual Studio services and the Python AI
service on the same developer machine. Docker networking and Production settings
are unchanged. No database is created, migrated, cleared or queried by bootstrap.

Run once from the Backend repository root:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/local-dev/Configure-LocalDevelopment.ps1
```

The source script contains no secrets. It generates missing RSA keys outside Git,
copies only public verification material to the receiving services, and populates
the eight API projects' Development user-secrets. Existing key pairs, MFA keys,
SMTP encryption versions and unrelated secret settings are preserved. Missing or
invalid explicitly configured key files fail closed; they are not silently rotated.
Changed secrets files are backed up alongside the original file before replacement.
Do not delete these keys: stored MFA/SMTP ciphertext requires the original AES keys.

Private files are under the current user's AppData, with a current-user-only ACL:

- IAM's existing explicit paths, or `%LOCALAPPDATA%/BizConnect/IAM/DevelopmentKeys`.
- Other signing keys and AI environment: `%LOCALAPPDATA%/BizConnect/DevelopmentInfrastructure`.
- .NET settings: `%APPDATA%/Microsoft/UserSecrets/<project UserSecretsId>/secrets.json`.

User-secrets are local development storage, not an encrypted production vault.
Never copy these files into Git, reports or chat. Each teammate runs bootstrap on
their own machine; they do not need your private keys. Run again safely to verify
and reconcile the same material. Conflicting process environment overrides are
rejected rather than silently ignored. Stop old service processes and restart
after changing configuration; a running process does not reload every option.

Start each .NET service in a separate terminal, or choose the existing **https**
profile in Visual Studio. Start IAM before services that ask IAM for live authority:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/local-dev/Start-Service.ps1 -Service IAM
# Other supported names: PlatformTenant, CompanyMembership, CommunityEvent,
# B2BNetworking, BillingPayment, Notification, InsightsAudit, Gateway.
powershell -ExecutionPolicy Bypass -File deploy/local-dev/Start-Ai.ps1
```

AI uses its existing `.venv` and existing source; install its documented dependencies
first if the virtual environment is absent. Its launcher applies the external
configuration to that process only and restores the parent environment on exit.
Its default DB connection uses the configured local Platform PostgreSQL login and
the **existing** `ai_db`; an existing AI environment file's connection is preserved.
No database setup or account seeding is performed by the bootstrap operator.
Services retain their original runtime startup/seed/recovery behavior when launched.

| Component | HTTPS | HTTP |
| --- | ---: | ---: |
| Gateway | 5000 | 5001 |
| IAM | 5100 | 5101 |
| Platform | 5200 | 5201 |
| Company | 5300 | 5301 |
| Community | 5400 | 5401 |
| B2B | 5500 | 5501 |
| Billing | 5600 | 5601 |
| Notification | 5700 | 5701 |
| Insights | 5800 | 5801 |
| AI | — | gRPC 5900; API 5901 |

.NET calls remain HTTPS with certificate verification. Bootstrap trusts the
standard local .NET development certificate. Python AI uses the existing explicit
Development loopback-HTTP exception, with its callers configured consistently;
Production remains HTTPS-only. This does not weaken token/signature validation.

The operator connects 20 RSA S2S trust edges, IAM end-user public trust and the two
independent email-producer credentials. Platform uses JWKS; other user-token
consumers retain their current static public PEM contracts. No public/private API
routes or business rules are modified. Optional workers, payment-provider
credentials, SMTP configuration and AI provider/budgets/entitlements are not
automatically activated or granted. Correct authentication does not guarantee a
business operation is allowed.

`/health/live` and `/health/ready` can be checked after startup. Readiness still
requires each existing service database/schema and its enabled dependencies; this
operator does not claim that these dependencies have been started or migrated.
