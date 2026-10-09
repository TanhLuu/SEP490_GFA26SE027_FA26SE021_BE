# Gateway FE integration

Use `https://localhost:5000` with the native HTTPS profile, or
`http://localhost:5001` with the local Docker deployment. See the canonical
[route and deployment matrix](../README.md). Public families: `/iam`,
`/platform-tenant`, `/company-membership`, `/billing-payment`, `/notification`.
Community/Event, B2B and Insights remain configured optional families. AI is
internal only; there is no browser `/ai` family.

Obtain real IAM access tokens via `/iam/api/auth/login` and the required MFA flow.
Forward `Authorization: Bearer <accessToken>` to protected services. IAM session,
role, scope and business permissions are resolved downstream; client headers
X-Role/X-Tenant/X-Permission never grant authority and Gateway removes them.

Configure the actual frontend origin through `Cors__AllowedOrigins__0`; the
Gateway default approves no origin. Docker smoke used `http://localhost:5173`
as an explicit fixture origin; this is not a hardcoded production default.
CORS methods: GET/POST/PUT/PATCH/DELETE/OPTIONS. Headers: Authorization,
Content-Type, Accept, X-Correlation-ID, Idempotency-Key. Credentials are disabled;
use bearer authentication with `credentials: 'omit'`. Preflight is local.

Provide `X-Correlation-ID` to preserve one request-chain ID. Provide the existing
downstream Idempotency-Key/clientRequestId contract where needed; keys are forwarded
unchanged and are never regenerated. Gateway performs no application retry.
Do not retry a payment/mutation automatically based on a network failure.
Downstream 400/401/403/404/409 and ProblemDetails remain intact. A missing connection
can return Gateway 502 and a transport timeout 503.

Platform applicant registration and `initial-billing/invoice` / `payment-intents`
routes work before AA ACTIVE. Ordinary tenant workspace still needs a current
ACTIVE subscription and ACTIVE tenant. Expired subscription returns 403 while
subscription/support/export recovery remains controlled by downstream rules.
Client payment return must not mark payment verified or activate Platform.

MoMo IPN route is `/billing-payment/api/billing/momo/ipn`; Billing verifies its
signature and publishes the committed financial result. Never send raw financial
source creation requests from the client. All family `/api/internal/**` and
`/internal/**` paths return 404, including Notification delivery and AI endpoints.

Gateway has no Swagger document. Development downstream docs are available under
family prefixes; Production docs are disabled. For setup, certificates, exact
ports and service-owned authority, use [README](../README.md).
