# Gateway runbook

Integration branch: `integration/completed-services-gateway`, based on completed
services commit `0668a17`, merged Gateway ref `origin/feature/implementation_Gateway`
(`60b116c`). Do not push as part of local verification. Canonical configuration,
ports, routes and deployment requirements are in [README](../README.md).

1. Select external secrets/env files and owned databases. Do not overwrite existing
   local env files or migrate an arbitrary shared database.
2. Validate `deploy/docker-compose.yml` plus `deploy/docker-compose.completed-services.yml`
   with `docker compose ... config --quiet`. Use Compose 2.24+.
3. Run normal-role service migration operators on fresh owned databases. Platform
   uses `services/platform-tenant-service/ops/Initialize-OwnedDatabase.ps1` with
   external `PLATFORM_TENANT_DATABASE_CONNECTION` and an explicit EnvironmentName.
4. Start completed services. Gateway uses Docker DNS on HTTP 8080 and host 5000.
   Cross-service IAM/Billing live authorization requires configured trusted HTTPS,
   separate RSA keys and RabbitMQ credentials/bindings. Company uses its existing
   strict IAM loopback contract through the private TLS byte relay.
5. Check Gateway `/health`, `/health/live`, `/health/ready` and each completed backend
   `/health` / `/health/ready`. Billing has no `/health/live` alias; AI health is
   checked privately. Inspect restart counts and host port collisions.
6. Run all completed-service suites with their documented disposable DB inputs.
   Platform needs `platform_tenant_db_test`, Notification needs
   `NOTIFICATION_TEST_DB_CONNECTION` for notification_db/notification_user.
   Company RabbitMQ workflows need the built current Billing probe via
   `COMPANY_PHASE6_BILLING_PROBE` and current images under their existing fixture tags.
7. Obtain a real IAM token via Gateway, test protected Platform access, invalid token,
   fake privilege headers, expiry gate, internal-route denial, correlation/idempotency
   preservation and meaningful downstream errors. See [route guide](GATEWAY-ROUTE-TEST-GUIDE.md).
8. Optional onboarding proof uses no real money: signed local MoMo fixture, Billing
   committed result, RabbitMQ, automatic Platform provisioning, AA activation.
9. Remove only task-owned fixtures and their exact certificate trust entry. Keep
   existing PostgreSQL/Ollama/user containers and secrets untouched.

Unfinished Community/Event and B2B retain routes but are not smoke dependencies;
optional profiles do not affect Gateway process readiness. No AI entitlement work
belongs to Gateway integration. Do not reinterpret an old scaffold test report as
current completed-services runtime evidence.
