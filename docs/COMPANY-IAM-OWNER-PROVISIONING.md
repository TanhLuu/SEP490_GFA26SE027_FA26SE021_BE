# Company → IAM Business Owner provisioning

## Authoritative source and transaction

`RegistrationService.TransitionAsync(APPROVED)` requires a live Super Admin,
the expected registration version, `UNDER_REVIEW`, and a Company still in
`PENDING_VERIFICATION`. The applicant account comes from the stored registration,
never from an approval DTO or email lookup.

The Company transaction saves `APPROVED`, reviewer/history, Company `ACTIVE`,
`VerifiedAt`, and `BusinessRegistrationApproved` outbox evidence together.
Its payload contains `registrationId`, `companyId`, `applicantAccountId`,
`approvedAt`, and `lifecycleVersion` (the Company version committed at approval).
This version is an immutable approval fence; profile updates do not request another grant.
No IAM network request runs in that transaction. Draft, submitted, rejected,
and under-review states produce no owner provisioning.

The worker consumes only that outbox event type. Before delivery it correlates
the payload with its local approved registration, applicant, active/verified
Company, decision time, and version. Other service databases are never queried.
Legacy pending baseline approvals with four payload fields acquire their version
once under the worker's claim before first delivery. Subsequent retries reuse it.

## Trusted delivery contract

Company sends `POST /api/internal/company/owner-access` directly to IAM:

```json
{
  "commandId": "<persisted outbox event ID>",
  "accountId": "<stored applicant account ID>",
  "companyId": "<approved Company ID>",
  "lifecycleVersion": 1,
  "action": "ACTIVATE"
}
```

The accepted action is only `ACTIVATE`. IAM fixes the grant to canonical
`SYSTEM BUSINESS_OWNER`, `COMPANY`, and the supplied Company ID. Arbitrary role,
permission, and scope fields are rejected. No CUSTOM role is created.

The response is `{ state, alreadyApplied, assignmentId }`: `ACTIVE` identifies
the existing active assignment. `INACTIVE` with no assignment ID means previously
applied evidence is now superseded by IAM revocation/expiry; retry cannot restore it.

S2S uses the project's existing RS256 machine-JWT pattern with separate Company
trust: `sub` and `service` are `company-membership-service`, audience is
`iam-service`, scope is `iam.company-owner.manage`, and `company_id` must match
the body. A configured issuer, key ID, RSA public key, short lifetime (at most
300 seconds), and nonempty JTI are required. User session claims are forbidden.
The Company sender caches short-lived credentials only in memory, invalidates
them on key rotation, requires HTTPS and an explicit destination authority,
and disables redirects. Tokens and signing material are never logged.

The Gateway's existing internal-path boundary blocks this API. No public
Gateway provisioning route or end-user bearer-token forwarding was added.

## Deployment configuration

Apply Company migration `AddCompanyOwnerOutboxDelivery` before enabling delivery.
Provision secrets using the deployment's external configuration mechanism.
No signing keys belong in committed configuration or frontend bundles.

Company settings:

| Setting | Meaning |
| --- | --- |
| `IamOwnerProvisioning:Enabled` | Explicitly enable the worker; default false |
| `IamOwnerProvisioning:BaseUrl` | Root HTTPS URL of the IAM service |
| `IamOwnerProvisioning:AllowedAuthority` | Exact allowed host and port |
| `IamCompanyServiceAuthentication:Issuer` | Company machine issuer |
| `IamCompanyServiceAuthentication:KeyId` | Trusted signing key ID |
| `IamCompanyServiceAuthentication:PrivateKeyPem` | Externally supplied RSA private key, at least 2048 bits |
| `IamCompanyServiceAuthentication:TokenLifetimeSeconds` | 60–300; default 120 |

IAM settings:

| Setting | Meaning |
| --- | --- |
| `CompanyServiceAuthentication:Issuer` | Same Company issuer |
| `CompanyServiceAuthentication:KeyId` | Same key ID |
| `CompanyServiceAuthentication:PublicKeyPem` | Matching RSA public key |

The canonical IAM authorization catalog must already be seeded. Missing trust
or dependency availability never prevents local approval from committing.
After configuration is corrected, durable outbox retry supplies the grant.

## Idempotency, stale evidence and recovery

Company claims one due row using `FOR UPDATE SKIP LOCKED`, a random claim token,
and a 60-second lease, then commits before HTTP. The HTTP timeout is 10 seconds.
Acknowledgement updates compare the current claim and unexpired lease, preventing
a previous worker from overwriting another worker's result. A process crash or
lost acknowledgement leaves evidence reclaimable; the same command ID and body
are redelivered.

IAM serializes processing with its existing cross-process RBAC transaction lock.
The Inbox, canonical assignment, and IAM audit outbox commit atomically. A
savepoint rolls back grant effects on processor failure while preserving failed
Inbox identity evidence. Reusing a command ID with a changed payload is rejected,
including after failure. Account eligibility, role availability, global active
assignment policy, and existing Platform admin reservations remain enforced.

An already active canonical owner assignment is returned without another grant.
Processed Company evidence fences subsequent duplicate or stale commands.
Approval is a single provisioning point: a new transport ID or a higher version
also cannot resurrect an owner assignment that IAM has revoked or expired.
Another applicant for an already provisioned Company is rejected.

Network failures, timeouts, rejected IAM requests, missing accounts/roles, and
temporary processor failures retain `FAILED` Company evidence and retry with
bounded exponential delay: 5 seconds up to 300 seconds. There is no destructive
retry exhaustion. Correct the account/catalog/trust/role conflict and allow
the same evidence to retry. Diagnostics contain safe codes, never provider
response bodies, request tokens, or exception messages.

Invalid local approval evidence is quarantined (`FAILED`, `next_attempt_at = NULL`)
without calling IAM. Operators must investigate the authoritative registration
and Company before rescheduling that same event. Do not fabricate a new applicant
or event ID to bypass integrity checks. To reschedule an investigated event,
set its `next_attempt_at` to the current UTC time while leaving its event ID and
payload intact, only when no live claim exists. Published evidence requires no retry.

## Lifecycle, Platform and frontend findings

Current Company source defines approval activation but no implemented later
Company suspension/deactivation/closure workflow or owner-revocation contract.
Whether those states revoke, suspend, or preserve the IAM assignment remains
an unresolved product/backend rule. This change does not invent one.

Platform → IAM is unchanged: approval prepares the Association admin, verified
payment starts provisioning, completion requires published preparation, and
activation delivers `ASSOCIATION_ADMIN @ TENANT`. Existing IAM Platform tests
remain the regression checks.

Existing `GET /api/accounts/me/permissions` confirms live authority for a supplied
Company ID but cannot discover an unknown ID. Assignment-list APIs also require
an explicit scope. Current Web/Mobile Company access pages require a manually
supplied Company reference; initial login only discovers PLATFORM. Web's current
registration detail does not show Company ID, so automatic discovery is a real
contract gap.

A minimal self-only `GET /api/accounts/me/company-access` now derives Company ID
from the caller's active canonical IAM assignment and invokes the existing live
permission evaluator. It accepts no account/role/company selectors, returns the
existing effective-permissions shape, or `204` when no effective owner context
exists. Unauthenticated calls are rejected; revoked/expired roles are not returned.
It adds no general RBAC discovery framework.

Web and Mobile remain read-only. Their current known-scope verification works
once IAM grants the owner role, and `APPROVED` alone never grants access. They do
not automatically call the new discovery endpoint yet; connecting that seam is
a separately reported frontend integration gap, not a silent authority inference.

## Verification scope

Company PostgreSQL integration checks cover approval evidence, transaction
boundaries, unavailable-IAM retry, lost acknowledgement/lease reclaim, legacy
approval compatibility, and invalid-evidence quarantine. IAM HTTP integration
checks cover actual SYSTEM role assignment, S2S boundaries, exact replay,
integrity conflicts, stale evidence after revocation, failed processor recovery,
self-only discovery, and live scoped permissions. Existing service tests/builds
and migration model checks are run separately.

These are isolated service integration hosts with real PostgreSQL; Company
authorization/delivery doubles are explicit in their fixture. They do not prove
a fully deployed cross-service/browser E2E flow.
