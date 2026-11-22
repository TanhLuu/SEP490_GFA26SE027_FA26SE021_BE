# SA company name lookup — 10/11/2026

`GET /company-membership/api/admin/companies/names?companyIds={uuid1}&companyIds={uuid2}` through Gateway (`/api/admin/companies/names` in Company).

- Requires the existing authenticated SYSTEM SUPER_ADMIN at PLATFORM; the query checks `IBusinessActor.SuperAdminAsync` before reading names. Anonymous requests return 401; other actors return 403.
- Query: repeat `companyIds` for 1–100 non-empty UUIDs. Null/empty lists, empty UUIDs, or more than 100 entries return 400 `INVALID_COMPANY_IDS`; malformed UUIDs return the normal model-binding 400.
- Response: `[{companyId,displayName}]`, one item per distinct requested, verified company, in request order. Missing/unverified companies are omitted. A blank display name falls back to the legal name.
- Read-only operation. Projects only company ID, display name and legal name from shared Company records; does not retrieve profiles, decrypt personal fields, load registration documents/association memberships, write data or call payment providers. Uses GET so the Redis middleware does not invalidate caches after name lookups.
- Web coalesces name requests from a render into batches of at most 100 IDs. Resolved-name caches remain local to the current account/scope resolver. Network failures are retryable and are not cached as successful names.
