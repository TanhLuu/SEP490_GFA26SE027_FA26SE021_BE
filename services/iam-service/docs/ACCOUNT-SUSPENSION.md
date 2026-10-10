# Administrative account suspension

Only suspend, reactivate and deactivate are supported administrative account state commands.
POST /api/admin/accounts/{id}/lock and /unlock are removed. Both requests should return 404.
Existing session/MFA, permission, optimistic version, self-disable and last-admin
protections remain in place. Suspension/deactivation revoke sessions and rotate the security stamp.
Both SUSPENDED and DEACTIVATED can be restored through the existing reactivate API after email verification. Old sessions remain revoked; the user must log in again.

SUSPENDED is the only administrative temporary denial state. Reactivate requires verified email.
Legacy string-backed LOCKED rows are interpreted and returned as SUSPENDED, including list filters
and account profile. Reactivate writes ACTIVE; deactivate writes DEACTIVATED. No data rewrite is
required for compatibility. The legacy enum member/check constraint and historical audit event names
remain only for existing database/history compatibility. New admin actions/seeds do not create LOCKED.

Password reset/change is allowed only for ACTIVE accounts, including ACTIVE accounts under automatic
login lockout. Administrative suspension cannot be bypassed by password reset. Failed-login lockout
continues to use AccountSecurityState.LockedUntil with its existing threshold and duration; it does
not change Account.Status. No schema/migration changes or runtime database updates were performed.

Administrative state requests (suspend/reactivate/deactivate) contain only `version`. No user-entered
reason is requested or validated. Confirmation is still required in Web. Audit/outbox retains actor,
target, action, time, previous/new status and the machine reason ADMIN_SUSPEND / ADMIN_REACTIVATE /
ADMIN_DEACTIVATE. There is no dedicated account suspension/deactivation reason column to remove.
Session and role-assignment revoke_reason columns serve separate security/audit flows and remain.
Explicit force-session-revoke requests still use their existing reason contract.

Local runtime must be stopped and rebuilt/restarted after these contract changes. Verify the
running Development OpenAPI request schema for all three state routes is VersionRequest, not
AdminActionRequest. A previously started IAM process can still require reason and reject the new
version-only Web request with ADMIN_REASON_REQUIRED, which Web displays as a validation error.
