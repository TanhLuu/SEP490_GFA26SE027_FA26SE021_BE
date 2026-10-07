# Discovery APIs — P1

Verified against the Company/Platform controller, DTO and query implementations.
All calls use `Authorization: Bearer <IAM access token>` through Gateway. Authentication
and scope checks remain downstream authority. These are read APIs; no lifecycle or schema change.

| GET route at service | Gateway prefix | Actor | Query parameters | Visibility |
| --- | --- | --- | --- | --- |
| `/api/business-registrations/mine` | `/company-membership` | Signed-in, verified account (no SYSTEM role required) | `status?`, `page=1` (1–100000), `pageSize=20` (1–100) | Only registrations whose applicant is the authenticated `actor.AccountId`. No account selector. |
| `/api/associations` | `/platform-tenant` | Authenticated account | `search?` (trimmed, max 200), `page=1`, `pageSize=20` (1–100) | Tenant ACTIVE with profile; search displayName/shortName case-insensitively. |
| `/api/association/tenants/{tenantId}/company-lookup` | `/company-membership` | SYSTEM ASSOCIATION_ADMIN at exactly the requested TENANT scope | `search` (trimmed, 2–255, no control characters), `page=1` (1–1000), `pageSize=10` (1–20) | Company ACTIVE; exact tax ID or case-insensitive display/legal name fragment. |

Company endpoints return `{items, page, pageSize, total}`; directory returns
`{items, page, pageSize, totalCount, totalPages}`. Empty page is 200 with `items: []`;
totals count all matches, not just the returned page. Stable ordering is registrations
createdAt descending then registrationId; directory/company displayName then UUID.

Mine item: `{registrationId, companyId, status, taxId, legalName, displayName,
decisionReason, submittedAt, reviewedAt, createdAt, updatedAt, version}`.
Nullable fields are decisionReason/submittedAt/reviewedAt. Use registrationId to open
the existing detail/resume route; neither approval nor CompanyId grants BUSINESS_OWNER authority.

Directory item: `{tenantId, displayName, shortName}` (shortName nullable).
Lookup item: `{companyId, displayName}`. No contacts, administrator identity,
private profile, financial data or arbitrary Company detail is returned.

ACTIVE directory/company entries are discovery candidates, not a promise that membership
creation/invitation will succeed later. Existing membership-options and mutation guards remain
authoritative. Search/page does not change subscription, membership or role lifecycle.

401 = invalid/missing identity; 403 = ineligible applicant or wrong AA role/scope;
400 = invalid search/status/pagination; dependency failures retain existing 503 behavior.
Clients render loading/empty/error/retry states, reset page after search and navigate/load
more using the server envelope. IDs for normal selection come from responses, never free text.

Web: own registration list → detail; BO directory → options → application;
AA lookup → invitation. Mobile: BO directory → options → application only;
applicant Business Registration and AA administration are outside Mobile scope.