# Gateway route test guide

Native HTTPS `https://localhost:5000`; local Docker HTTP `http://localhost:5000`.
Use real IAM tokens for business checks; controlled Gateway tests only prove proxy
behavior. No public AI route exists. See [canonical matrix](../README.md).

| Check | Request | Expected |
|---|---|---|
| Gateway process | GET /health, /health/live, /health/ready | 200 without optional backends |
| IAM login/MFA | POST /iam/api/auth/login plus IAM MFA flow | Real RS256 session-only token |
| Applicant | POST /platform-tenant/api/association-registrations | Verified account can create draft; no ACTIVE AA required |
| Workspace | GET /platform-tenant/api/tenants/{id}/profile | Live IAM + scope + ACTIVE tenant/current subscription required |
| Invalid/tampered token | Same route with bad bearer and fake privilege headers | 401 |
| Fake admin claim | Valid applicant token plus X-Role: SUPER_ADMIN | Admin route remains 403 |
| Expired subscription | Workspace GET/PUT with otherwise valid session | 403; controlled recovery APIs retained |
| Initial billing | Owner registration initial-billing APIs | Invoice/payment launch before AA ACTIVE |
| MoMo callback | POST /billing-payment/api/billing/momo/ipn | Billing signature verification; no direct Platform callback |
| Financial context | Own invoice and authorized payment APIs | Token/scope/source snapshot retained |
| Internal routes | /{family}/api/internal/** or /{family}/internal/**; /internal/ai/** | 404; no downstream machine call |
| Errors | Validation/missing/conflict resource | Original 400/404/409 ProblemDetails/status/body |
| Headers | X-Correlation-ID and Idempotency-Key | Exact downstream values; no replacement |
| Forwarding spoof | X-Forwarded-Authorization/Host, Forwarded, fake role/tenant/permission | Removed; configured destination/token unchanged |
| Unsafe mutation retry | Controlled failing/slow POST | One downstream request; no application retry |
| CORS | Exact configured origin preflight | Local 204; no wildcard credentials |
| Optional rate limiter | Exhaust test-only bucket, then signed callback path | Browser 429; callback still reaches Billing |
| Production docs | /{family}/swagger/v1/swagger.json, swagger/index.html, redoc | 404 |

```powershell
dotnet build gateway/BizConnect.Gateway.sln
dotnet test gateway/BizConnect.Gateway.sln --list-tests
dotnet test gateway/BizConnect.Gateway.sln
```

Source Gateway suite before merge: 19 cases. Integrated suite: 20 cases (5 unit,
15 integration/system), all passing. Completed service counts measured separately:
IAM 43, Platform 18, Billing 19, Company 21, Notification 25, AI 28. No fail/skip.
Tests requiring PostgreSQL or external fixture tools must execute with the exact
isolated inputs documented by the owning service; skipped cases are not a DB PASS.
