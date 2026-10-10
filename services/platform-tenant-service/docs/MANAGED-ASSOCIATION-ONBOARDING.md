# Super Admin managed association onboarding

Super Admin creates the association and its new administrator account. Ordinary accounts cannot
create or submit association registrations. Existing registration history and the SA-only legacy
review endpoints remain available; they no longer provide an ordinary-account self-registration path.

## Public contracts

- `POST /api/admin/tenants`: live SUPER_ADMIN only. Body: `clientRequestId` (UUID), `legalName`,
  optional `shortName`, `contactEmail`, optional `contactPhone`/`addressText`, `administratorEmail`,
  `administratorName`. Returns 201 with `tenantId`, `registrationId`, `administratorAccountId`,
  `emailAccepted`. Never returns the password. An existing email is a conflict, not a password reset.
- `GET /api/association-registrations/mine/page` and `GET /api/association-registrations/{id}`:
  the assigned administrator may read their own association before any active AA role exists.
- `POST /api/association-registrations/{id}/select-plan`: authenticated registration owner only,
  APPROVED registration, PENDING Tenant, currently selectable PlanVersion. Body: `planVersionId`.
  Returns 200 with `subscriptionId`. Same selected plan replays; a different plan conflicts.
- Existing owned initial invoice/payment endpoints remain the narrow pre-activation access path.
  A payment return never establishes payment authority.

## Service-owned state and credentials

Platform creates PENDING Tenant/Profile, an APPROVED association record owned by the new administrator,
and the existing IAM PREPARE outbox intent. `SubmittedByAccountId` is reused as owner metadata;
no new schema is introduced. No plan or subscription is created on the administrator's behalf.

IAM authenticates the private `POST /api/internal/platform-tenant/access/administrator` with the existing
tenant-bound Platform RS256 credentials/scope, and rechecks the supplied actor's current SYSTEM SA
assignment. It generates a cryptographically random password, validates/hashes it using the existing
password mechanisms, and creates an administratively provisioned invitation-origin account.
The raw password is never returned or stored in Inbox/Outbox. Welcome delivery happens after commit
through IAM's existing Notification gRPC transport and restricted REST fallback. The credential's
existing `MustChangePassword` flag is set; this task does not introduce a new login enforcement flow.
The welcome email directs the user to the existing account password-change page.

Request identity fences retries in both services. Reuse the same `clientRequestId` after an ambiguous
creation failure; do not change it to retry. IAM and Platform use separate transactions, so the IAM
account may already exist if Platform persistence subsequently fails. Identical command replay recovers
that account without replacing its credential. No transaction or database lock spans a network call.

`emailAccepted` means Notification reported SENT/SMTP acceptance, not inbox delivery. A failed or
unconfirmed delivery does not roll back an already-created account. Passwords are not retained for
durable welcome retries; the existing Forgot Password workflow is the recovery path. An identical
provisioning replay does not generate another password or resend it.

## Plan/payment/access

The administrator selects a plan. Platform locks the owned registration and Tenant and creates one
INITIAL/PENDING_PAYMENT subscription plus the existing immutable Billing invoice-request outbox.
Billing remains authoritative for PLATFORM_SUBSCRIPTION + SubscriptionId, payment verification and
RabbitMQ payment delivery. Existing provisioning activates Tenant/Subscription then IAM AA access.
Operational workspace access still requires valid live IAM authority, ACTIVE Tenant and current ACTIVE
Subscription. Pending administrator access grants only ownership-based onboarding/payment operations.

## Notification setup and staff invitations

The new IAM-only logical template `ASSOCIATION_ADMIN_WELCOME` maps to
`ASSOCIATION_ADMIN_WELCOME_EMAIL` with `displayName`, `temporaryPassword`, `actionUrl`.
The reference catalog installs a missing template/version through the existing seed; versions remain
INACTIVE until an administrator activates them. Configure ACTIVE global PLATFORM_SMTP, enable the IAM
email adapter/trust and activate this template before creating an association. Do not expose the private
delivery/provisioning endpoints through Gateway. Company credentials/whitelist remain separate.

Staff invitation create/list/detail/cancel/resend are restricted to current SYSTEM ASSOCIATION_ADMIN
and live permissions within their TENANT or an authoritatively related UNIT. Super Admin cannot manage
these invitations. Acceptance remains recipient-bound and revalidates the original grantor.

Manual CUSTOM role grant/revoke is also Association administration. It requires a current SYSTEM
ASSOCIATION_ADMIN covering the target TENANT or authoritative child UNIT, in addition to the existing
session/MFA, permission, role-owner and delegation checks. PLATFORM SUPER_ADMIN coverage alone cannot
grant/revoke staff assignments. SYSTEM assignments continue through trusted provisioning only.

Web entry points: `/admin/tenants/new`, `/association-registration` (assigned associations/initial plans),
and `/association/access/invitations` plus `/association/access/assignments` (Association staff).
The Super Admin assignment route is unmounted. Public creation/edit routes are unmounted.
No runtime database changes, real email delivery or production deployment are part of source verification.
