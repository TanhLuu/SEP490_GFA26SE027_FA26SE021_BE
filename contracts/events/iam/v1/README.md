# IAM event contracts v1

These are wire contracts, not shared database/domain models. No broker or gRPC protocol is selected by this directory.
Use camelCase JSON for the envelope (for example `JsonSerializerOptions(JsonSerializerDefaults.Web)`).
`envelope.schema.json` defines metadata; `incoming-role-events.schema.json` fixes producer/type/version/payload combinations.
Schema validation supplements, and never replaces, authenticated producer identity and IAM policy checks.

## Delivery and trust

Publisher adapters must await actual destination acceptance before returning success. A local DB commit can fail after acceptance:
**delivery is at least once**. Preserve eventId, occurredAt, payloadVersion and payload on every retry.
Consumers must retain an Inbox keyed by eventId and reject altered duplicates. Do not mutate a failed event under its original ID.

An incoming adapter must authenticate the service independently (broker credentials/ACLs or equivalent service identity),
then pass that identity separately to `IIntegrationEventReceiver.ReceiveAsync`. Never trust a frontend header or self-asserted producer.
Create a fresh dependency-injection scope per delivery; never concurrently share an EF-backed receiver across deliveries.
Reject oversized raw messages before JSON parsing (default IAM payload budget 64 KiB), deeply nested input and duplicate JSON fields;
then enforce the exact schema and IAM receiver validation. There is no public HTTP event receiver.

## Incoming V1 contracts

| Type | Producer | Exact payload | Effect |
| --- | --- | --- | --- |
| AssociationAdminAccessGrantedV1 | platform-tenant-service | accountId, tenantId | Grant ASSOCIATION_ADMIN at TENANT |
| AssociationAdminAccessRevokedV1 | platform-tenant-service | accountId, tenantId | Revoke that account's canonical role at that tenant only |
| BusinessOwnerAccessGrantedV1 | company-membership-service | accountId, companyId | Grant BUSINESS_OWNER at COMPANY |
| BusinessOwnerAccessRevokedV1 | company-membership-service | accountId, companyId | Revoke that account's canonical role at that company only |

All payload identifiers must be nonempty UUIDs, occurredAt must use UTC, payloadVersion must equal 1, and unknown fields are forbidden.
Platform/Tenant owns tenant IDs; Company/Membership owns company/unit IDs. IAM stores external UUIDs without cross-database FKs/queries.
The IAM account must already be active and email verified for grants. GrantSourceType is DOMAIN_EVENT and GrantSourceId is eventId.
Revocation preserves the original grant provenance; the outgoing event's causationId identifies the revoke event.
Association Admin changes reuse security-stamp/session invalidation and mandatory MFA. Business Owner alone does not mandate MFA.
Independent grants for an already active exact assignment are conflicts, not permission to replace its provenance.
Producers must serialize the lifecycle per account/role/target; these V1 events do not implement out-of-order reconciliation.

Inbox processing and resulting local role/session/Outbox writes are one transaction. Successful duplicates have no effect.
Failed attempts roll back business effects, then retain a safe FAILED status and bounded retry count. Retries preserve the same envelope.
Object field ordering is immaterial. Type, producer, version, aggregate, occurrence time and payload changes under the same ID are rejected.
Occurrence time equality uses PostgreSQL microsecond precision; sub-microsecond .NET clock ticks cannot create a false mismatch.
Correlation is diagnostic only; each outgoing causationId points to its triggering incoming eventId.

## Outgoing IAM events

Producer is `iam-service`; payloadVersion is 1. Existing event names and business payload field casing are preserved
by the existing business event contracts; only the enclosing transport envelope uses camelCase.
`_integration` and `_dispatch` are reserved persistence metadata and are removed before publication.
Payloads are explicit projections (identifiers, action/scope, timestamps, bounded reason), never serialized EF entities.
IAM owns the following outgoing catalog. All 38 event types commit atomically to its local Outbox;
their presence is not evidence of completed remote delivery.

| Family | Complete event names | Aggregate |
| --- | --- | --- |
| Account lifecycle | AccountRegistered, AccountEmailVerified, PasswordResetRequested, PasswordResetCompleted, PasswordChanged | Account |
| Authentication/session | AccountTemporarilyLocked, AccountLoggedIn, RefreshTokenReuseDetected, DeviceRevoked, AllSessionsRevoked, SessionRevoked | Account |
| MFA | MfaEnabled, MfaResetCompleted, MfaRecoveryCodeUsed, MfaMandatoryEnrollmentCompleted, MfaRecoveryCodesRegenerated, MfaDisabled | Account |
| Custom RBAC | CustomRoleCreated, CustomRoleUpdated, CustomRoleActivated, CustomRoleDeactivated, RolePermissionsChanged | Role |
| Custom assignments | RoleAssignmentGranted, RoleAssignmentRevoked | AccountRoleAssignment |
| Trusted system roles | SystemRoleAssignmentGranted, SystemRoleAssignmentRevoked, SuperAdminBootstrapped | AccountRoleAssignment |
| Invitations | AccessInvitationCreated, AccessInvitationResent, AccessInvitationCancelled, AccessInvitationAccepted | AccessInvitation |
| Invited account | InvitedAccountCreated | Account |
| Administration | AccountSuspended, AccountReactivated, AccountLocked, AccountUnlocked, AccountDeactivated, AccountSessionsForceRevoked | Account |

AccountLoggedIn is also emitted for OTP login. Invitation acceptance emits RoleAssignmentGranted
with safe invitation provenance in its existing V1 projection. Business field casing and event versions are unchanged.
See the [IAM service README](../../../../services/iam-service/README.md#integration-and-operations) for operational configuration.
Consumers should tolerate additive metadata while rejecting unsupported payload versions.

Notification and Insights/Audit are scaffolds with no consumer contract or Inbox to wire today.
This directory does not claim delivery to them. Account-action and invitation raw tokens require separate confidential delivery
adapters; they must never be placed in ordinary events, logs, Inbox/Outbox payloads or audit records.
Passwords/hashes, JWTs, refresh tokens/hashes, recovery codes/hashes, TOTP secrets and encryption/signing keys are prohibited.
