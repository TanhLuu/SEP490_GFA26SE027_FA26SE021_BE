# Integration tests

Integration tests run the real service code against a disposable PostgreSQL 18/pgvector container. They never use the
application databases and never call PayOS, FCM, SMTP or a commercial model.

```powershell
# One service (iam, platform-tenant, company-membership, billing-payment, community-event,
# b2b-networking, notification, insights-audit, gateway, ai) or All.
powershell -NoProfile -ExecutionPolicy Bypass -File tests/integration/run-integration.ps1 -Service iam
powershell -NoProfile -ExecutionPolicy Bypass -File tests/integration/run-integration.ps1 -Service ai -Python services/ai-service/.venv/Scripts/python.exe
```

The runner starts a container labelled `bizconnect.purpose=integration`, passes its admin connection in
`BIZCONNECT_IT_ADMIN` (application name `bizconnect-it`), writes TRX/JUnit, logs and `summary.json` to
`.artifacts/tests/integration/<run>/`, and removes only the container it created.

Shared helpers live in `tests/shared/Integration` and are linked into every .NET integration project by
`Directory.Build.targets`: `IsolatedDatabase<TContext>` (creates `it_<guid>` and applies migrations), `ServiceHost`
(the real API pipeline with background workers stopped) and `SystemSeedCommand` (runs `<api> system-seed`).

## Cases

Each case carries its code in `DisplayName` (Python: the docstring), the same code as `Report5_Test Report.xlsx`.

| Test Report sheet | Cases | Project / file |
|---|---|---|
| Feature 1 Association feature access | IT-PLATFORM-004, 005 | PlatformTenant `FeatureSettingsTests` |
| Feature 2 Feature permission governance | IT-IAM-004 | IAM `FeaturePermissionTests` |
| Feature 3 Association notices | IT-COMMUNITY-003, 004 | CommunityEvent `NoticeTests` |
| Feature 4 Member non-renewal classifier | IT-AI-004, 005; IT-INSIGHTS-004, 005; IT-IAM-005 | ai `test_engagement_models.py`; InsightsAudit `EngagementFlagTests`; IAM `AlertRecipientTests` |
| Feature 6 Accounts, sign-in and sessions | IT-IAM-001…003; IT-GATEWAY-001, 002 | IAM `SignInTests`; Gateway `GatewayTests` |
| Feature 7 Support requests and association records | IT-PLATFORM-001…003 | PlatformTenant `SupportRequestTests` |
| Feature 8 Company registration and membership | IT-COMPANY-001…003 | CompanyMembership `MembershipPaymentTests`, `IndustryCatalogTests` |
| Feature 9 Invoices, PayOS payments and receiving accounts | IT-BILLING-001…004 | BillingPayment `PaymentSettlementTests`, `InvoiceIsolationTests`, `ReceivingAccountTests` |
| Feature 10 Community content, voting and events | IT-COMMUNITY-001, 002 | CommunityEvent `ContentVotingTests` |
| Feature 11 B2B networking and measurement units | IT-B2B-001…003 | B2BNetworking `NetworkingTests` |
| Feature 12 Notifications | IT-NOTIFY-001…003 | Notification `InAppNotificationTests`, `SystemEmailSeedTests` |
| Feature 13 Reports and audit | IT-INSIGHTS-001…003 | InsightsAudit `ReportExportTests` |
| Feature 14 AI service persistence and access | IT-AI-001…003 | ai `test_execution_persistence.py`, `test_service_identity.py` |

39 cases: 32 for the eight .NET services, 2 for the Gateway and 5 for the AI service. A new case takes the next number
of its service and must be added to the matching Test Report sheet.
