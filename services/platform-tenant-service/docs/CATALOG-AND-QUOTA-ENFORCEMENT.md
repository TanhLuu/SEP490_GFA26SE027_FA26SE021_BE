# Platform catalog and enforced quotas

## Catalog

### Service-owned benefit declarations

`GET /api/admin/platform/catalog-capabilities` aggregates the versioned
`contracts/package-capabilities.json` declarations owned by Company & Membership,
Community & Event, AI, B2B Networking and Insights & Audit. Platform embeds these five
data contracts when built; its Docker build copies the same files. The published
application therefore needs neither the repository checkout nor running downstream
services to return its catalog. This is build-time aggregation, not live HTTP/gRPC
discovery, availability checking or a synchronization job. Rebuild/redeploy Platform
after changing a declaration. Missing resource files fail the build; invalid owner,
schema version, duplicate code, incomplete owner set and foreign quota mappings
are rejected when the catalog loads. There is no fallback to a partial catalog.

The response adds `isCore` to each capability. There is one basic membership feature,
seven optional benefit groups and two quotas. Billing periods remain Platform-owned.
IAM permissions are not imported as purchasable features. IAM, Billing, Notification
and Gateway are infrastructure/basic capabilities, not separate purchasable modules.
Catalog aggregation itself does not grant rights; the enforcement described below does.

When implementing a new benefit in future, its owner must implement and verify the
actual entitlement gate before declaring it here. Editing a manifest describes
support; it does not implement authorization or usage enforcement.

SuperAdmin creates/edits a complete association package in one operation: metadata,
price, billing cycle, sale dates, enabled capabilities and each capability's limits.
Canonical definitions are resolved/created inside the same transaction; no separate
feature/quota configuration page is needed. Creating a definition alone grants no rights.
Only implemented, exact, case-sensitive codes can be assigned:

Plan-version feature mappings contain only the version and feature IDs. A listed
optional feature supplies the baseline entitlement; an absent optional feature supplies
no baseline entitlement. Basic membership access requires an ACTIVE tenant and current
ACTIVE subscription, independently of a feature mapping. The `RemovePlanFeatureIncludedFlag` migration removes excluded legacy
mappings before dropping `plan_version_features.is_enabled`, so an exclusion cannot
become a grant. Retained mappings keep their IDs and relationships. Down restores
the flag as true for retained mappings; previously excluded mappings are not recovered.
Optional groups retain privileged overrides and tenant preferences. Basic membership
cannot be disabled by either control; configure its ACTIVE_MEMBERS ceiling instead.
Version request items are `features: [{featureId}]`; old mapping `isEnabled` fields
are rejected with 400 rather than silently changing their meaning.

| Type | Code | Consumer |
| --- | --- | --- |
| Feature | `AI_ACCESS` | Existing AI entitlement projection and execution gate |
| Feature | `VOTING` | Existing Community voting gate |
| Feature | `SURVEYS` | Community survey lifecycle, participation and results |
| Feature | `B2B_NETWORKING` | B2B needs, opportunities, referrals, connections, chat, meetings and outcomes |
| Feature | `ADVANCED_ANALYTICS` | Tenant Insights aggregate reports, risk projections and AI engagement analysis |
| Feature | `REPORT_EXPORT` | Tenant Insights CSV/XLSX/PDF export queue, status and download |
| Basic | `MEMBERSHIP_ACTIVATION` | Always available in an operational subscription; membership approval/reactivation still checks quota |
| Feature | `EVENT_CREATION` | Community event lifecycle, registration, attendance, QR/offline check-in and AI draft confirmation |
| Quota | `ACTIVE_MEMBERS` | Company membership approval and approved reactivation |
| Quota | `EVENTS_PER_MONTH` | Community manual event creation and human-confirmed AI drafts |

Names and descriptions remain editable. Basic membership cannot be deactivated or
deleted through legacy definition APIs either. Units of the two implemented quotas come
from the catalog. Legacy unknown codes remain readable but cannot be assigned to
new PlanVersions. Referenced definitions cannot be deleted; this preserves historical
terms, overrides and recorded usage. Features can be marked INACTIVE instead.

New versions store a numeric price amount. Omitting `versionNo` (or supplying zero) allocates the next
number inside the existing plan-lock transaction. Explicit positive numbers remain
supported for existing API clients. Published price/period/mappings remain immutable.
The existing MONTHLY/QUARTERLY/YEARLY periods add one month/three months/one year to
the subscription interval. Price is the price for the selected period, not a monthly
price that is multiplied by a UI dropdown. The currency field is removed from plan storage/API; Web has no currency selection. Version numbering is automatic.

## Public additions

All routes use existing authentication/tenant authorization; private policy reads
are excluded from the public Gateway routes.

| Method | Service route | Access / result |
| --- | --- | --- |
| GET | `/api/admin/platform/catalog-capabilities` | SuperAdmin; implemented features, quotas, billing periods |
| GET | `/api/admin/platform/plans/{planId}` | SuperAdmin; ACTIVE or INACTIVE plan with version history |
| DELETE | `/api/admin/platform/features/{id}` | SuperAdmin; 204, or 409 when referenced |
| DELETE | `/api/admin/platform/quotas/{id}` | SuperAdmin; 204, or 409 when referenced |
| GET | Company `/api/association/tenants/{tenantId}/memberships/quota-usage` | Association admin in this tenant; ACTIVE, reserved, total, effective limit |
| GET | Community `/api/tenants/{tenantId}/events/quota-usage` | Existing event-read permission in this tenant; current UTC month count, period, effective limit |

## Admission rules

Platform is the authoritative source of current plan/override limits. Company and
Community own their counts, calculated from existing tables. No new quota ledger,
usage reset or database table/column is introduced. A data-only migration
`20261010110000_PreserveExistingCorePlanCapabilities` explicitly maps historically
implicit membership/event creation capabilities to existing versions before the new
policy gate is used. It preserves existing definitions/mappings, financial data and
subscription intervals. Apply before starting the updated service; it cannot be
downgraded safely because removing mappings would revoke purchased rights.

`ACTIVE_MEMBERS` counts ACTIVE plus PENDING_FEE memberships within one tenant.
Approval reserves a slot before persisting approval and requesting a Billing invoice.
The existing verified PAID handler converts that reservation to ACTIVE without
increasing the total. Approved reactivation also checks admission. A suspended,
expired or cancelled membership does not occupy a slot. Existing memberships are
preserved after lowering a limit, and further increases are blocked.

`EVENTS_PER_MONTH` counts every Event.CreatedAt in `[UTC month start, next UTC month
start)`, including DRAFT and CANCELLED. Cancelling or editing an event does not free
that month's capacity. Manual creation and human confirmation of an AI proposal share
the same admission path; generating an advisory proposal creates no Event.

Limits are nonnegative integers. Zero denies new admissions. An operational tenant
with no mapping has no configured ceiling. An unavailable/malformed Platform response
fails closed and is never interpreted as an unlimited plan. Tenant ACTIVE and a
current ACTIVE subscription are required by the private policy. Existing generic
snapshot endpoints remain historical; Web displays current counts separately.

Company serializes increases with the existing tenant-key PostgreSQL advisory
transaction; Community uses a tenant advisory transaction for draft admission.
Both use READ COMMITTED so a waiting request counts after the preceding commit.
The check and insert remain in that transaction. No Gateway retry is added.

Quota conflicts return 409: `MEMBERSHIP_QUOTA_EXCEEDED` or `EVENT_QUOTA_EXCEEDED`.
Company policy availability errors return 503 `PLATFORM_QUOTA_UNAVAILABLE`;
nonoperational policy returns 403 `PLATFORM_OPERATIONAL_ACCESS_DENIED`.
Community uses its existing safe 503/403 dependency responses.

## Private policy contract and configuration

`GET /api/internal/quotas/tenants/{tenantId}/{code}` returns:
`tenantId`, `code`, `operational`, `limitValue` (nullable), `evaluatedAt`, `validUntil`.
The consistent Platform DB snapshot is valid for at most ten seconds and is capped
by known future subscription/override boundaries. Clients do not cache it; they
validate tenant/code/time/value on every admission. This is a bounded policy snapshot,
not a claim of instantaneous cross-service revocation.

Company uses its existing externally configured `IamCompanyServiceAuthentication`
signing key with a separate audience `platform-tenant-service` and scope
`platform.quota.read`, fixed subject/service `company-membership-service`, tenant,
UUID jti and short RS256 lifetime. Platform pins its public trust under
`CompanyQuotaAuthentication:Issuer`, `:KeyId`, `:PublicKeyPem`.
Company destination is `PlatformQuotas:BaseUrl`.

## Unified package save

Existing POST `/api/admin/platform/plans` and PUT `/api/admin/platform/plans/{id}`
accept an optional `configuration` for backwards compatibility. Web always sends it.
Create `code` is optional; omitted codes are generated as `PLAN_<UUID>`. Response/list
DTOs include `configuration`, the latest complete PlanVersion or null for legacy empty
plans. Metadata-only legacy requests remain supported.

Configuration contains `priceAmount`, `billingPeriod`, nullable `effectiveFrom` /
`effectiveTo`, `expectedPlanVersionId` and `features: [{code, quotas: [{code, limitValue}]}]`.
Quota ACTIVE_MEMBERS belongs only to MEMBERSHIP_ACTIVATION; EVENTS_PER_MONTH belongs
only to EVENT_CREATION. The basic membership checkbox is selected and disabled on Web;
its quota remains editable. Deselecting an optional feature excludes its nested quotas.
Zero blocks new increases; absence of a quota under an enabled feature means no ceiling.
Disabled event access denies Community event read/write/attendance workflows. Company
membership remains basic, subject to operational subscription and quota checks.
AI execution retains its independent operational budget; no AI quota is invented.

One database transaction serializes canonical-definition creation and locks the plan;
it persists both metadata and the configuration or neither. Edit requires the loaded
latest version ID; a stale ID returns 409 before any write. If financial/benefit/date
configuration changes, a new immutable version is allocated automatically and the old
sale window is shortened when needed. Metadata/status-only saves retain its identity.
EffectiveFrom omitted means save time for a changed configuration; unchanged configuration
retains its start. A successor starts strictly after the latest configuration's start.
EffectiveTo governs new selection/sales, not expiry of a purchased subscription.

INACTIVE stops new selection/renewal. Existing purchased terms still reference their
original version and retain price, billing period, features, limits and StartsAt/EndsAt
until expiry. Editing never rewrites those fields or cancels the paid term. Privileged
tenant overrides/preferences retain their existing explicit behavior. Legacy definition
CRUD/version-publish APIs remain for API compatibility, but Web uses the unified editor.
Existing INACTIVE definitions remain guarded and are never automatically reactivated.

The billing period becomes fixed when the package receives its first configuration.
Both unified update and legacy version publishing check the established latest period
inside the plan-lock transaction and return 400 on a different period, with no writes.
Web disables the period field for configured packages and submits the loaded period.
Price, features, limits and sale dates remain editable. Another period requires a new
package; historical data is not rewritten. No database schema change is needed.

Community uses the existing `CommunityLookupServiceAuthentication` and
`CommunityLookupAuthentication` read-only trust. Company may read only ACTIVE_MEMBERS;
Community may read only EVENTS_PER_MONTH; a caller cannot substitute another tenant.
End-user JWTs are rejected on the private route. HTTPS is required outside explicitly
permitted Development loopback transport; redirects are disabled. Correlation IDs are
forwarded and tokens/credentials are not logged.

The existing `deploy/local-dev/Configure-LocalDevelopment.ps1` now also establishes
Company-to-Platform trust and the native Development `http://localhost:5201/` destination.
Re-run that setup once and restart existing Development services to load new trust.
Production operators must supply the public trust and HTTPS destination through
deployment configuration; private material is never checked into Git.

Focused automated checks use controlled HTTP authorities and isolated SQLite stores.
They protect catalog validation/deletion/history, private scope/tenant/expiry policy,
membership occupancy, UTC event month boundaries and AI-confirmation admission.
They do not constitute a real PostgreSQL concurrency or live-service E2E proof.

## Currency storage

Platform plan versions store price amounts without a currency column or catalog API field. `RemovePlanVersionCurrency` removes only `plan_versions.currency`; it rejects non-VND legacy rows to avoid reinterpreting historical prices. Its Down operation restores VND for every row. Billing invoice snapshots, outbound invoice requests, payment views and reporting metrics also have no currency field following RemoveCurrencyFields and RemoveMetricCurrency. Verified-payment processing still checks authoritative invoice identity, parties and immutable amounts.

## Grouped benefit enforcement

Association information, staff/permissions, company search/invitation, membership
review/lifecycle, organizational units, content/news, subscription and payment
management remain basic workflows with their existing authorization/lifecycle rules.
This does not make onboarding/payment require an already ACTIVE subscription.

The seven optional groups are checked by the executing service, never solely by Web.
Community gates CQRS event/read/detail/check-in and survey requests. Private EventFee
reconciliation is excluded so financial state still converges when a term expires.
Voting retains its existing live capability gate. AI planning requires EVENT_CREATION
and AI_ACCESS; confirming a draft never bypasses event quota or human confirmation.
AI provider execution retains its authoritative entitlement lease and operational
budget. Deterministic/context projection tasks are not converted into paid provider calls.

Insights tenant aggregate reports and engagement-risk queries require ADVANCED_ANALYTICS;
all tenant export operations require REPORT_EXPORT. Exporting an aggregate report needs
both groups; exporting an audit search needs REPORT_EXPORT plus existing audit permission.
AI engagement execution additionally meets AI's AI_ACCESS gate. Platform-wide SuperAdmin
reporting has no association subscription and retains its own authorization. Reading
audit trails does not require an analytics package. No audit ingestion or projection
consumer is gated by these optional groups.

B2B gates public application CQRS requests; private projections remain unaffected.
Explicit association operations require that exact tenant's entitlement. Company-owned
global operations require at least one current entitled membership. Connection/chat/
attachment/meeting/outcome direct IDs derive their association contexts from persisted
connections; another unrelated entitled tenant cannot unlock them. Business need scope
writes check every selected scope, and activation checks the persisted scopes. Reads
refresh Company-owned membership state; existing participant/visibility permissions still
apply. Business card QR resolution and SignalR subscription also pass the group policy.
SignalR pushes only IDs/timestamps; previously joined clients can still receive that
metadata until disconnected, but fetching content needs fresh authorization and package
checks. B2B's deterministic AI ranking remains part of B2B, without an AI-provider quota.

### Private group policy

`GET /api/internal/package-capabilities/tenants/{tenantId}/{code}` returns `tenantId`,
`code`, `isEnabled`, `evaluatedAt`, `validUntil`. It is private and blocked by Gateway's
existing internal-path boundary. Existing dedicated RS256 machine trusts are reused:

| Caller | Scheme / scope | Allowed codes |
| --- | --- | --- |
| Community | CommunityLookup / community.lookup.read | EVENT_CREATION, SURVEYS, VOTING, AI_ACCESS |
| B2B | B2BLookup / b2b.lookup.read | B2B_NETWORKING |
| Insights | InsightsRead / insights.read | ADVANCED_ANALYTICS, REPORT_EXPORT |

The JWT is bound to the exact tenant. End-user tokens, foreign tenants and other service
codes are rejected. The consistent read snapshot lasts at most ten seconds, clipped by
future subscription/override boundaries. Clients validate identity/code/window every time;
disabled means 403 and dependency/invalid snapshot means 503, never unlimited access.
The new calls use existing PlatformCapabilities, B2BAuthorities and OwnerSync destinations;
no new signing key or browser-controlled role/header is introduced. This is bounded
cross-service admission, not instantaneous distributed revocation. In-flight admitted
work may complete; financial reconciliation is independent of package availability.

### Existing purchased terms

Data-only migration `20261010130000_PreserveExistingGroupedPackageAccess` creates the four
new feature definitions and maps SURVEYS, B2B_NETWORKING, ADVANCED_ANALYTICS and REPORT_EXPORT
to existing plan versions, preserving their previously implicit module access. Existing
AI/Voting mappings are unchanged. B2B is now one selected group including referrals;
legacy MEMBER_REFERRAL data/private contract remains readable but is not selectable in
new catalog configurations. The new group replaces its runtime package decision.
No table/column is added or removed. Price, cycle, term dates, limits and financial state
are unchanged. Backfill is idempotent and precedes deploying the new gates. Downgrade is
intentionally unsupported because deleting purchased mappings is unsafe. New successor
versions select their own seven optional groups without changing purchased predecessors.

REPORT_EXPORT refers to Insights report/audit documents, not Platform's separate tenant
data-export lifecycle contract. Basic invoice/status views, content and data portability
are not converted into paid analytics. There are currently only two implemented numeric
package quotas; no survey/voting/B2B/export quota is invented. AI operational token budgets
remain separate from package selection. Supporting a new numeric limit requires an actual
enforcement/counting path in its owning service, not just another form field.
