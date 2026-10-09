# Self-only tenant access discovery

`GET /iam/api/accounts/me/tenant-access` through Gateway (`GET /api/accounts/me/tenant-access` in IAM), bearer authentication required. No account, tenant or role selector is accepted as authority.

IAM derives the caller's single current active assignment and evaluates existing live session, role, scope, MFA and permission rules. It returns 200 with existing `EffectivePermissions`: `scopeType: TENANT`, `scopeId`, `roles: [{code,type}]`, `permissions: string[]`, `mfaVerified: boolean`. Eligible roles are canonical SYSTEM ASSOCIATION_ADMIN or a CUSTOM role owned by that same tenant. Revoked, expired, inactive, unassigned or ineffective contexts return 204. Invalid authentication remains 401.

This read does not assign access, change lifecycles or add a SYSTEM role. Web calls it on login and session restore. CUSTOM is a presentation discriminator, never an IAM SYSTEM role. Downstream live authorization remains final. No tenant value from browser storage grants access. Custom Staff navigation is restricted to implemented permission-aware sections; Company administration remains SYSTEM-AA-only.
