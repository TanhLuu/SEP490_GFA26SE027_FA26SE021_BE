# Platform & Tenant API Contract for Frontend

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

## 1. Overview

Baseline Phase 7 — 2026-10-01. Routes, DTO fields, enum values and success codes below are taken from the implementation's generated OpenAPI contract. Examples are mock fixtures, not real accounts or objects.

Service owns plan catalog, association registration, tenant lifecycle/workspace, subscription periods, entitlements, support metadata and export metadata.
Direct local base: `http://localhost:5201`; routes begin with `/api`.
Gateway route: `{gateway-base}/platform-tenant/api/...` (Ocelot removes `/platform-tenant`).
Swagger is available in Development at `/swagger`; health routes are `/health`, `/health/live`, `/health/ready`.

Tenant operations require authentication plus the operation's permission and matching tenant_id. SUPER_ADMIN retains existing bypass; ASSOCIATION_ADMIN retains baseline permissions within its own tenant. Other roles require explicit permission claims. See the PT-06/PT-07 supplement below.
This is a frontend contract baseline, not a production-readiness declaration.
IAM issuance/account verification, Billing transport, export storage and real PostgreSQL verification remain deployment dependencies.

## 2. Authentication contract

Send `Authorization: Bearer <access-token>`. PlatformTenant validates issuer, audience, signature, algorithm and expiry.
Default claims read by this service:

| Claim | Meaning |
|---|---|
| sub | Account UUID; actors/requester IDs are derived from this claim |
| role | Repeated role claim; SUPER_ADMIN or ASSOCIATION_ADMIN for privileged operations |
| tenant_id | Trusted tenant UUID; required for non-SuperAdmin tenant operations |
| permission | Repeated PlatformTenant permission code; must be combined with matching tenant scope |

Claim names and SUPER_ADMIN role name are configurable. Current JWT resource server uses HS256 by default.
IAM has not implemented production JWT issuance/Account/Role/TenantAssignment source of truth.
No login/token issuance endpoint is owned by PlatformTenant. Test JWTs exist only in the automated test host.
Do not send requester/actor role/account IDs in request bodies. `grantedToAccountId` is an explicit support-grant target, not the acting user's identity.

## 3. Common response/error format

DTOs are camelCase; enums are strings; timestamps are ISO-8601 DateTimeOffset (examples UTC); IDs are UUID strings.
Success results are direct objects/arrays, with no global data wrapper.
Paged results use `items, page, pageSize, totalCount, totalPages`; page starts at 1, default pageSize 20, max 100.
New subscription and additive page routes use stable UUID ordering. Existing admin list routes retain their ordering.

Existing `GET association-registrations/mine` and support lists keep array responses for compatibility.
For new FE work use `mine/page`, tenant/admin `support-requests/page`. Legacy array routes are not suitable for large histories.
No existing route or response envelope was removed. The tenant summary's `currentSubscription` now resolves the effective term; for initial onboarding only it continues to show the initial pending subscription. After expiry it can be null.

| Status | Meaning |
|---|---|
| 200 | Read/update/transition success |
| 201 | Created; some controllers provide Location |
| 204 | Document deletion success, no body |
| 400 | Input/body/query validation failure |
| 401 | Missing, invalid or expired token |
| 403 | Missing permission, wrong tenant scope, or forbidden admin role |
| 404 | Resource not found or inaccessible; current subscription may not exist |
| 409 | State transition, overlap, duplicate pending term or concurrency conflict |
| 503 | Required external dependency unavailable |

Error body is ProblemDetails, including framework validation errors where applicable; clients should allow extra fields.
For unmatched constrained UUID routes, routing may return 404 instead of a body-validation 400.
Unexpected failures return 500 without stack traces.

```json
{
  "type": "about:blank",
  "title": "Resource conflict",
  "status": 409,
  "detail": "A pending subscription already exists. Cancel it before requesting another change.",
  "instance": "/api/tenants/11111111-1111-4111-8111-111111111111/subscriptions/renew"
}
```

## 4. Enums

The implementation uses `CatalogStatus` for both plan/feature status; there is no separate PlatformPlanStatus enum.

- `AssociationRegistrationStatus`: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`, `APPROVED`, `REJECTED`, `WITHDRAWN`.
- `BillingPeriod`: `MONTHLY`, `QUARTERLY`, `YEARLY`.
- `CatalogStatus`: `ACTIVE`, `INACTIVE`.
- `InformationRequestStatus`: `OPEN`, `RESPONDED`, `CLOSED`, `CANCELLED`.
- `SubscriptionOperation`: `INITIAL`, `RENEW`, `CHANGE_PLAN`.
- `SupportRequestStatus`: `OPEN`, `IN_PROGRESS`, `RESOLVED`, `CLOSED`, `CANCELLED`.
- `TenantExportPackageStatus`: `REQUESTED`, `GENERATING`, `READY`, `DOWNLOADED`, `EXPIRED`, `FAILED`.
- `TenantSettingValueType`: `STRING`, `BOOLEAN`, `NUMBER`, `JSON`.
- `TenantStatus`: `PENDING`, `PROVISIONING`, `ACTIVE`, `SUSPENDED`, `CLOSING`, `CLOSED`.
- `TenantSubscriptionStatus`: `PENDING_PAYMENT`, `ACTIVE`, `PAST_DUE`, `SUSPENDED`, `CANCELLED`, `EXPIRED`.

## 5. Platform Plans

### GET /api/admin/platform/plans

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `status` (query, optional).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "planId": "22222222-2222-4222-8222-222222222222",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "description": null,
    "status": "ACTIVE",
    "createdAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/platform/plans

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: none.

Request — `CreatePlatformPlanRequest`: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Response: **201** — `PlatformPlanResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "planId": "22222222-2222-4222-8222-222222222222",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### PUT /api/admin/platform/plans/{planId}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `planId` (path, required).

Request — `UpdatePlatformPlanRequest`: 

```json
{
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Response: **200** — `PlatformPlanResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "planId": "22222222-2222-4222-8222-222222222222",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/platform/plans/{planId}/versions

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `planId` (path, required).

Request — `CreatePlanVersionRequest`: 

```json
{
  "versionNo": 1,
  "priceAmount": 1000,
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

Response: **201** — `PlanVersionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "planVersionId": "33333333-3333-4333-8333-333333333333",
  "planId": "22222222-2222-4222-8222-222222222222",
  "versionNo": 1,
  "priceAmount": 1000,
  "billingPeriod": "MONTHLY",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "features": [
    {
      "featureId": "44444444-4444-4444-8444-444444444444",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "status": "ACTIVE",
      "isEnabled": true
    }
  ],
  "quotas": [
    {
      "quotaId": "55555555-5555-4555-8555-555555555555",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "unit": "members",
      "limitValue": 1000
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/admin/platform/features

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `status` (query, optional).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "featureId": "44444444-4444-4444-8444-444444444444",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "description": null,
    "status": "ACTIVE"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/platform/features

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: none.

Request — `CreateFeatureDefinitionRequest`: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Response: **201** — `FeatureDefinitionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "featureId": "44444444-4444-4444-8444-444444444444",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### PUT /api/admin/platform/features/{featureId}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `featureId` (path, required).

Request — `UpdateFeatureDefinitionRequest`: 

```json
{
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Response: **200** — `FeatureDefinitionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "featureId": "44444444-4444-4444-8444-444444444444",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/admin/platform/quotas

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: none.

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "quotaId": "55555555-5555-4555-8555-555555555555",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "unit": "members",
    "description": null
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/platform/quotas

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: none.

Request — `CreateQuotaDefinitionRequest`: 

```json
{
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Response: **201** — `QuotaDefinitionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "quotaId": "55555555-5555-4555-8555-555555555555",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### PUT /api/admin/platform/quotas/{quotaId}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `quotaId` (path, required).

Request — `UpdateQuotaDefinitionRequest`: 

```json
{
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Response: **200** — `QuotaDefinitionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "quotaId": "55555555-5555-4555-8555-555555555555",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "unit": "members",
  "description": null
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/platform/plans

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: none.

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "planId": "22222222-2222-4222-8222-222222222222",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "description": null,
    "status": "ACTIVE",
    "versions": [
      {
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "versionNo": 1,
        "priceAmount": 1000,
        "billingPeriod": "MONTHLY",
        "effectiveFrom": "2026-10-01T00:00:00Z",
        "effectiveTo": null
      }
    ]
  }
]
```

Errors: `401`, `400`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/platform/plans/{planId}

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Plan/feature code and name required; codes unique. PlanVersion: versionNo >0, priceAmount >=0, price amount (no currency field), explicit billingPeriod, effectiveFrom required, effectiveTo later; no duplicated feature/quota IDs, quota limit >=0. Same-plan version intervals cannot overlap; mappings and referenced IDs must exist. New version atomically closes prior open interval where applicable. Applicant query returns selectable versions only.

Path/query: `planId` (path, required).

Request: no body

Response: **200** — `PlatformPlanDetailResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "planId": "22222222-2222-4222-8222-222222222222",
  "code": "EXAMPLE_CODE",
  "name": "Example",
  "description": null,
  "status": "ACTIVE",
  "createdAt": "2026-10-01T00:00:00Z",
  "versions": [
    {
      "planVersionId": "33333333-3333-4333-8333-333333333333",
      "planId": "22222222-2222-4222-8222-222222222222",
      "versionNo": 1,
      "priceAmount": 1000,
      "billingPeriod": "MONTHLY",
      "effectiveFrom": "2026-10-01T00:00:00Z",
      "effectiveTo": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "features": [
        {
          "featureId": "44444444-4444-4444-8444-444444444444",
          "code": "EXAMPLE_CODE",
          "name": "Example",
          "status": "ACTIVE",
          "isEnabled": true
        }
      ],
      "quotas": [
        {
          "quotaId": "55555555-5555-4555-8555-555555555555",
          "code": "EXAMPLE_CODE",
          "name": "Example",
          "unit": "members",
          "limitValue": 1000
        }
      ]
    }
  ]
}
```

Errors: `401`, `404`, `400`, `403`, `409` (common possibilities; see validation rules for triggers). 


## 6. Association Registration

### GET /api/admin/association-registrations

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `status` (query, optional); `submittedFrom` (query, optional); `submittedTo` (query, optional); `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `AssociationRegistrationListItemResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
      "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
      "legalName": "Sample Association",
      "shortName": null,
      "status": "DRAFT",
      "requestedPlanVersion": {
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "planId": "22222222-2222-4222-8222-222222222222",
        "planCode": "Example",
        "planName": "Example",
        "versionNo": 1,
        "priceAmount": 1000,
        "billingPeriod": "MONTHLY",
        "effectiveFrom": "2026-10-01T00:00:00Z",
        "effectiveTo": null
      },
      "submittedAt": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "version": 1
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/admin/association-registrations/{id}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request: no body

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `404`, `400`, `401`, `403`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/association-registrations/{id}/start-review

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request: no body

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/admin/association-registrations/{id}/request-information

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request — `RequestRegistrationInformationRequest`: 

```json
{
  "message": "Please provide the requested details."
}
```

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `404`, `409`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/admin/association-registrations/{id}/reject

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request — `RejectAssociationRegistrationRequest`: 

```json
{
  "reason": "Business reason"
}
```

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `404`, `409`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/admin/association-registrations/{id}/approve

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request: no body

Response: **200** — `AssociationRegistrationApprovalResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "registrationStatus": "DRAFT",
  "approvedAt": "2026-10-01T00:00:00Z",
  "tenant": {
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "tenantCode": "Example",
    "legalName": "Sample Association",
    "status": "PENDING",
    "timezone": "Example",
    "locale": "Example",
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "version": 1,
    "currentSubscription": {
      "subscriptionId": "66666666-6666-4666-8666-666666666666",
      "planVersionId": "33333333-3333-4333-8333-333333333333",
      "status": "PENDING_PAYMENT",
      "startsAt": "2026-10-01T00:00:00Z",
      "endsAt": "2026-11-01T00:00:00Z",
      "autoRenew": false,
      "billingInvoiceId": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "version": 1
    }
  },
  "subscription": {
    "subscriptionId": "66666666-6666-4666-8666-666666666666",
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "status": "PENDING_PAYMENT",
    "startsAt": "2026-10-01T00:00:00Z",
    "endsAt": "2026-11-01T00:00:00Z",
    "autoRenew": false,
    "billingInvoiceId": null,
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "version": 1
  }
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/association-registrations

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: none.

Request — `CreateAssociationRegistrationRequest`: 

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

Response: **201** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `503`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/association-registrations/mine

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: none.

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
    "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
    "legalName": "Sample Association",
    "shortName": null,
    "status": "DRAFT",
    "requestedPlanVersion": {
      "planVersionId": "33333333-3333-4333-8333-333333333333",
      "planId": "22222222-2222-4222-8222-222222222222",
      "planCode": "Example",
      "planName": "Example",
      "versionNo": 1,
      "priceAmount": 1000,
      "billingPeriod": "MONTHLY",
      "effectiveFrom": "2026-10-01T00:00:00Z",
      "effectiveTo": null
    },
    "submittedAt": null,
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "version": 1
  }
]
```

Errors: `401`, `400`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/association-registrations/{id}

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request: no body

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `401`, `404`, `400`, `403`, `409` (common possibilities; see validation rules for triggers). 

### PUT /api/association-registrations/{id}

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request — `UpdateAssociationRegistrationRequest`: 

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

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `404`, `409`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/association-registrations/{id}/submit

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request: no body

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `404`, `409`, `503`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/association-registrations/{id}/withdraw

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request — `WithdrawAssociationRegistrationRequest`: 

```json
{
  "reason": null
}
```

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/association-registrations/{id}/documents

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required).

Request — `AddAssociationRegistrationDocumentRequest`: 

```json
{
  "documentType": "REGISTRATION_CERTIFICATE",
  "fileName": "registration.pdf",
  "objectKey": "registration/documents/example.pdf",
  "mimeType": null,
  "checksum": null
}
```

Response: **201** — `AssociationRegistrationDocumentResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
  "documentType": "REGISTRATION_CERTIFICATE",
  "fileName": "registration.pdf",
  "objectKey": "registration/documents/example.pdf",
  "mimeType": null,
  "checksum": null,
  "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `404`, `409`, `401`, `403` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### DELETE /api/association-registrations/{id}/documents/{documentId}

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `id` (path, required); `documentId` (path, required).

Request: no body

Response: **204**. No response body.

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### POST /api/association-registrations/{registrationId}/information-requests/{requestId}/respond

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `registrationId` (path, required); `requestId` (path, required).

Request — `RespondRegistrationInformationRequest`: 

```json
{
  "message": "Please provide the requested details."
}
```

Response: **200** — `AssociationRegistrationResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
  "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
  "legalName": "Sample Association",
  "shortName": null,
  "contactEmail": "contact@example.test",
  "contactPhone": null,
  "addressText": null,
  "representativeName": "Representative",
  "representativeEmail": "representative@example.test",
  "requestedPlanVersion": {
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "planId": "22222222-2222-4222-8222-222222222222",
    "planCode": "Example",
    "planName": "Example",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null
  },
  "status": "DRAFT",
  "approvedTenantId": null,
  "submittedAt": null,
  "reviewedAt": null,
  "reviewedByAccountId": null,
  "rejectionReason": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "documents": [
    {
      "associationRegistrationDocumentId": "77777777-7777-4777-8777-777777777777",
      "documentType": "REGISTRATION_CERTIFICATE",
      "fileName": "registration.pdf",
      "objectKey": "registration/documents/example.pdf",
      "mimeType": null,
      "checksum": null,
      "uploadedByAccountId": "77777777-7777-4777-8777-777777777777",
      "createdAt": "2026-10-01T00:00:00Z"
    }
  ],
  "informationRequests": [
    {
      "informationRequestId": "77777777-7777-4777-8777-777777777777",
      "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
      "requestMessage": "Example",
      "status": "OPEN",
      "requestedAt": "2026-10-01T00:00:00Z",
      "respondedAt": null,
      "responseMessage": null,
      "closedAt": null
    }
  ],
  "history": [
    {
      "associationRegistrationHistoryId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "DRAFT",
      "toStatus": "DRAFT",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `400`, `404`, `409`, `401`, `403` (common possibilities; see validation rules for triggers). 

### GET /api/association-registrations/mine/page

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Applicant endpoints enforce submittedByAccountId ownership; IDs in URL must refer to an owned request (otherwise 404). LegalName max 255, shortName 100, emails 320, phone 30, representativeName 150. RequestedPlanVersionId required before submit and must be selectable. Update/document mutation only in editable states; review/approval require workflow preconditions. Approval is idempotent. Page/pageSize: >=1 / 1..100.

Path/query: `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `AssociationRegistrationListItemResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "associationRegistrationId": "77777777-7777-4777-8777-777777777777",
      "submittedByAccountId": "77777777-7777-4777-8777-777777777777",
      "legalName": "Sample Association",
      "shortName": null,
      "status": "DRAFT",
      "requestedPlanVersion": {
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "planId": "22222222-2222-4222-8222-222222222222",
        "planCode": "Example",
        "planName": "Example",
        "versionNo": 1,
        "priceAmount": 1000,
        "billingPeriod": "MONTHLY",
        "effectiveFrom": "2026-10-01T00:00:00Z",
        "effectiveTo": null
      },
      "submittedAt": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "version": 1
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 


## 7. Tenant Admin

### GET /api/admin/tenants

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Bearer authentication and declared role/tenant scope are required. UUID route IDs must be valid. Paged operations require page >=1 and pageSize 1..100.

Path/query: `status` (query, optional); `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `TenantSummaryResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "tenantCode": "Example",
      "legalName": "Sample Association",
      "status": "PENDING",
      "timezone": "Example",
      "locale": "Example",
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "version": 1,
      "currentSubscription": {
        "subscriptionId": "66666666-6666-4666-8666-666666666666",
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "status": "PENDING_PAYMENT",
        "startsAt": "2026-10-01T00:00:00Z",
        "endsAt": "2026-11-01T00:00:00Z",
        "autoRenew": false,
        "billingInvoiceId": null,
        "createdAt": "2026-10-01T00:00:00Z",
        "updatedAt": "2026-10-01T00:00:00Z",
        "version": 1
      }
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/admin/tenants/{tenantId}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Bearer authentication and declared role/tenant scope are required. UUID route IDs must be valid. Paged operations require page >=1 and pageSize 1..100.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `TenantDetailResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantCode": "Example",
  "legalName": "Sample Association",
  "status": "PENDING",
  "timezone": "Example",
  "locale": "Example",
  "provisionedAt": null,
  "activatedAt": null,
  "closedAt": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "profile": {
    "displayName": "Sample Association",
    "shortName": null,
    "description": null,
    "websiteUrl": null,
    "contactEmail": null,
    "contactPhone": null,
    "addressText": null,
    "updatedAt": "2026-10-01T00:00:00Z"
  },
  "branding": {
    "logoObjectKey": null,
    "faviconObjectKey": null,
    "primaryColor": null,
    "secondaryColor": null,
    "updatedAt": "2026-10-01T00:00:00Z"
  },
  "currentSubscription": {
    "subscriptionId": "66666666-6666-4666-8666-666666666666",
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "status": "PENDING_PAYMENT",
    "startsAt": "2026-10-01T00:00:00Z",
    "endsAt": "2026-11-01T00:00:00Z",
    "autoRenew": false,
    "billingInvoiceId": null,
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "version": 1
  },
  "sourceAssociationRegistrationId": null,
  "statusHistory": [
    {
      "historyId": "77777777-7777-4777-8777-777777777777",
      "fromStatus": "PENDING",
      "toStatus": "PENDING",
      "reason": null,
      "changedByAccountId": null,
      "changedAt": "2026-10-01T00:00:00Z"
    }
  ]
}
```

Errors: `404`, `400`, `401`, `403`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/system/info

Role: Authenticated (applicant ownership where applicable). Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Bearer authentication and declared role/tenant scope are required. UUID route IDs must be valid. Paged operations require page >=1 and pageSize 1..100.

Path/query: none.

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "service": "PlatformTenant",
  "status": "Running"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/entitlements

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Only the unique ACTIVE subscription with startsAt <= now < endsAt supplies baseline. Pending/paid-future terms never supply entitlement. Override wins. An ACTIVE tenant with no effective subscription returns 409. Non-ACTIVE tenants can inspect preferences even without an active subscription: absent baseline is false, effective overrides still apply, operationalEnabled is always false. isEnabled remains the legacy alias of platformEnabled. See the PT-06/PT-07 supplement for preference resolution.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `EffectiveEntitlementsResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantOperational": true,
  "evaluatedAt": "2026-10-01T00:00:00Z",
  "features": [
    {
      "featureId": "44444444-4444-4444-8444-444444444444",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "isEnabled": true,
      "platformEnabled": true,
      "tenantEnabled": true,
      "operationalEnabled": true,
      "source": "PLAN",
      "overrideId": null,
      "effectiveFrom": null,
      "effectiveTo": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/quotas

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Only the unique ACTIVE subscription with startsAt <= now < endsAt supplies baseline. Pending/paid-future terms never supply entitlement. Override wins. No effective subscription: 409. tenantOperational is false unless tenant ACTIVE.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `EffectiveQuotasResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantOperational": true,
  "evaluatedAt": "2026-10-01T00:00:00Z",
  "quotas": [
    {
      "quotaId": "55555555-5555-4555-8555-555555555555",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "unit": "members",
      "limitValue": 1000,
      "source": "PLAN",
      "overrideId": null,
      "effectiveFrom": null,
      "effectiveTo": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/usage

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Read-only; quotaId/periodStart/periodEnd optional. If both boundaries are supplied, periodEnd > periodStart. Percentage null for zero/missing limit, may exceed 100. CLOSED history stays readable.

Path/query: `tenantId` (path, required); `quotaId` (query, optional); `periodStart` (query, optional); `periodEnd` (query, optional).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "usageSnapshotId": "77777777-7777-4777-8777-777777777777",
    "quota": {
      "quotaId": "55555555-5555-4555-8555-555555555555",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "unit": "members"
    },
    "usageValue": 150,
    "effectiveLimit": null,
    "percentageUsed": null,
    "periodStart": "2026-10-01T00:00:00Z",
    "periodEnd": "2026-11-01T00:00:00Z",
    "capturedAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/profile

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Writes require tenant ACTIVE. Read-only remains possible for inactive tenants. Profile displayName max 255, shortName 100, website 500, email 320, phone 30. Branding uses object keys; nullable fields allowed. Missing branding/profile: 404.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `TenantProfileResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "displayName": "Sample Association",
  "shortName": null,
  "description": null,
  "websiteUrl": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null,
  "updatedAt": "2026-10-01T00:00:00Z"
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### PUT /api/tenants/{tenantId}/profile

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Writes require tenant ACTIVE. Read-only remains possible for inactive tenants. Profile displayName max 255, shortName 100, website 500, email 320, phone 30. Branding uses object keys; nullable fields allowed. Missing branding/profile: 404.

Path/query: `tenantId` (path, required).

Request — `UpdateTenantProfileRequest`: 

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

Response: **200** — `TenantProfileResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "displayName": "Sample Association",
  "shortName": null,
  "description": null,
  "websiteUrl": null,
  "contactEmail": null,
  "contactPhone": null,
  "addressText": null,
  "updatedAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `403`, `409`, `401`, `404` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/branding

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Writes require tenant ACTIVE. Read-only remains possible for inactive tenants. Profile displayName max 255, shortName 100, website 500, email 320, phone 30. Branding uses object keys; nullable fields allowed. Missing branding/profile: 404.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `TenantBrandingResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-10-01T00:00:00Z"
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 

### PUT /api/tenants/{tenantId}/branding

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Writes require tenant ACTIVE. Read-only remains possible for inactive tenants. Profile displayName max 255, shortName 100, website 500, email 320, phone 30. Branding uses object keys; nullable fields allowed. Missing branding/profile: 404.

Path/query: `tenantId` (path, required).

Request — `UpdateTenantBrandingRequest`: 

```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null
}
```

Response: **200** — `TenantBrandingResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "logoObjectKey": null,
  "faviconObjectKey": null,
  "primaryColor": null,
  "secondaryColor": null,
  "updatedAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `403`, `409`, `401`, `404` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/settings

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Mutation requires tenant ACTIVE. Key max 120; secret/password/token/credential/payment credential keys rejected. valueType STRING/NUMBER/BOOLEAN/JSON; settingValue is a string and must match the type.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "tenantSettingId": "77777777-7777-4777-8777-777777777777",
    "settingKey": "notifications.enabled",
    "settingValue": "true",
    "valueType": "STRING",
    "updatedAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `403`, `409`, `400`, `401`, `404` (common possibilities; see validation rules for triggers). 

### PUT /api/tenants/{tenantId}/settings/{key}

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Mutation requires tenant ACTIVE. Key max 120; secret/password/token/credential/payment credential keys rejected. valueType STRING/NUMBER/BOOLEAN/JSON; settingValue is a string and must match the type.

Path/query: `tenantId` (path, required); `key` (path, required).

Request — `UpsertTenantSettingRequest`: 

```json
{
  "value": "true",
  "valueType": "BOOLEAN"
}
```

Response: **200** — `TenantSettingResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantSettingId": "77777777-7777-4777-8777-777777777777",
  "settingKey": "notifications.enabled",
  "settingValue": "true",
  "valueType": "STRING",
  "updatedAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `403`, `409`, `401`, `404` (common possibilities; see validation rules for triggers). 


## 8. Tenant Lifecycle Admin

### POST /api/admin/tenants/{tenantId}/suspend

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Reason required. Allowed transitions: ACTIVE→SUSPENDED, SUSPENDED→ACTIVE (current effective subscription required), ACTIVE/SUSPENDED→CLOSING, CLOSING→CLOSED. Close rejects REQUESTED/GENERATING exports. Repeated same-state operation does not append history. No hard deletion/refund.

Path/query: `tenantId` (path, required).

Request — `TenantLifecycleRequest`: 

```json
{
  "reason": "Business reason"
}
```

Response: **200** — `TenantLifecycleResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "SUSPENDED",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "wasAlreadyApplied": false
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/reactivate

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Reason required. Allowed transitions: ACTIVE→SUSPENDED, SUSPENDED→ACTIVE (current effective subscription required), ACTIVE/SUSPENDED→CLOSING, CLOSING→CLOSED. Close rejects REQUESTED/GENERATING exports. Repeated same-state operation does not append history. No hard deletion/refund.

Path/query: `tenantId` (path, required).

Request — `TenantLifecycleRequest`: 

```json
{
  "reason": "Business reason"
}
```

Response: **200** — `TenantLifecycleResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "ACTIVE",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "wasAlreadyApplied": false
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/start-closing

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Reason required. Allowed transitions: ACTIVE→SUSPENDED, SUSPENDED→ACTIVE (current effective subscription required), ACTIVE/SUSPENDED→CLOSING, CLOSING→CLOSED. Close rejects REQUESTED/GENERATING exports. Repeated same-state operation does not append history. No hard deletion/refund.

Path/query: `tenantId` (path, required).

Request — `TenantLifecycleRequest`: 

```json
{
  "reason": "Business reason"
}
```

Response: **200** — `TenantLifecycleResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "CLOSING",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "wasAlreadyApplied": false
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/close

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Reason required. Allowed transitions: ACTIVE→SUSPENDED, SUSPENDED→ACTIVE (current effective subscription required), ACTIVE/SUSPENDED→CLOSING, CLOSING→CLOSED. Close rejects REQUESTED/GENERATING exports. Repeated same-state operation does not append history. No hard deletion/refund.

Path/query: `tenantId` (path, required).

Request — `TenantLifecycleRequest`: 

```json
{
  "reason": "Business reason"
}
```

Response: **200** — `TenantLifecycleResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "status": "CLOSED",
  "activatedAt": null,
  "closedAt": null,
  "updatedAt": "2026-10-01T00:00:00Z",
  "version": 1,
  "wasAlreadyApplied": false
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/complete-provisioning

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Tenant PROVISIONING, profile exists, verified initial subscription and completed IAM preparation required. First activation sets initial subscription dates. Idempotent on already ACTIVE tenant.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `TenantActivationResult`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "subscriptionId": "66666666-6666-4666-8666-666666666666",
  "tenantStatus": "ACTIVE",
  "subscriptionStatus": "ACTIVE",
  "startsAt": "2026-10-01T00:00:00Z",
  "endsAt": "2026-11-01T00:00:00Z",
  "provisionedAt": null,
  "activatedAt": null,
  "wasAlreadyActive": false
}
```

Errors: `404`, `409`, `400`, `401`, `403` (common possibilities; see validation rules for triggers). 


## 9. Subscription

Renew/change always creates a new PENDING_PAYMENT period starting exactly at current.endsAt. The selected target must be selectable at request time; FE displays price/billing period from the catalog before submitting its ID. RENEW stays within the same plan; CHANGE_PLAN may choose another plan/version. There is no rank-based upgrade/downgrade classifier or proration.

Verified payment sets paymentVerified=true and billingInvoiceId; status stays PENDING_PAYMENT until the term transition operation runs at/after startsAt. It preserves planned dates; a wholly missed term expires without becoming ACTIVE. The old term becomes EXPIRED, or CANCELLED if it had cancellation intent.

END_OF_TERM cancellation keeps an ACTIVE term usable through its exclusive endsAt boundary, then CANCELLED. A pending term cancels immediately and retains invoice/history. Cancel a pending successor before cancelling the current term. No automatic refund is performed. AutoRenew remains false for terms created by these APIs; automatic invoice/renewal scheduling is not implemented and no payment is fabricated.

Tenant CLOSED is non-operational even if a historical subscription's stored status remains ACTIVE. /current can return a time-effective term with tenantOperational=false; consumers must check that flag. Missing effective term is 404. Expired subscription does not grant entitlement; entitlements return 409 until a current term exists. There is no restart-after-expiry purchase endpoint in this baseline.

Quota warnings use latest known snapshot and target baseline/current override effective at planned startsAt. Warnings are advisory, do not delete data and do not implement downstream quota enforcement. Unknown quota baselines do not generate invented limits.

### GET /api/admin/tenants/{tenantId}/subscriptions

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required); `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `SubscriptionResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "subscriptionId": "66666666-6666-4666-8666-666666666666",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "planVersion": {
        "planId": "22222222-2222-4222-8222-222222222222",
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "versionNo": 1,
        "priceAmount": 1000,
        "billingPeriod": "MONTHLY"
      },
      "status": "PENDING_PAYMENT",
      "startsAt": "2026-10-01T00:00:00Z",
      "endsAt": "2026-11-01T00:00:00Z",
      "autoRenew": false,
      "billingInvoiceId": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "operation": "INITIAL",
      "cancelAtPeriodEnd": false,
      "cancellationReason": null,
      "cancelledAt": null,
      "paymentVerified": false,
      "tenantOperational": true
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/subscriptions

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required); `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `SubscriptionResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "subscriptionId": "66666666-6666-4666-8666-666666666666",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "planVersion": {
        "planId": "22222222-2222-4222-8222-222222222222",
        "planVersionId": "33333333-3333-4333-8333-333333333333",
        "versionNo": 1,
        "priceAmount": 1000,
        "billingPeriod": "MONTHLY"
      },
      "status": "PENDING_PAYMENT",
      "startsAt": "2026-10-01T00:00:00Z",
      "endsAt": "2026-11-01T00:00:00Z",
      "autoRenew": false,
      "billingInvoiceId": null,
      "createdAt": "2026-10-01T00:00:00Z",
      "updatedAt": "2026-10-01T00:00:00Z",
      "operation": "INITIAL",
      "cancelAtPeriodEnd": false,
      "cancellationReason": null,
      "cancelledAt": null,
      "paymentVerified": false,
      "tenantOperational": true
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/subscriptions/current

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200** — `SubscriptionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "subscriptionId": "66666666-6666-4666-8666-666666666666",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "planVersion": {
    "planId": "22222222-2222-4222-8222-222222222222",
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY"
  },
  "status": "PENDING_PAYMENT",
  "startsAt": "2026-10-01T00:00:00Z",
  "endsAt": "2026-11-01T00:00:00Z",
  "autoRenew": false,
  "billingInvoiceId": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "operation": "INITIAL",
  "cancelAtPeriodEnd": false,
  "cancellationReason": null,
  "cancelledAt": null,
  "paymentVerified": false,
  "tenantOperational": true
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/subscriptions/{subscriptionId}

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required); `subscriptionId` (path, required).

Request: no body

Response: **200** — `SubscriptionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "subscriptionId": "66666666-6666-4666-8666-666666666666",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "planVersion": {
    "planId": "22222222-2222-4222-8222-222222222222",
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY"
  },
  "status": "PENDING_PAYMENT",
  "startsAt": "2026-10-01T00:00:00Z",
  "endsAt": "2026-11-01T00:00:00Z",
  "autoRenew": false,
  "billingInvoiceId": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "operation": "INITIAL",
  "cancelAtPeriodEnd": false,
  "cancellationReason": null,
  "cancelledAt": null,
  "paymentVerified": false,
  "tenantOperational": true
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/tenants/{tenantId}/subscriptions/renew

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required).

Request — `RenewSubscriptionRequest`: 

```json
{
  "targetPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Response: **201** — `SubscriptionChangeResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "subscription": {
    "subscriptionId": "66666666-6666-4666-8666-666666666666",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "planVersion": {
      "planId": "22222222-2222-4222-8222-222222222222",
      "planVersionId": "33333333-3333-4333-8333-333333333333",
      "versionNo": 1,
      "priceAmount": 1000,
      "billingPeriod": "MONTHLY"
    },
    "status": "PENDING_PAYMENT",
    "startsAt": "2026-11-01T00:00:00Z",
    "endsAt": "2026-12-01T00:00:00Z",
    "autoRenew": false,
    "billingInvoiceId": null,
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "operation": "RENEW",
    "cancelAtPeriodEnd": false,
    "cancellationReason": null,
    "cancelledAt": null,
    "paymentVerified": false,
    "tenantOperational": false
  },
  "warnings": []
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### POST /api/tenants/{tenantId}/subscriptions/change-plan

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required).

Request — `ChangeSubscriptionPlanRequest`: 

```json
{
  "targetPlanVersionId": "33333333-3333-4333-8333-333333333333"
}
```

Response: **201** — `SubscriptionChangeResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "subscription": {
    "subscriptionId": "66666666-6666-4666-8666-666666666666",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "planVersion": {
      "planId": "22222222-2222-4222-8222-222222222222",
      "planVersionId": "33333333-3333-4333-8333-333333333333",
      "versionNo": 1,
      "priceAmount": 1000,
      "billingPeriod": "MONTHLY"
    },
    "status": "PENDING_PAYMENT",
    "startsAt": "2026-11-01T00:00:00Z",
    "endsAt": "2026-12-01T00:00:00Z",
    "autoRenew": false,
    "billingInvoiceId": null,
    "createdAt": "2026-10-01T00:00:00Z",
    "updatedAt": "2026-10-01T00:00:00Z",
    "operation": "CHANGE_PLAN",
    "cancelAtPeriodEnd": false,
    "cancellationReason": null,
    "cancelledAt": null,
    "paymentVerified": false,
    "tenantOperational": false
  },
  "warnings": []
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### POST /api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Renew/change: tenant ACTIVE, current ACTIVE term effective now, target selectable at request time, no pending term or cancellation intent. RENEW selects same plan; CHANGE_PLAN selects a different version. Body never accepts price. Cancel requires nonblank reason (max 2000), END_OF_TERM only; cancel pending successor first if present. Current without effective term: 404. Duplicate pending creation: 409.

Path/query: `tenantId` (path, required); `subscriptionId` (path, required).

Request — `CancelSubscriptionRequest`: 

```json
{
  "reason": "Business reason",
  "effectiveMode": "END_OF_TERM"
}
```

Response: **200** — `SubscriptionResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "subscriptionId": "66666666-6666-4666-8666-666666666666",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "planVersion": {
    "planId": "22222222-2222-4222-8222-222222222222",
    "planVersionId": "33333333-3333-4333-8333-333333333333",
    "versionNo": 1,
    "priceAmount": 1000,
    "billingPeriod": "MONTHLY"
  },
  "status": "PENDING_PAYMENT",
  "startsAt": "2026-10-01T00:00:00Z",
  "endsAt": "2026-11-01T00:00:00Z",
  "autoRenew": false,
  "billingInvoiceId": null,
  "createdAt": "2026-10-01T00:00:00Z",
  "updatedAt": "2026-10-01T00:00:00Z",
  "operation": "INITIAL",
  "cancelAtPeriodEnd": false,
  "cancellationReason": null,
  "cancelledAt": null,
  "paymentVerified": false,
  "tenantOperational": true
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 


## 10. Feature/Quota Override Admin

### POST /api/admin/tenants/{tenantId}/feature-overrides

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required).

Request — `CreateFeatureOverrideRequest`: 

```json
{
  "featureId": "44444444-4444-4444-8444-444444444444",
  "isEnabled": true,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-02T00:00:00Z",
  "effectiveTo": null
}
```

Response: **201** — `TenantFeatureOverrideResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "overrideId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "feature": {
    "featureId": "44444444-4444-4444-8444-444444444444",
    "code": "EXAMPLE_CODE",
    "name": "Example"
  },
  "isEnabled": true,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "createdByAccountId": "77777777-7777-4777-8777-777777777777",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/admin/tenants/{tenantId}/feature-overrides

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "overrideId": "77777777-7777-4777-8777-777777777777",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "feature": {
      "featureId": "44444444-4444-4444-8444-444444444444",
      "code": "EXAMPLE_CODE",
      "name": "Example"
    },
    "isEnabled": true,
    "reason": "Business reason",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null,
    "createdByAccountId": "77777777-7777-4777-8777-777777777777",
    "createdAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/feature-overrides/{overrideId}/expire

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required); `overrideId` (path, required).

Request: no body

Response: **200** — `TenantFeatureOverrideResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "overrideId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "feature": {
    "featureId": "44444444-4444-4444-8444-444444444444",
    "code": "EXAMPLE_CODE",
    "name": "Example"
  },
  "isEnabled": true,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "createdByAccountId": "77777777-7777-4777-8777-777777777777",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/quota-overrides

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required).

Request — `CreateQuotaOverrideRequest`: 

```json
{
  "quotaId": "55555555-5555-4555-8555-555555555555",
  "limitValue": 1000,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-02T00:00:00Z",
  "effectiveTo": null
}
```

Response: **201** — `TenantQuotaOverrideResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "overrideId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "quota": {
    "quotaId": "55555555-5555-4555-8555-555555555555",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "unit": "members"
  },
  "limitValue": 1000,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "createdByAccountId": "77777777-7777-4777-8777-777777777777",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/admin/tenants/{tenantId}/quota-overrides

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "overrideId": "77777777-7777-4777-8777-777777777777",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "quota": {
      "quotaId": "55555555-5555-4555-8555-555555555555",
      "code": "EXAMPLE_CODE",
      "name": "Example",
      "unit": "members"
    },
    "limitValue": 1000,
    "reason": "Business reason",
    "effectiveFrom": "2026-10-01T00:00:00Z",
    "effectiveTo": null,
    "createdByAccountId": "77777777-7777-4777-8777-777777777777",
    "createdAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/tenants/{tenantId}/quota-overrides/{overrideId}/expire

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: SUPER_ADMIN only. Tenant ACTIVE or SUSPENDED; SUSPENDED only accepts future overrides. Reason required; effectiveFrom cannot be historical; effectiveTo > effectiveFrom; half-open intervals cannot overlap. Quota limit >= 0. Expire keeps history and cannot end a not-yet-started override. CLOSING/CLOSED creation: 409.

Path/query: `tenantId` (path, required); `overrideId` (path, required).

Request: no body

Response: **200** — `TenantQuotaOverrideResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "overrideId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "quota": {
    "quotaId": "55555555-5555-4555-8555-555555555555",
    "code": "EXAMPLE_CODE",
    "name": "Example",
    "unit": "members"
  },
  "limitValue": 1000,
  "reason": "Business reason",
  "effectiveFrom": "2026-10-01T00:00:00Z",
  "effectiveTo": null,
  "createdByAccountId": "77777777-7777-4777-8777-777777777777",
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 


## 11. Support

### GET /api/admin/support-requests

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: none.

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "supportRequestId": "77777777-7777-4777-8777-777777777777",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "requesterAccountId": "77777777-7777-4777-8777-777777777777",
    "category": "TECHNICAL",
    "subject": "Support request",
    "description": "Non-sensitive description",
    "status": "OPEN",
    "createdAt": "2026-10-01T00:00:00Z",
    "resolvedAt": null,
    "accessGrants": [
      {
        "grantId": "77777777-7777-4777-8777-777777777777",
        "supportRequestId": "77777777-7777-4777-8777-777777777777",
        "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
        "scopeCode": "TENANT_PROFILE_READ",
        "reason": "Business reason",
        "grantedAt": "2026-10-01T00:00:00Z",
        "expiresAt": "2026-11-01T00:00:00Z",
        "revokedAt": null
      }
    ]
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/admin/support-requests/{requestId}

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/support-requests/{requestId}/start

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/support-requests/{requestId}/resolve

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/support-requests/{requestId}/close

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/admin/support-requests/{requestId}/access-grants

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required).

Request — `CreateSupportAccessGrantRequest`: 

```json
{
  "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
  "scopeCode": "TENANT_PROFILE_READ",
  "reason": "Business reason",
  "expiresAt": "2026-10-02T00:00:00Z"
}
```

Response: **201** — `SupportAccessGrantResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "grantId": "77777777-7777-4777-8777-777777777777",
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
  "scopeCode": "TENANT_PROFILE_READ",
  "reason": "Business reason",
  "grantedAt": "2026-10-01T00:00:00Z",
  "expiresAt": "2026-11-01T00:00:00Z",
  "revokedAt": null
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### POST /api/admin/support-requests/{requestId}/access-grants/{grantId}/revoke

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `requestId` (path, required); `grantId` (path, required).

Request: no body

Response: **200** — `SupportAccessGrantResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "grantId": "77777777-7777-4777-8777-777777777777",
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
  "scopeCode": "TENANT_PROFILE_READ",
  "reason": "Business reason",
  "grantedAt": "2026-10-01T00:00:00Z",
  "expiresAt": "2026-11-01T00:00:00Z",
  "revokedAt": null
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/support-requests/page

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `tenantId` (path, required); `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `SupportRequestListItemResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "category": "TECHNICAL",
      "subject": "Support request",
      "status": "OPEN",
      "createdAt": "2026-10-01T00:00:00Z",
      "resolvedAt": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/admin/support-requests/page

Role: SUPER_ADMIN. Platform admin or applicant ownership applies; no body-supplied tenant scope.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `page` (query, optional, default 1); `pageSize` (query, optional, default 20).

Request: no body

Response: **200** — `SupportRequestListItemResponsePagedResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "items": [
    {
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "tenantId": "11111111-1111-4111-8111-111111111111",
      "category": "TECHNICAL",
      "subject": "Support request",
      "status": "OPEN",
      "createdAt": "2026-10-01T00:00:00Z",
      "resolvedAt": null
    }
  ],
  "page": 1,
  "pageSize": 1,
  "totalCount": 1,
  "totalPages": 1
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/tenants/{tenantId}/support-requests

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `tenantId` (path, required).

Request — `CreateSupportRequest`: 

```json
{
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description"
}
```

Response: **201** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": []
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/tenants/{tenantId}/support-requests

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "supportRequestId": "77777777-7777-4777-8777-777777777777",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "requesterAccountId": "77777777-7777-4777-8777-777777777777",
    "category": "TECHNICAL",
    "subject": "Support request",
    "description": "Non-sensitive description",
    "status": "OPEN",
    "createdAt": "2026-10-01T00:00:00Z",
    "resolvedAt": null,
    "accessGrants": [
      {
        "grantId": "77777777-7777-4777-8777-777777777777",
        "supportRequestId": "77777777-7777-4777-8777-777777777777",
        "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
        "scopeCode": "TENANT_PROFILE_READ",
        "reason": "Business reason",
        "grantedAt": "2026-10-01T00:00:00Z",
        "expiresAt": "2026-11-01T00:00:00Z",
        "revokedAt": null
      }
    ]
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/support-requests/{requestId}

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `tenantId` (path, required); `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### POST /api/tenants/{tenantId}/support-requests/{requestId}/cancel

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Create: ACTIVE/SUSPENDED tenant; category max 80, subject max 200, description required. OPEN → IN_PROGRESS → RESOLVED → CLOSED (OPEN may resolve directly); only OPEN may cancel. Grant explicit, OPEN/IN_PROGRESS request, future expiry and supported exact scope; duplicate currently valid account/scope: 409. Revoke idempotent. Paging 1..100.

Path/query: `tenantId` (path, required); `requestId` (path, required).

Request: no body

Response: **200** — `SupportRequestResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "supportRequestId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requesterAccountId": "77777777-7777-4777-8777-777777777777",
  "category": "TECHNICAL",
  "subject": "Support request",
  "description": "Non-sensitive description",
  "status": "OPEN",
  "createdAt": "2026-10-01T00:00:00Z",
  "resolvedAt": null,
  "accessGrants": [
    {
      "grantId": "77777777-7777-4777-8777-777777777777",
      "supportRequestId": "77777777-7777-4777-8777-777777777777",
      "grantedToAccountId": "77777777-7777-4777-8777-777777777777",
      "scopeCode": "TENANT_PROFILE_READ",
      "reason": "Business reason",
      "grantedAt": "2026-10-01T00:00:00Z",
      "expiresAt": "2026-11-01T00:00:00Z",
      "revokedAt": null
    }
  ]
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 


## 12. Export

Tenant export storage provider: **NOT CONFIGURED / integration required**. No actual ZIP creation or download URL endpoint is provided. objectAvailable describes stored workflow metadata, not a live object-store existence check. READY requires objectKey, manifest SHA-256, record count and valid generated/expiry dates supplied by a trusted processor. The future export engine must allowlist PlatformTenant-owned non-secret fields; credentials, raw database dumps and other-tenant data are forbidden.

### POST /api/tenants/{tenantId}/exports

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Request allowed for ACTIVE/SUSPENDED/CLOSING only. No body. CLOSED rejects new request. Only metadata is returned; no public generate/complete/download callback. Storage NOT CONFIGURED; REQUESTED does not imply an object exists.

Path/query: `tenantId` (path, required).

Request: no body

Response: **201** — `TenantExportPackageResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "exportPackageId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
  "status": "REQUESTED",
  "objectAvailable": false,
  "objectKey": null,
  "manifestChecksumSha256": null,
  "recordCount": null,
  "generatedAt": null,
  "expiresAt": null,
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). Copy the returned resource ID for later operations.

### GET /api/tenants/{tenantId}/exports

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Request allowed for ACTIVE/SUSPENDED/CLOSING only. No body. CLOSED rejects new request. Only metadata is returned; no public generate/complete/download callback. Storage NOT CONFIGURED; REQUESTED does not imply an object exists.

Path/query: `tenantId` (path, required).

Request: no body

Response: **200**. Mock shape (state-dependent nullable fields and values vary):

```json
[
  {
    "exportPackageId": "77777777-7777-4777-8777-777777777777",
    "tenantId": "11111111-1111-4111-8111-111111111111",
    "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
    "status": "REQUESTED",
    "objectAvailable": false,
    "objectKey": null,
    "manifestChecksumSha256": null,
    "recordCount": null,
    "generatedAt": null,
    "expiresAt": null,
    "createdAt": "2026-10-01T00:00:00Z"
  }
]
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

### GET /api/tenants/{tenantId}/exports/{exportPackageId}

Authorization: operation permission + matching trusted tenant_id; own-tenant ASSOCIATION_ADMIN baseline or existing SUPER_ADMIN bypass also applies. See PT-06/PT-07 permission mapping.

Behavior/validation: Request allowed for ACTIVE/SUSPENDED/CLOSING only. No body. CLOSED rejects new request. Only metadata is returned; no public generate/complete/download callback. Storage NOT CONFIGURED; REQUESTED does not imply an object exists.

Path/query: `tenantId` (path, required); `exportPackageId` (path, required).

Request: no body

Response: **200** — `TenantExportPackageResponse`. Mock shape (state-dependent nullable fields and values vary):

```json
{
  "exportPackageId": "77777777-7777-4777-8777-777777777777",
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "requestedByAccountId": "77777777-7777-4777-8777-777777777777",
  "status": "REQUESTED",
  "objectAvailable": false,
  "objectKey": null,
  "manifestChecksumSha256": null,
  "recordCount": null,
  "generatedAt": null,
  "expiresAt": null,
  "createdAt": "2026-10-01T00:00:00Z"
}
```

Errors: `400`, `401`, `403`, `404`, `409` (common possibilities; see validation rules for triggers). 

## 13. Important FE flows

- Flow A — registration: read active plan/version → create draft → attach document metadata if needed → submit. Preserve applicant ownership; requestedPlanVersionId must be selected before submit.
- Flow B — review: SUPER_ADMIN list/detail → start-review → optionally request-information; applicant responds → approve or reject. Approval returns tenant and initial subscription.
- Flow C — onboarding: approved tenant PENDING → trusted payment moves it to PROVISIONING → IAM preparation must complete → SUPER_ADMIN complete-provisioning → ACTIVE. There is no public payment verification endpoint; production flow depends on Billing/IAM.
- Flow D — workspace: tenant token reads/updates profile, branding and settings only for its tenant; mutations require ACTIVE. UI disables writes in SUSPENDED/CLOSING/CLOSED.
- Flow E — subscription: display explicit catalog selection → renew/change-plan → show PENDING_PAYMENT, planned period and warnings → paid future term stays pending → transition at startsAt activates it. UI must not change effective plan just because paymentVerified=true. History remains queryable.
- Flow F — suspend/close: SUPER_ADMIN suspend/reactivate; reactivate requires current effective subscription. Start-closing freezes new subscription/override/support creation. Optional export must leave REQUESTED/GENERATING before close. CLOSED never hard-deletes data or implies refund.

## 14. Mocking guide

IDs and dates above are fixtures; replace them with copied real IDs and valid current/future timestamps during live testing. All nonnullable request fields should be sent explicitly; value-type omissions may bind to defaults and still fail business validation.
Nullable fields may be null. Arrays are arrays (including empty arrays), not null. Numeric limits/prices are JSON numbers. Settings requests use `value`; responses use `settingValue`. Both are strings, even when valueType is BOOLEAN/NUMBER/JSON.
Support grant scopes are exactly TENANT_PROFILE_READ, TENANT_SETTINGS_READ, TENANT_SUPPORT_DIAGNOSTICS; no wildcard.
Catalog selection dates use UTC; override windows are half-open [from,to). Use now plus a small future offset for live override creation to avoid an already-past timestamp.
No credentials or production tokens are needed for FE mocks. Do not manufacture an API route for trusted integrations.

### DTO field dictionary

Types/nullability below come from generated OpenAPI. For request DTOs, nonnullable is the FE baseline to send; required business checks are described per endpoint. There is no public Inbox/Outbox DTO.

#### AddAssociationRegistrationDocumentRequest

| Field | Type | Nullable |
|---|---|---|
| documentType | string | no |
| fileName | string | no |
| objectKey | string | no |
| mimeType | string | yes |
| checksum | string | yes |


#### AssociationRegistrationApprovalResponse

| Field | Type | Nullable |
|---|---|---|
| associationRegistrationId | string (uuid) | no |
| registrationStatus | AssociationRegistrationStatus | no |
| approvedAt | string (date-time) | no |
| tenant | TenantSummaryResponse | no |
| subscription | TenantSubscriptionResponse | no |


#### AssociationRegistrationDocumentResponse

| Field | Type | Nullable |
|---|---|---|
| associationRegistrationDocumentId | string (uuid) | no |
| documentType | string | no |
| fileName | string | no |
| objectKey | string | no |
| mimeType | string | yes |
| checksum | string | yes |
| uploadedByAccountId | string (uuid) | no |
| createdAt | string (date-time) | no |


#### AssociationRegistrationHistoryResponse

| Field | Type | Nullable |
|---|---|---|
| associationRegistrationHistoryId | string (uuid) | no |
| fromStatus | AssociationRegistrationStatus | yes |
| toStatus | AssociationRegistrationStatus | no |
| reason | string | yes |
| changedByAccountId | string (uuid) | yes |
| changedAt | string (date-time) | no |


#### AssociationRegistrationInformationRequestResponse

| Field | Type | Nullable |
|---|---|---|
| informationRequestId | string (uuid) | no |
| requestedByAccountId | string (uuid) | no |
| requestMessage | string | no |
| status | InformationRequestStatus | no |
| requestedAt | string (date-time) | no |
| respondedAt | string (date-time) | yes |
| responseMessage | string | yes |
| closedAt | string (date-time) | yes |


#### AssociationRegistrationListItemResponse

| Field | Type | Nullable |
|---|---|---|
| associationRegistrationId | string (uuid) | no |
| submittedByAccountId | string (uuid) | no |
| legalName | string | no |
| shortName | string | yes |
| status | AssociationRegistrationStatus | no |
| requestedPlanVersion | RequestedPlanVersionResponse | yes |
| submittedAt | string (date-time) | yes |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |


#### AssociationRegistrationListItemResponsePagedResponse

| Field | Type | Nullable |
|---|---|---|
| items | AssociationRegistrationListItemResponse[] | no |
| page | integer (int32) | no |
| pageSize | integer (int32) | no |
| totalCount | integer (int32) | no |
| totalPages | integer (int32) | no |


#### AssociationRegistrationResponse

| Field | Type | Nullable |
|---|---|---|
| associationRegistrationId | string (uuid) | no |
| submittedByAccountId | string (uuid) | no |
| legalName | string | no |
| shortName | string | yes |
| contactEmail | string | no |
| contactPhone | string | yes |
| addressText | string | yes |
| representativeName | string | no |
| representativeEmail | string | no |
| requestedPlanVersion | RequestedPlanVersionResponse | yes |
| status | AssociationRegistrationStatus | no |
| approvedTenantId | string (uuid) | yes |
| submittedAt | string (date-time) | yes |
| reviewedAt | string (date-time) | yes |
| reviewedByAccountId | string (uuid) | yes |
| rejectionReason | string | yes |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |
| documents | AssociationRegistrationDocumentResponse[] | no |
| informationRequests | AssociationRegistrationInformationRequestResponse[] | no |
| history | AssociationRegistrationHistoryResponse[] | no |


#### CancelSubscriptionRequest

| Field | Type | Nullable |
|---|---|---|
| reason | string | no |
| effectiveMode | string | no |


#### ChangeSubscriptionPlanRequest

| Field | Type | Nullable |
|---|---|---|
| targetPlanVersionId | string (uuid) | no |


#### CreateAssociationRegistrationRequest

| Field | Type | Nullable |
|---|---|---|
| legalName | string | no |
| shortName | string | yes |
| contactEmail | string | no |
| contactPhone | string | yes |
| addressText | string | yes |
| representativeName | string | no |
| representativeEmail | string | no |
| requestedPlanVersionId | string (uuid) | yes |


#### CreateFeatureDefinitionRequest

| Field | Type | Nullable |
|---|---|---|
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |


#### CreateFeatureOverrideRequest

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |
| isEnabled | boolean | no |
| reason | string | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |


#### CreatePlanVersionFeatureRequest

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |


#### CreatePlanVersionQuotaRequest

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| limitValue | number (double) | no |


#### CreatePlanVersionRequest

| Field | Type | Nullable |
|---|---|---|
| versionNo | integer (int32) | no |
| priceAmount | number (double) | no |
| billingPeriod | BillingPeriod | yes |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |
| features | CreatePlanVersionFeatureRequest[] | no |
| quotas | CreatePlanVersionQuotaRequest[] | no |


#### CreatePlatformPlanRequest

| Field | Type | Nullable |
|---|---|---|
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |


#### CreateQuotaDefinitionRequest

| Field | Type | Nullable |
|---|---|---|
| code | string | no |
| name | string | no |
| unit | string | no |
| description | string | yes |


#### CreateQuotaOverrideRequest

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| limitValue | number (double) | no |
| reason | string | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |


#### CreateSupportAccessGrantRequest

| Field | Type | Nullable |
|---|---|---|
| grantedToAccountId | string (uuid) | no |
| scopeCode | string | no |
| reason | string | no |
| expiresAt | string (date-time) | no |


#### CreateSupportRequest

| Field | Type | Nullable |
|---|---|---|
| category | string | no |
| subject | string | no |
| description | string | no |


#### EffectiveEntitlementsResponse

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| tenantOperational | boolean | no |
| evaluatedAt | string (date-time) | no |
| features | EffectiveFeatureResponse[] | no |


#### EffectiveFeatureResponse

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |
| code | string | no |
| name | string | no |
| isEnabled | boolean | no |
| platformEnabled | boolean; equals legacy isEnabled | no |
| tenantEnabled | boolean; explicit preference or default true | no |
| operationalEnabled | boolean; ACTIVE tenant AND platformEnabled AND tenantEnabled | no |
| source | string | no |
| overrideId | string (uuid) | yes |
| effectiveFrom | string (date-time) | yes |
| effectiveTo | string (date-time) | yes |


#### EffectiveQuotaResponse

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| code | string | no |
| name | string | no |
| unit | string | no |
| limitValue | number (double) | no |
| source | string | no |
| overrideId | string (uuid) | yes |
| effectiveFrom | string (date-time) | yes |
| effectiveTo | string (date-time) | yes |


#### EffectiveQuotasResponse

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| tenantOperational | boolean | no |
| evaluatedAt | string (date-time) | no |
| quotas | EffectiveQuotaResponse[] | no |


#### FeatureDefinitionResponse

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |


#### FeatureSummaryResponse

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |
| code | string | no |
| name | string | no |


#### PlanVersionFeatureResponse

| Field | Type | Nullable |
|---|---|---|
| featureId | string (uuid) | no |
| code | string | no |
| name | string | no |
| status | CatalogStatus | no |


#### PlanVersionQuotaResponse

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| code | string | no |
| name | string | no |
| unit | string | no |
| limitValue | number (double) | no |


#### PlanVersionResponse

| Field | Type | Nullable |
|---|---|---|
| planVersionId | string (uuid) | no |
| planId | string (uuid) | no |
| versionNo | integer (int32) | no |
| priceAmount | number (double) | no |
| billingPeriod | BillingPeriod | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |
| createdAt | string (date-time) | no |
| features | PlanVersionFeatureResponse[] | no |
| quotas | PlanVersionQuotaResponse[] | no |


#### PlanVersionSummaryResponse

| Field | Type | Nullable |
|---|---|---|
| planVersionId | string (uuid) | no |
| versionNo | integer (int32) | no |
| priceAmount | number (double) | no |
| billingPeriod | BillingPeriod | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |


#### PlatformPlanDetailResponse

| Field | Type | Nullable |
|---|---|---|
| planId | string (uuid) | no |
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |
| createdAt | string (date-time) | no |
| versions | PlanVersionResponse[] | no |


#### PlatformPlanListItemResponse

| Field | Type | Nullable |
|---|---|---|
| planId | string (uuid) | no |
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |
| versions | PlanVersionSummaryResponse[] | no |


#### PlatformPlanResponse

| Field | Type | Nullable |
|---|---|---|
| planId | string (uuid) | no |
| code | string | no |
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |
| createdAt | string (date-time) | no |


#### ProblemDetails

| Field | Type | Nullable |
|---|---|---|
| type | string | yes |
| title | string | yes |
| status | integer (int32) | yes |
| detail | string | yes |
| instance | string | yes |


#### QuotaChangeWarning

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| usageValue | number (double) | no |
| targetLimit | number (double) | no |
| code | string | no |


#### QuotaDefinitionResponse

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| code | string | no |
| name | string | no |
| unit | string | no |
| description | string | yes |


#### QuotaSummaryResponse

| Field | Type | Nullable |
|---|---|---|
| quotaId | string (uuid) | no |
| code | string | no |
| name | string | no |
| unit | string | no |


#### RejectAssociationRegistrationRequest

| Field | Type | Nullable |
|---|---|---|
| reason | string | no |


#### RenewSubscriptionRequest

| Field | Type | Nullable |
|---|---|---|
| targetPlanVersionId | string (uuid) | no |


#### RequestRegistrationInformationRequest

| Field | Type | Nullable |
|---|---|---|
| message | string | no |


#### RequestedPlanVersionResponse

| Field | Type | Nullable |
|---|---|---|
| planVersionId | string (uuid) | no |
| planId | string (uuid) | no |
| planCode | string | no |
| planName | string | no |
| versionNo | integer (int32) | no |
| priceAmount | number (double) | no |
| billingPeriod | BillingPeriod | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |


#### RespondRegistrationInformationRequest

| Field | Type | Nullable |
|---|---|---|
| message | string | no |


#### SubscriptionChangeResponse

| Field | Type | Nullable |
|---|---|---|
| subscription | SubscriptionResponse | no |
| warnings | QuotaChangeWarning[] | no |


#### SubscriptionPlanResponse

| Field | Type | Nullable |
|---|---|---|
| planId | string (uuid) | no |
| planVersionId | string (uuid) | no |
| versionNo | integer (int32) | no |
| priceAmount | number (double) | no |
| billingPeriod | BillingPeriod | no |


#### SubscriptionResponse

| Field | Type | Nullable |
|---|---|---|
| subscriptionId | string (uuid) | no |
| tenantId | string (uuid) | no |
| planVersion | SubscriptionPlanResponse | no |
| status | TenantSubscriptionStatus | no |
| startsAt | string (date-time) | no |
| endsAt | string (date-time) | no |
| autoRenew | boolean | no |
| billingInvoiceId | string (uuid) | yes |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| operation | SubscriptionOperation | no |
| cancelAtPeriodEnd | boolean | no |
| cancellationReason | string | yes |
| cancelledAt | string (date-time) | yes |
| paymentVerified | boolean | no |
| tenantOperational | boolean | no |


#### SubscriptionResponsePagedResponse

| Field | Type | Nullable |
|---|---|---|
| items | SubscriptionResponse[] | no |
| page | integer (int32) | no |
| pageSize | integer (int32) | no |
| totalCount | integer (int32) | no |
| totalPages | integer (int32) | no |


#### SupportAccessGrantResponse

| Field | Type | Nullable |
|---|---|---|
| grantId | string (uuid) | no |
| supportRequestId | string (uuid) | no |
| grantedToAccountId | string (uuid) | no |
| scopeCode | string | no |
| reason | string | no |
| grantedAt | string (date-time) | no |
| expiresAt | string (date-time) | no |
| revokedAt | string (date-time) | yes |


#### SupportRequestListItemResponse

| Field | Type | Nullable |
|---|---|---|
| supportRequestId | string (uuid) | no |
| tenantId | string (uuid) | no |
| category | string | no |
| subject | string | no |
| status | SupportRequestStatus | no |
| createdAt | string (date-time) | no |
| resolvedAt | string (date-time) | yes |


#### SupportRequestListItemResponsePagedResponse

| Field | Type | Nullable |
|---|---|---|
| items | SupportRequestListItemResponse[] | no |
| page | integer (int32) | no |
| pageSize | integer (int32) | no |
| totalCount | integer (int32) | no |
| totalPages | integer (int32) | no |


#### SupportRequestResponse

| Field | Type | Nullable |
|---|---|---|
| supportRequestId | string (uuid) | no |
| tenantId | string (uuid) | no |
| requesterAccountId | string (uuid) | no |
| category | string | no |
| subject | string | no |
| description | string | no |
| status | SupportRequestStatus | no |
| createdAt | string (date-time) | no |
| resolvedAt | string (date-time) | yes |
| accessGrants | SupportAccessGrantResponse[] | no |


#### TenantActivationResult

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| subscriptionId | string (uuid) | no |
| tenantStatus | string | no |
| subscriptionStatus | string | no |
| startsAt | string (date-time) | no |
| endsAt | string (date-time) | no |
| provisionedAt | string (date-time) | yes |
| activatedAt | string (date-time) | yes |
| wasAlreadyActive | boolean | no |


#### TenantBrandingResponse

| Field | Type | Nullable |
|---|---|---|
| logoObjectKey | string | yes |
| faviconObjectKey | string | yes |
| primaryColor | string | yes |
| secondaryColor | string | yes |
| updatedAt | string (date-time) | no |


#### TenantDetailResponse

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| tenantCode | string | no |
| legalName | string | no |
| status | TenantStatus | no |
| timezone | string | no |
| locale | string | no |
| provisionedAt | string (date-time) | yes |
| activatedAt | string (date-time) | yes |
| closedAt | string (date-time) | yes |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |
| profile | TenantProfileResponse | yes |
| branding | TenantBrandingResponse | yes |
| currentSubscription | TenantSubscriptionResponse | yes |
| sourceAssociationRegistrationId | string (uuid) | yes |
| statusHistory | TenantStatusHistoryResponse[] | no |


#### TenantExportPackageResponse

| Field | Type | Nullable |
|---|---|---|
| exportPackageId | string (uuid) | no |
| tenantId | string (uuid) | no |
| requestedByAccountId | string (uuid) | no |
| status | TenantExportPackageStatus | no |
| objectAvailable | boolean | no |
| objectKey | string | yes |
| manifestChecksumSha256 | string | yes |
| recordCount | integer (int64) | yes |
| generatedAt | string (date-time) | yes |
| expiresAt | string (date-time) | yes |
| createdAt | string (date-time) | no |


#### TenantFeatureOverrideResponse

| Field | Type | Nullable |
|---|---|---|
| overrideId | string (uuid) | no |
| tenantId | string (uuid) | no |
| feature | FeatureSummaryResponse | no |
| isEnabled | boolean | no |
| reason | string | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |
| createdByAccountId | string (uuid) | no |
| createdAt | string (date-time) | no |


#### TenantLifecycleRequest

| Field | Type | Nullable |
|---|---|---|
| reason | string | no |


#### TenantLifecycleResponse

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| status | TenantStatus | no |
| activatedAt | string (date-time) | yes |
| closedAt | string (date-time) | yes |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |
| wasAlreadyApplied | boolean | no |


#### TenantProfileResponse

| Field | Type | Nullable |
|---|---|---|
| displayName | string | no |
| shortName | string | yes |
| description | string | yes |
| websiteUrl | string | yes |
| contactEmail | string | yes |
| contactPhone | string | yes |
| addressText | string | yes |
| updatedAt | string (date-time) | no |


#### TenantQuotaOverrideResponse

| Field | Type | Nullable |
|---|---|---|
| overrideId | string (uuid) | no |
| tenantId | string (uuid) | no |
| quota | QuotaSummaryResponse | no |
| limitValue | number (double) | no |
| reason | string | no |
| effectiveFrom | string (date-time) | no |
| effectiveTo | string (date-time) | yes |
| createdByAccountId | string (uuid) | no |
| createdAt | string (date-time) | no |


#### TenantSettingResponse

| Field | Type | Nullable |
|---|---|---|
| tenantSettingId | string (uuid) | no |
| settingKey | string | no |
| settingValue | string | no |
| valueType | TenantSettingValueType | no |
| updatedAt | string (date-time) | no |


#### TenantStatusHistoryResponse

| Field | Type | Nullable |
|---|---|---|
| historyId | string (uuid) | no |
| fromStatus | TenantStatus | yes |
| toStatus | TenantStatus | no |
| reason | string | yes |
| changedByAccountId | string (uuid) | yes |
| changedAt | string (date-time) | no |


#### TenantSubscriptionResponse

| Field | Type | Nullable |
|---|---|---|
| subscriptionId | string (uuid) | no |
| planVersionId | string (uuid) | no |
| status | TenantSubscriptionStatus | no |
| startsAt | string (date-time) | no |
| endsAt | string (date-time) | no |
| autoRenew | boolean | no |
| billingInvoiceId | string (uuid) | yes |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |


#### TenantSummaryResponse

| Field | Type | Nullable |
|---|---|---|
| tenantId | string (uuid) | no |
| tenantCode | string | no |
| legalName | string | no |
| status | TenantStatus | no |
| timezone | string | no |
| locale | string | no |
| createdAt | string (date-time) | no |
| updatedAt | string (date-time) | no |
| version | integer (int64) | no |
| currentSubscription | TenantSubscriptionResponse | yes |


#### TenantSummaryResponsePagedResponse

| Field | Type | Nullable |
|---|---|---|
| items | TenantSummaryResponse[] | no |
| page | integer (int32) | no |
| pageSize | integer (int32) | no |
| totalCount | integer (int32) | no |
| totalPages | integer (int32) | no |


#### TenantUsageResponse

| Field | Type | Nullable |
|---|---|---|
| usageSnapshotId | string (uuid) | no |
| quota | QuotaSummaryResponse | no |
| usageValue | number (double) | no |
| effectiveLimit | number (double) | yes |
| percentageUsed | number (double) | yes |
| periodStart | string (date-time) | no |
| periodEnd | string (date-time) | no |
| capturedAt | string (date-time) | no |


#### UpdateAssociationRegistrationRequest

| Field | Type | Nullable |
|---|---|---|
| legalName | string | no |
| shortName | string | yes |
| contactEmail | string | no |
| contactPhone | string | yes |
| addressText | string | yes |
| representativeName | string | no |
| representativeEmail | string | no |
| requestedPlanVersionId | string (uuid) | yes |


#### UpdateFeatureDefinitionRequest

| Field | Type | Nullable |
|---|---|---|
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |


#### UpdatePlatformPlanRequest

| Field | Type | Nullable |
|---|---|---|
| name | string | no |
| description | string | yes |
| status | CatalogStatus | no |


#### UpdateQuotaDefinitionRequest

| Field | Type | Nullable |
|---|---|---|
| name | string | no |
| unit | string | no |
| description | string | yes |


#### UpdateTenantBrandingRequest

| Field | Type | Nullable |
|---|---|---|
| logoObjectKey | string | yes |
| faviconObjectKey | string | yes |
| primaryColor | string | yes |
| secondaryColor | string | yes |


#### UpdateTenantProfileRequest

| Field | Type | Nullable |
|---|---|---|
| displayName | string | no |
| shortName | string | yes |
| description | string | yes |
| websiteUrl | string | yes |
| contactEmail | string | yes |
| contactPhone | string | yes |
| addressText | string | yes |


#### UpsertTenantSettingRequest

| Field | Type | Nullable |
|---|---|---|
| value | string | no |
| valueType | TenantSettingValueType | no |


#### WithdrawAssociationRegistrationRequest

| Field | Type | Nullable |
|---|---|---|
| reason | string | yes |




## Unified association package editor — 2026-10-10

SUPER_ADMIN POST/PUT `/api/admin/platform/plans[/{id}]` accepts the full package
configuration in one transaction. GET admin plans now includes `configuration` (latest
full PlanVersion, nullable). Create code is optional and generated server-side.
The request is metadata plus:

```json
{"configuration":{"priceAmount":120000,"billingPeriod":"MONTHLY","effectiveFrom":null,"effectiveTo":null,"expectedPlanVersionId":null,"features":[{"code":"MEMBERSHIP_ACTIVATION","quotas":[{"code":"ACTIVE_MEMBERS","limitValue":100}]},{"code":"EVENT_CREATION","quotas":[{"code":"EVENTS_PER_MONTH","limitValue":5}]},{"code":"AI_ACCESS","quotas":[]}]}}
```

Edit sends the original latest PlanVersion UUID as expectedPlanVersionId; stale writes
return 409 with no partial metadata changes. Dates control the sale/selection window.
Subscription duration remains calendar MONTHLY/QUARTERLY/YEARLY and is calculated at
activation according to the purchased version. Changed configuration creates a successor;
the established package billing period is fixed. Unified edit and legacy version publishing
reject a different period with 400 and no partial writes. Web displays that period disabled;
another period requires a separate package.
metadata/status-only changes retain the version. INACTIVE stops new sales/renewals,
while already purchased terms keep their original rights and expiry.

Catalog quotas expose featureCode: ACTIVE_MEMBERS belongs to MEMBERSHIP_ACTIVATION,
EVENTS_PER_MONTH belongs to EVENT_CREATION. Missing selected feature denies its enforced
operation; selected feature with no limit is unlimited; zero admits no new increases.
AI_ACCESS, VOTING and MEMBER_REFERRAL use their existing consumers and no invented quotas.
See `services/platform-tenant-service/docs/CATALOG-AND-QUOTA-ENFORCEMENT.md` for exact gates
and the required data-only migration preserving existing implicit core rights.
