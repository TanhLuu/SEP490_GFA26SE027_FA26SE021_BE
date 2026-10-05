# Platform & Tenant Swagger Test Guide

## PT-06 / PT-07 supplement — 2026-10-03

Tenant API policy requires authentication; the application authorizer then checks the
operation permission and signed tenant scope **before resource lookup**. It does not query IAM.
Unknown permission identifiers are denied. Request bodies cannot override tenant scope.
SUPER_ADMIN retains its existing bypass on tenant APIs. ASSOCIATION_ADMIN in the matching
tenant retains all baseline permissions below even without permission claims (transitional
compatibility). Other/custom roles require explicit repeated `permission` claims plus the
matching `tenant_id`. Admin-only catalog, lifecycle and override APIs remain SUPER_ADMIN-only.
Support changes here concern authorization only, not its workflow or history.

| Tenant operation | Required permission |
|---|---|
| GET profile / PUT profile | TENANT_PROFILE_READ / TENANT_PROFILE_UPDATE |
| GET branding / PUT branding | TENANT_BRANDING_READ / TENANT_BRANDING_UPDATE |
| GET settings / PUT generic setting | TENANT_SETTING_READ / TENANT_SETTING_UPDATE |
| GET entitlements | TENANT_FEATURE_READ |
| GET feature-settings / PUT feature preference | TENANT_FEATURE_CONFIGURE |
| GET quotas / GET usage | TENANT_QUOTA_READ / TENANT_USAGE_READ |
| GET subscription lists/current/detail | TENANT_SUBSCRIPTION_READ |
| POST subscription renew/change-plan/cancel | TENANT_SUBSCRIPTION_MANAGE |
| GET support requests/list/page/detail | TENANT_SUPPORT_READ |
| POST support request / POST cancel request | TENANT_SUPPORT_CREATE / TENANT_SUPPORT_CANCEL |
| GET exports/list/detail / POST export request | TENANT_EXPORT_READ / TENANT_EXPORT_REQUEST |

Feature response rules:

- `platformEnabled` = current plan baseline plus effective SuperAdmin override.
- `tenantEnabled` = explicit BOOLEAN preference, otherwise **true**.
- `operationalEnabled` = tenant ACTIVE AND platformEnabled AND tenantEnabled.
- Legacy `isEnabled` remains equal to platformEnabled for backward compatibility.
  Clients deciding whether a feature can operate must use operationalEnabled.
- `source` remains PLAN or OVERRIDE and describes entitlement, not preference.
  Existing overrideId/effectiveFrom/effectiveTo metadata remains unchanged.
- Preferences use only existing TenantSetting: `feature.<canonical FeatureDefinition.Code>.enabled`,
  ValueType BOOLEAN and string value `"true"` or `"false"`. Reads/activation create no rows.
- Generic PUT settings rejects the entire reserved `feature.` namespace with 400,
  case-insensitively after trimming. Dedicated feature API is the only API writer.
- Dedicated PUT requires exact, case-sensitive canonical code; it never creates a feature.
  Tenant must be ACTIVE, including when operated by SuperAdmin. Enabling without entitlement
  is 409. Disabling is allowed even when entitlement is currently false, preserving an explicit
  opt-out if entitlement later returns. No plan, override or business data is modified/deleted.
- Key length and sensitive-key guards of TenantSetting still apply (120 characters total;
  the reserved prefix/suffix leaves at most 104 characters for a configurable feature code).
- Non-ACTIVE tenant reads are allowed and operationalEnabled is always false.
  If there is no effective ACTIVE subscription, the plan baseline is false for inspection;
  pending/future subscriptions are not promoted into entitlement. ACTIVE tenants without an
  effective subscription retain the existing 409 behavior. Malformed legacy preference rows
  resolve disabled; do not treat arbitrary old values as grants.

### GET /api/tenants/{tenantId}/feature-settings

Authorization: TENANT_FEATURE_CONFIGURE + tenant scope, or the transitional/admin rules above.
No request body. Returns 200 with EffectiveEntitlementsResponse, using the same expanded
feature DTO as GET entitlements. Errors: 401, 403, 404, 409.

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantOperational": true,
  "evaluatedAt": "2026-10-03T00:00:00Z",
  "features": [{
    "featureId": "44444444-4444-4444-8444-444444444444",
    "code": "VOTING",
    "name": "Voting",
    "isEnabled": true,
    "platformEnabled": true,
    "tenantEnabled": false,
    "operationalEnabled": false,
    "source": "PLAN",
    "overrideId": null,
    "effectiveFrom": null,
    "effectiveTo": null
  }]
}
```

### PUT /api/tenants/{tenantId}/feature-settings/{featureCode}

Authorization: TENANT_FEATURE_CONFIGURE + tenant scope, or the transitional/admin rules above.
Request (enabled is required and must be a JSON boolean):

```json
{
  "enabled": false
}
```

Returns 200 with the updated EffectiveFeatureResponse (one item, no envelope).
400: invalid body or unsupported setting key; 401: unauthenticated;
403: missing permission/wrong tenant; 404: unknown or noncanonical feature code;
409: non-ACTIVE tenant, missing active subscription, denied entitlement, or write conflict.

### PT-06 / PT-07 verification scenarios

Use test-host claims for automation; no IAM role/permission database fixture is needed.
Verify own-tenant association admin can read without explicit permissions, custom staff can
configure only with TENANT_FEATURE_CONFIGURE and matching tenant_id, and both wrong-scope
and missing-permission requests return 403 before disclosing resource existence. For example:

```json
{
  "title": "Access denied",
  "status": 403,
  "detail": "The authenticated account does not have access to this tenant."
}
```

Toggle an entitled feature false/true and verify platformEnabled never changes. Verify a
denying override cannot be bypassed, an allowing override supplies entitlement even if the
plan baseline is false, and SUSPENDED tenants are not operational and cannot mutate preference.
A denied enable returns:

```json
{
  "title": "Resource conflict",
  "status": 409,
  "detail": "The platform entitlement does not allow enabling this feature."
}
```

Try generic settings with feature.VOTING.enabled (also mixed case/whitespace): expect 400
and no new row. Check plan/override values and history remain intact after preference changes.
No tables, migrations, IAM records, custom-role APIs or revocation semantics are added.

## 1. Prerequisites

Phase 7 baseline, reviewed 2026-10-01. Start from repository root with .NET 8 SDK, restored packages and reachable PostgreSQL configured through the process environment/secret store.
Required settings: `ConnectionStrings__DefaultConnection`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey`.
The documentation intentionally contains no database credential, signing key or actual token.

```powershell
dotnet restore services/platform-tenant-service/BizConnect.PlatformTenant.sln
dotnet ef database update --project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure --startup-project services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure
dotnet run --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- --environment Development --urls http://localhost:5101
```

Direct Swagger: `http://localhost:5101/swagger`; OpenAPI: `/swagger/v1/swagger.json` (Development only).
Direct API base: `http://localhost:5101`. Gateway routes prepend `/platform-tenant` to the same path; inspect gateway host/port in your deployment.
Check `/health/live` then `/health/ready`. No automatic startup migration or business seed data is performed.

Real PostgreSQL verification for this delivery: **NOT RUN — ConnectionStrings__DefaultConnection absent**.
Migration generation/model checks and SQLite integration tests do not prove PostgreSQL FOR UPDATE/JSONB/concurrent execution. This is a production verification blocker.

## 2. Test accounts/tokens

Use three legitimately issued IAM-compatible tokens:

| Token | Claims/permission |
|---|---|
| Super Admin | role=SUPER_ADMIN, valid sub UUID |
| Applicant | authenticated with valid sub; owns the created registration |
| Tenant admin | role=ASSOCIATION_ADMIN, valid sub, tenant_id matching the fixture tenant |

No public token generator is provided. IAM currently has no production token issuance or account/tenant-role source of truth.
Automated tests use `PlatformTenantWebApplicationFactory` with a test JWT signer and test IAM adapter; those are not runtime API endpoints.
For manual Swagger, obtain valid tokens from the team's approved development IAM/token process once available. Do not paste a fabricated token or copy a test secret into deployed configuration.
The deferred account-status boundary reports verification unavailable; current optional registration checks do not constitute a verified IAM account.

## 3. Swagger Authorize

Open Authorize, paste only the access token into the Bearer security field, click Authorize and Close.
Swagger supplies the `Bearer ` prefix. Re-authorize when changing role or tenant.
A 401 means token validation failed; a 403 usually means wrong role or tenant claim. Claims in request JSON cannot replace JWT claims.

## 4. Test order

Use actual IDs from responses. Dates in example bodies are fixtures: change them to a valid current/future UTC timestamp.
Keep one ACTIVE fixture for subscription tests. Execute Step 18 before final close in Step 17, or use a second tenant for Step 18; a CLOSED fixture must reject renew/change.

### STEP 1 — Feature/quota definitions

SUPER_ADMIN: POST `/api/admin/platform/features` with code/name/description/status=ACTIVE, and POST `/api/admin/platform/quotas` with code/name/unit/description.
Expect 201; copy featureId and quotaId. GET corresponding lists to verify.
Request/response examples and all field constraints appear in section 5 below and in the FE contract.

### STEP 2 — Platform plan

SUPER_ADMIN POST `/api/admin/platform/plans`:
```json
{"code":"QA_PLAN","name":"QA Plan","description":null,"status":"ACTIVE"}
```
Expect 201; copy planId. Repeating the same code is a conflict.

### STEP 3 — PlanVersion

SUPER_ADMIN POST `/api/admin/platform/plans/{planId}/versions`:
```json
{
  "versionNo":1,
  "priceAmount":500000,
  "currency":"VND",
  "billingPeriod":"MONTHLY",
  "effectiveFrom":"2026-10-01T00:00:00Z",
  "effectiveTo":null,
  "features":[{"featureId":"44444444-4444-4444-8444-444444444444","isEnabled":true}],
  "quotas":[{"quotaId":"55555555-5555-4555-8555-555555555555","limitValue":1000}]
}
```
Replace IDs with Step 1 values; effectiveFrom must be selectable for the next operations.
Expect 201; copy planVersionId. Applicant GET `/api/platform/plans` and `/{planId}` sees selectable version/price.
PlanVersion price/mappings cannot be edited through an update endpoint.

### STEP 4 — Registration draft

Applicant POST `/api/association-registrations`:
```json
{
  "legalName":"QA Association",
  "shortName":"QA",
  "contactEmail":"contact@example.test",
  "contactPhone":null,
  "addressText":null,
  "representativeName":"QA Representative",
  "representativeEmail":"representative@example.test",
  "requestedPlanVersionId":"33333333-3333-4333-8333-333333333333"
}
```
Replace planVersionId. Expect 201, status DRAFT. Copy associationRegistrationId as registrationId.
GET `/api/association-registrations/mine/page?page=1&pageSize=20` verifies ownership/pagination.
Optional documents use metadata/ObjectKey; this API does not upload binary files.

### STEP 5 — Submit

Applicant POST `/api/association-registrations/{registrationId}/submit`, no body.
Expect 200 and SUBMITTED. Selected version must still be selectable.

### STEP 6 — Review

SUPER_ADMIN GET `/api/admin/association-registrations`, GET detail, then POST `/{registrationId}/start-review`, no body.
Expect 200, UNDER_REVIEW.

### STEP 7 — More information (optional)

SUPER_ADMIN POST `/api/admin/association-registrations/{registrationId}/request-information` with `{"message":"Please clarify representative details."}`.
Expect 200, NEED_MORE_INFO; copy informationRequestId from informationRequests.
Applicant POST `/api/association-registrations/{registrationId}/information-requests/{requestId}/respond` with `{"message":"Updated information provided."}`.
Expect 200 and workflow back to UNDER_REVIEW once no OPEN request remains.
Alternative reject endpoint accepts a required reason; use a separate fixture if rejection is tested.

### STEP 8 — Approve

SUPER_ADMIN POST `/api/admin/association-registrations/{registrationId}/approve`, no body.
Expect 200; copy tenant.tenantId and subscription.subscriptionId. Retry returns the same approved tenant, not a second tenant.

### STEP 9 — Pending tenant/subscription

SUPER_ADMIN GET `/api/admin/tenants/{tenantId}` and `/api/admin/tenants/{tenantId}/subscriptions`.
Expect Tenant PENDING and subscription PENDING_PAYMENT. Invoice request is queued internally.
`GET /api/tenants/{tenantId}/subscriptions/current` returns 404 until an effective ACTIVE term exists.

### STEP 10 — Trusted verified payment

**No public Swagger endpoint exists.** Billing must send a trusted event to the application integration boundary once the network consumer is implemented.
The valid test path today is the automated integration host, which calls IPlatformSubscriptionPaymentHandler through dependency injection and verifies inbox/outbox transactions:
```powershell
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests --filter "FullyQualifiedName~TenantActivationApiTests|FullyQualifiedName~SubscriptionApiTests"
```
Production manual flow stops here until trusted Billing/IAM prerequisites are available. Do not edit database payment state to claim the integration is working.
The accepted initial payment moves Tenant to PROVISIONING; the initial subscription remains pending until provisioning completes.

### STEP 11 — Complete provisioning

After real/test IAM preparation succeeds, SUPER_ADMIN POST `/api/admin/tenants/{tenantId}/complete-provisioning`, no body.
Expect 200, Tenant ACTIVE and subscription ACTIVE. Without preparation or payment expect 409.
Do not claim a test adapter has provisioned real IAM access.

### STEP 12 — Tenant active

GET tenant and current subscription; verify first ActivatedAt and initial term dates.
Switch to tenant token for this exact tenant. GET entitlements/quotas returns tenantOperational=true while the current term is valid.

### STEP 13 — Workspace

Tenant admin GET/PUT profile and branding; GET settings; PUT `/api/tenants/{tenantId}/settings/notifications.enabled`:
```json
{"value":"true","valueType":"BOOLEAN"}
```
Expect 200. Test another tenant claim → 403. Secret-like setting keys → 400.
Branding stores object keys; no storage upload is performed by this API.

### STEP 14 — Overrides

SUPER_ADMIN POST feature/quota override with nonblank reason, future effectiveFrom, optional later effectiveTo.
Expect 201; copy overrideId. An overlapping interval → 409; boundary-touch is allowed.
At effective time tenant GET entitlements/quotas shows source=OVERRIDE. Future override does not apply early.
Expire endpoint takes no body, returns 200 for an eligible currently started override and preserves its reason/history.

### STEP 15 — Support and scoped access

Tenant POST support-requests → 201 OPEN and empty accessGrants; copy supportRequestId.
SUPER_ADMIN start → 200 IN_PROGRESS.
Explicit POST access-grants with grantedToAccountId, supported scopeCode, reason and future expiresAt → 201; copy grantId.
POST revoke → 200 with revokedAt; retry is safe. Expired/revoked/wrong-scope grants do not authorize access.
Resolve → 200 RESOLVED; close → 200 CLOSED. No grant is automatically issued by request creation.

### STEP 16 — Suspend/reactivate

SUPER_ADMIN POST suspend with reason → 200 SUSPENDED; tenant profile/branding/settings writes → 409.
Read entitlement shows tenantOperational=false while the subscription is effective.
Reactivate with reason → 200 ACTIVE only with a current effective ACTIVE subscription; original ActivatedAt is unchanged.

### STEP 17 — Export, closing and close

SUPER_ADMIN start-closing with reason → 200 CLOSING. Tenant may POST exports → 201 REQUESTED; copy exportPackageId.
GET exports list/detail reports metadata. Close must return 409 while a package is REQUESTED or GENERATING.
Storage/worker is not configured, so manual Swagger cannot generate a READY artifact. Use the automated TenantOperationsApiTests to verify the trusted test-processor transition, or use a fixture with no export request for a manual close.
Close with reason → 200 CLOSED when no unfinished export remains. Historical data stays readable; new exports, overrides and subscription changes are blocked.
A FAILED package is terminal under the chosen close rule; failures do not constitute a successful export.

### STEP 18 — Renewal/change/cancel (ACTIVE fixture)

Use the still-active fixture before Step 17 or a separate tenant.
Tenant admin POST `/api/tenants/{tenantId}/subscriptions/renew` or `/change-plan` with:
```json
{"targetPlanVersionId":"33333333-3333-4333-8333-333333333333"}
```
Choose/copy an actual selectable target version after reviewing its catalog price/currency.
Renew must stay in the same plan. Change-plan requires a different version; no price-based upgrade/downgrade ranking exists.
Expect 201, subscription PENDING_PAYMENT, startsAt equal current.endsAt, and warnings array. Copy new subscriptionId.
A second conflicting pending request returns 409 and creates no extra term/invoice request.
Trusted payment sets paymentVerified=true but does not switch entitlement before startsAt.
Enable the configured term worker in a connected runtime or call the internal transition service through the automated test host; it expires/cancels the old term and activates the paid successor at the effective time.
There is no public transition/test-clock endpoint. History retains both terms and original plan snapshots.

Cancel:
```json
{"reason":"Service no longer needed","effectiveMode":"END_OF_TERM"}
```
POST `/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel` → 200.
A pending term becomes CANCELLED immediately. An ACTIVE term retains ACTIVE with cancelAtPeriodEnd=true until endsAt, then becomes CANCELLED.
If a successor is pending, cancel that successor first. No invoice refund/voiding is performed.
AutoRenew is false for newly created terms and has no automatic billing scheduler in this baseline.

## 5. Endpoint test reference

Each entry lists token, exact method/path, body, expected success and response keys. Body fixtures must use real copied IDs and valid dates in live tests.
Complete response JSON/nullability/validation is in [the FE contract](../../contracts/api/PLATFORM_TENANT_API_FOR_FE.md).
All request and response schemas also appear in Swagger's Schemas panel.

### GET /api/admin/association-registrations

Token: SUPER_ADMIN.

Path/query: `status` (query, optional); `submittedFrom` (query, optional); `submittedTo` (query, optional); `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/association-registrations/{id}

Token: SUPER_ADMIN.

Path/query: `id` (path, required).

Body: none

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/association-registrations/{id}/start-review

Token: SUPER_ADMIN.

Path/query: `id` (path, required).

Body: none

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/association-registrations/{id}/request-information

Token: SUPER_ADMIN.

Path/query: `id` (path, required).

Body: 

```json
{
  "message": "Please provide the requested details."
}
```

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/association-registrations/{id}/reject

Token: SUPER_ADMIN.

Path/query: `id` (path, required).

Body: 

```json
{
  "reason": "Business reason"
}
```

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/association-registrations/{id}/approve

Token: SUPER_ADMIN.

Path/query: `id` (path, required).

Body: none

Expected: 200; response keys `associationRegistrationId`, `registrationStatus`, `approvedAt`, `tenant`, `subscription`. Copy `associationRegistrationId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/platform/plans

Token: SUPER_ADMIN.

Path/query: `status` (query, optional).

Body: none

Expected: 200; response keys `planId`, `code`, `name`, `description`, `status`, `createdAt`. Copy `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/platform/plans

Token: SUPER_ADMIN.

Path/query: none.

Body: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Expected: 201; response keys `planId`, `code`, `name`, `description`, `status`, `createdAt`. Copy `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/admin/platform/plans/{planId}

Token: SUPER_ADMIN.

Path/query: `planId` (path, required).

Body: 

```json
{
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Expected: 200; response keys `planId`, `code`, `name`, `description`, `status`, `createdAt`. Copy `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/platform/plans/{planId}/versions

Token: SUPER_ADMIN.

Path/query: `planId` (path, required).

Body: 

```json
{
  "versionNo": 1,
  "priceAmount": 1000,
  "currency": "VND",
  "billingPeriod": "MONTHLY",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "features": [
    {
      "featureId": "44444444-4444-4444-8444-444444444444",
      "isEnabled": true
    }
  ],
  "quotas": [
    {
      "quotaId": "55555555-5555-4555-8555-555555555555",
      "limitValue": 1000
    }
  ]
}
```

Expected: 201; response keys `planVersionId`, `planId`, `versionNo`, `priceAmount`, `currency`, `billingPeriod`, `effectiveFrom`, `effectiveTo`, `createdAt`, `features`, `quotas`. Copy `planVersionId`, `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/platform/features

Token: SUPER_ADMIN.

Path/query: `status` (query, optional).

Body: none

Expected: 200; response keys `featureId`, `code`, `name`, `description`, `status`. Copy `featureId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/platform/features

Token: SUPER_ADMIN.

Path/query: none.

Body: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Expected: 201; response keys `featureId`, `code`, `name`, `description`, `status`. Copy `featureId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/admin/platform/features/{featureId}

Token: SUPER_ADMIN.

Path/query: `featureId` (path, required).

Body: 

```json
{
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Expected: 200; response keys `featureId`, `code`, `name`, `description`, `status`. Copy `featureId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/platform/quotas

Token: SUPER_ADMIN.

Path/query: none.

Body: none

Expected: 200; response keys `quotaId`, `code`, `name`, `unit`, `description`. Copy `quotaId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/platform/quotas

Token: SUPER_ADMIN.

Path/query: none.

Body: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Expected: 201; response keys `quotaId`, `code`, `name`, `unit`, `description`. Copy `quotaId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/admin/platform/quotas/{quotaId}

Token: SUPER_ADMIN.

Path/query: `quotaId` (path, required).

Body: 

```json
{
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Expected: 200; response keys `quotaId`, `code`, `name`, `unit`, `description`. Copy `quotaId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/tenants/{tenantId}/subscriptions

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required); `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/support-requests

Token: SUPER_ADMIN.

Path/query: none.

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/support-requests/{requestId}

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/support-requests/{requestId}/start

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/support-requests/{requestId}/resolve

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/support-requests/{requestId}/close

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/support-requests/{requestId}/access-grants

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required).

Body: 

```json
{
  "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
  "scopeCode": "TENANT_PROFILE_READ",
  "reason": "Business reason",
  "expiresAt": "2026-10-02T00:00:00Z"
}
```

Expected: 201; response keys `grantId`, `supportRequestId`, `grantedToAccountId`, `scopeCode`, `reason`, `grantedAt`, `expiresAt`, `revokedAt`. Copy `grantId`, `supportRequestId`, `grantedToAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/support-requests/{requestId}/access-grants/{grantId}/revoke

Token: SUPER_ADMIN.

Path/query: `requestId` (path, required); `grantId` (path, required).

Body: none

Expected: 200; response keys `grantId`, `supportRequestId`, `grantedToAccountId`, `scopeCode`, `reason`, `grantedAt`, `expiresAt`, `revokedAt`. Copy `grantId`, `supportRequestId`, `grantedToAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/feature-overrides

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "featureId": "44444444-4444-4444-8444-444444444444",
  "isEnabled": true,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-02T00:00:00Z",
  "effectiveTo": null
}
```

Expected: 201; response keys `overrideId`, `tenantId`, `feature`, `isEnabled`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/tenants/{tenantId}/feature-overrides

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `overrideId`, `tenantId`, `feature`, `isEnabled`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/feature-overrides/{overrideId}/expire

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required); `overrideId` (path, required).

Body: none

Expected: 200; response keys `overrideId`, `tenantId`, `feature`, `isEnabled`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/quota-overrides

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "quotaId": "55555555-5555-4555-8555-555555555555",
  "limitValue": 1000,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-02T00:00:00Z",
  "effectiveTo": null
}
```

Expected: 201; response keys `overrideId`, `tenantId`, `quota`, `limitValue`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/tenants/{tenantId}/quota-overrides

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `overrideId`, `tenantId`, `quota`, `limitValue`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/quota-overrides/{overrideId}/expire

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required); `overrideId` (path, required).

Body: none

Expected: 200; response keys `overrideId`, `tenantId`, `quota`, `limitValue`, `reason`, `effectiveFrom`, `effectiveTo`, `createdByAccountId`, `createdAt`. Copy `overrideId`, `tenantId`, `createdByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/suspend

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "reason": "Business reason"
}
```

Expected: 200; response keys `tenantId`, `status`, `activatedAt`, `closedAt`, `updatedAt`, `version`, `wasAlreadyApplied`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/reactivate

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "reason": "Business reason"
}
```

Expected: 200; response keys `tenantId`, `status`, `activatedAt`, `closedAt`, `updatedAt`, `version`, `wasAlreadyApplied`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/start-closing

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "reason": "Business reason"
}
```

Expected: 200; response keys `tenantId`, `status`, `activatedAt`, `closedAt`, `updatedAt`, `version`, `wasAlreadyApplied`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/close

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "reason": "Business reason"
}
```

Expected: 200; response keys `tenantId`, `status`, `activatedAt`, `closedAt`, `updatedAt`, `version`, `wasAlreadyApplied`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/tenants

Token: SUPER_ADMIN.

Path/query: `status` (query, optional); `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/tenants/{tenantId}

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `tenantId`, `tenantCode`, `legalName`, `status`, `timezone`, `locale`, `provisionedAt`, `activatedAt`, `closedAt`, `createdAt`, `updatedAt`, `version`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/admin/tenants/{tenantId}/complete-provisioning

Token: SUPER_ADMIN.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `tenantId`, `subscriptionId`, `tenantStatus`, `subscriptionStatus`, `startsAt`, `endsAt`, `provisionedAt`, `activatedAt`, `wasAlreadyActive`. Copy `tenantId`, `subscriptionId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/association-registrations

Token: Applicant/authenticated (own registration).

Path/query: none.

Body: 

```json
{
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Expected: 201; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/association-registrations/mine

Token: Applicant/authenticated (own registration).

Path/query: none.

Body: none

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `status`, `requestedPlanVersion`, `submittedAt`, `createdAt`, `updatedAt`, `version`. Copy `associationRegistrationId`, `submittedByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/association-registrations/{id}

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required).

Body: none

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/association-registrations/{id}

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required).

Body: 

```json
{
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/association-registrations/{id}/submit

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required).

Body: none

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/association-registrations/{id}/withdraw

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required).

Body: 

```json
{
  "reason": null
}
```

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/association-registrations/{id}/documents

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required).

Body: 

```json
{
  "documentType": "REGISTRATION_CERTIFICATE",
  "fileName": "registration.pdf",
  "objectKey": "registration/documents/example.pdf",
  "mimeType": null,
  "checksum": null
}
```

Expected: 201; response keys `associationRegistrationDocumentId`, `documentType`, `fileName`, `objectKey`, `mimeType`, `checksum`, `uploadedByAccountId`, `createdAt`. Copy `associationRegistrationDocumentId`, `uploadedByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### DELETE /api/association-registrations/{id}/documents/{documentId}

Token: Applicant/authenticated (own registration).

Path/query: `id` (path, required); `documentId` (path, required).

Body: none

Expected: 204; empty body. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/association-registrations/{registrationId}/information-requests/{requestId}/respond

Token: Applicant/authenticated (own registration).

Path/query: `registrationId` (path, required); `requestId` (path, required).

Body: 

```json
{
  "message": "Please provide the requested details."
}
```

Expected: 200; response keys `associationRegistrationId`, `submittedByAccountId`, `legalName`, `shortName`, `contactEmail`, `contactPhone`, `addressText`, `representativeName`, `representativeEmail`, `requestedPlanVersion`, `status`, `approvedTenantId`. Copy `associationRegistrationId`, `submittedByAccountId`, `approvedTenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/association-registrations/mine/page

Token: Applicant/authenticated (own registration).

Path/query: `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/support-requests/page

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/admin/support-requests/page

Token: SUPER_ADMIN.

Path/query: `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/platform/plans

Token: Applicant/authenticated (own registration).

Path/query: none.

Body: none

Expected: 200; response keys `planId`, `code`, `name`, `description`, `status`, `versions`. Copy `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/platform/plans/{planId}

Token: Applicant/authenticated (own registration).

Path/query: `planId` (path, required).

Body: none

Expected: 200; response keys `planId`, `code`, `name`, `description`, `status`, `createdAt`, `versions`. Copy `planId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/system/info

Token: Applicant/authenticated (own registration).

Path/query: none.

Body: none

Expected: 200; see response schema. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/entitlements

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `tenantId`, `tenantOperational`, `evaluatedAt`, `features`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/quotas

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `tenantId`, `tenantOperational`, `evaluatedAt`, `quotas`. Copy `tenantId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/usage

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `quotaId` (query, optional); `periodStart` (query, optional); `periodEnd` (query, optional).

Body: none

Expected: 200; response keys `usageSnapshotId`, `quota`, `usageValue`, `effectiveLimit`, `percentageUsed`, `periodStart`, `periodEnd`, `capturedAt`. Copy `usageSnapshotId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/exports

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 201; response keys `exportPackageId`, `tenantId`, `requestedByAccountId`, `status`, `objectAvailable`, `objectKey`, `manifestChecksumSha256`, `recordCount`, `generatedAt`, `expiresAt`, `createdAt`. Copy `exportPackageId`, `tenantId`, `requestedByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/exports

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `exportPackageId`, `tenantId`, `requestedByAccountId`, `status`, `objectAvailable`, `objectKey`, `manifestChecksumSha256`, `recordCount`, `generatedAt`, `expiresAt`, `createdAt`. Copy `exportPackageId`, `tenantId`, `requestedByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/exports/{exportPackageId}

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `exportPackageId` (path, required).

Body: none

Expected: 200; response keys `exportPackageId`, `tenantId`, `requestedByAccountId`, `status`, `objectAvailable`, `objectKey`, `manifestChecksumSha256`, `recordCount`, `generatedAt`, `expiresAt`, `createdAt`. Copy `exportPackageId`, `tenantId`, `requestedByAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/subscriptions

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `page` (query, optional); `pageSize` (query, optional).

Body: none

Expected: 200; response keys `items`, `page`, `pageSize`, `totalCount`, `totalPages`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/subscriptions/current

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `subscriptionId`, `tenantId`, `planVersion`, `status`, `startsAt`, `endsAt`, `autoRenew`, `billingInvoiceId`, `createdAt`, `updatedAt`, `operation`, `cancelAtPeriodEnd`. Copy `subscriptionId`, `tenantId`, `billingInvoiceId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/subscriptions/{subscriptionId}

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `subscriptionId` (path, required).

Body: none

Expected: 200; response keys `subscriptionId`, `tenantId`, `planVersion`, `status`, `startsAt`, `endsAt`, `autoRenew`, `billingInvoiceId`, `createdAt`, `updatedAt`, `operation`, `cancelAtPeriodEnd`. Copy `subscriptionId`, `tenantId`, `billingInvoiceId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/subscriptions/renew

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "targetPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Expected: 201; response keys `subscription`, `warnings`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/subscriptions/change-plan

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "targetPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Expected: 201; response keys `subscription`, `warnings`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `subscriptionId` (path, required).

Body: 

```json
{
  "reason": "Business reason",
  "effectiveMode": "END_OF_TERM"
}
```

Expected: 200; response keys `subscriptionId`, `tenantId`, `planVersion`, `status`, `startsAt`, `endsAt`, `autoRenew`, `billingInvoiceId`, `createdAt`, `updatedAt`, `operation`, `cancelAtPeriodEnd`. Copy `subscriptionId`, `tenantId`, `billingInvoiceId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/support-requests

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description"
}
```

Expected: 201; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/support-requests

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/support-requests/{requestId}

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### POST /api/tenants/{tenantId}/support-requests/{requestId}/cancel

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `requestId` (path, required).

Body: none

Expected: 200; response keys `supportRequestId`, `tenantId`, `requesterAccountId`, `category`, `subject`, `description`, `status`, `createdAt`, `resolvedAt`, `accessGrants`. Copy `supportRequestId`, `tenantId`, `requesterAccountId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/profile

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `displayName`, `shortName`, `description`, `websiteUrl`, `contactEmail`, `contactPhone`, `addressText`, `updatedAt`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/tenants/{tenantId}/profile

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "displayName": "Sample Association",
  "shortName": null,
  "description": null,
  "websiteUrl": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null
}
```

Expected: 200; response keys `displayName`, `shortName`, `description`, `websiteUrl`, `contactEmail`, `contactPhone`, `addressText`, `updatedAt`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/branding

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `logoObjectKey`, `faviconObjectKey`, `primaryColor`, `secondaryColor`, `updatedAt`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/tenants/{tenantId}/branding

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: 

```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null
}
```

Expected: 200; response keys `logoObjectKey`, `faviconObjectKey`, `primaryColor`, `secondaryColor`, `updatedAt`. Copy the resource ID from its creation/detail response where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### GET /api/tenants/{tenantId}/settings

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required).

Body: none

Expected: 200; response keys `tenantSettingId`, `settingKey`, `settingValue`, `valueType`, `updatedAt`. Copy `tenantSettingId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

### PUT /api/tenants/{tenantId}/settings/{key}

Token: required permission + matching tenant_id, or own-tenant ASSOCIATION_ADMIN baseline, or SUPER_ADMIN. See PT-06/PT-07 permission mapping.

Path/query: `tenantId` (path, required); `key` (path, required).

Body: 

```json
{
  "value": "true",
  "valueType": "BOOLEAN"
}
```

Expected: 200; response keys `tenantSettingId`, `settingKey`, `settingValue`, `valueType`, `updatedAt`. Copy `tenantSettingId` where needed. For paged responses, inspect items and totalCount; arrays remain arrays on legacy list routes.

## 6. Negative tests

| Action | Expected |
|---|---|
| Protected endpoint without token | 401 |
| Applicant calls admin catalog/lifecycle | 403 |
| Tenant admin reads/writes another tenant | 403 |
| Applicant accesses another applicant's registration | 404 |
| Required input blank or quota negative | 400 |
| Malformed/unknown enum string | 400 |
| Valid UUID of nonexistent resource | 404 |
| Invalid lifecycle transition or missing effective subscription for mutation | 409 |
| Duplicate overlapping override | 409 |
| Two conflicting pending subscription changes | 409 |
| Cancel with effectiveMode IMMEDIATE | 400 |
| Reactivate without current effective subscription | 409 |
| Close with REQUESTED/GENERATING export | 409 |
| Renewal/change for SUSPENDED/CLOSING/CLOSED tenant | 409 |
| Page=0 or pageSize>100 | 400 |
| Same payment eventId, changed payload (trusted test boundary) | Conflict; no business state change |

Framework validation ProblemDetails can include errors/traceId. Never expect an exception stack trace.

## 7. Cleanup

No hard-delete endpoint exists for historical tenants/subscriptions/support/exports.
Cancel pending test subscriptions and close eligible test tenants. Remove disposable test databases only through the team's separate database lifecycle process.
Document metadata deletion is allowed only in editable registration states. It does not delete an object from storage.
Do not treat cancellation as payment refund.

## 8. Known integration limitations

- IAM: skeleton only; no production JWT issuance, Account/Role/TenantAssignment source of truth or Prepare/ActivateAssociationAdminAccess server. The client boundary exists.
- Billing: no production consumer/publisher. Invoice requests remain PENDING; IAM dispatcher skips them. Payment verification is trusted application integration only.
- Export storage: **NOT CONFIGURED / integration required**; metadata/state machine plus test fake only.
- PostgreSQL: no environment connection was supplied. All migrations/FKs/indexes/JSONB and concurrent PostgreSQL flows still require real verification before production release.
- Worker: SubscriptionTransition:Enabled defaults false; PollingSeconds=30, BatchSize=50. Enable only with an operational database and monitoring. Current lookup does not implicitly run transitions; delayed worker can temporarily leave no current term.
- No automatic renewal billing scheduler, proration, refund, reconciliation or restart-after-expiry purchase endpoint.
- Legacy array lists remain compatible; use the new paged alternatives.
- Support private access is a tested scoped-grant foundation. No unrelated endpoint gets elevated private access automatically.

## 9. Representative Report 5 selection

Use these 40 representative cases across the whole service; do not copy every automated test into the report.

| ID | Level | Representative case / expected result |
|---|---|---|
| U01 | Unit | Plan code/name required; duplicate code handled as conflict |
| U02 | Unit | Immutable PlanVersion validates price/currency/period |
| U03 | Unit | PlanVersion overlap rejected; valid boundary allowed |
| U04 | Unit | Feature/quota mappings reject duplicates and negative limits |
| U05 | Unit | Registration required fields and valid state transitions |
| U06 | Unit | Open information request blocks approval |
| U07 | Unit | Initial subscription computes monthly/quarterly/yearly term |
| U08 | Unit | Payment invoice association is idempotent |
| U09 | Unit | Setting value type validation and secret-key rejection |
| U10 | Unit | Override half-open overlap and expiry behavior |
| U11 | Unit | Usage negative value/invalid period rejected |
| U12 | Unit | Lifecycle retry preserves single history transition |
| U13 | Unit | Support request does not create access grant |
| U14 | Unit | Grant expiry/revocation/scope invalidates access |
| U15 | Unit | Export READY metadata/state machine validation |
| U16 | Unit | Renewal/change creates separate term and preserves old dates |
| U17 | Unit | Current resolver rejects overlapping ACTIVE terms |
| U18 | Unit | End-of-term cancellation remains usable until exclusive end |
| I01 | Integration | Authenticated catalog selection and Super Admin writes |
| I02 | Integration | Applicant registration isolation and scoped paging |
| I03 | Integration | Review/information-response/approval creates one tenant |
| I04 | Integration | Subscription plus invoice-request Outbox commit together |
| I05 | Integration | Payment duplicate accepted; changed payload rejected |
| I06 | Integration | IAM failure/backoff retains provisioning and recovers |
| I07 | Integration | Tenant workspace accepts own scope; wrong tenant 403 |
| I08 | Integration | Effective override beats plan; quota usage query correct |
| I09 | Integration | Suspend freezes workspace; reactivate retains ActivatedAt |
| I10 | Integration | Explicit support grant/revoke preserves audit metadata |
| I11 | Integration | Export in progress blocks close; history survives closure |
| I12 | Integration | Future paid term waits; effective-time transition switches baseline |
| I13 | Integration | Duplicate pending request conflicts without duplicate Outbox |
| I14 | Integration | Subscription list/current/detail/cancel authorization and history |
| S01 | System | Registration through approval to PENDING tenant |
| S02 | System | Trusted payment + IAM preparation + complete provisioning to ACTIVE |
| S03 | System | Active tenant workspace, entitlements and support interaction |
| S04 | System | Renewal/change through paid future term and transition |
| A01 | Acceptance | Applicant can submit and track only owned registration |
| A02 | Acceptance | Admin can review and approve without duplicate onboarding |
| A03 | Acceptance | Tenant sees price/period and unchanged entitlement before renewal start |
| A04 | Acceptance | Closure stops operational access while retaining historical records |

System/acceptance cases involving production network integrations remain dependent on IAM/Billing/storage readiness. Automated boundary-adapter runs are evidence of application behavior, not proof of real network integration.

