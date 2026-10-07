# Community integration with the completed backend

This implementation preserves the Community domain, CQRS handlers, public routes and six
migrations. It is **partially aligned**: do not claim voting or every targeted audience works.

| Boundary | Actual contract | State |
| --- | --- | --- |
| Gateway | `/community-event/{everything}` ? Community `/{everything}`; original bearer/status/body; internal paths blocked | Connected |
| IAM | RS256 + `accounts/me`, scoped `accounts/me/permissions`, `accounts/me/company-access` | Connected, live per request |
| Company owner | `GET /api/companies/{id}` + `/memberships?page=&pageSize=` using original IAM bearer | Ownership, Company ACTIVE, tenant membership verified |
| Company AA | `/api/association/tenants/{tenant}/memberships?status=ACTIVE`, `/membership-tiers/{id}`, `/units/{id}` | Active-member/tier snapshot and tier/unit target validation |
| Company targeted audiences | Tenant-account lookup, AA usable-Company-by-ID, BO unit participation, staff association lookups | Contract gaps; never impersonate AA or invent a positive result |
| Platform voting | No private generic feature lookup; public tenant entitlements needs tenant permission unavailable to BO/company scope; no agreed canonical voting feature | **PLATFORM VOTING CAPABILITY CONTRACT GAP**; feature gate returns 503 |
| AI | Private `POST /internal/ai/events/plan`, dedicated Community service RS256 JWT | Connected; AI retains entitlement/config/budget/provider authority |
| Billing / Notification | Existing Community ports/inbox/outbox retained | No transport implemented in this task; payment not audited |

## Deployment configuration

Supply externally; no credentials or keys are committed:

- `ConnectionStrings__DefaultConnection`: Community-owned database/normal role. Apply existing
  migrations explicitly; startup does not migrate or seed business data.
- `Jwt__Issuer`, `Jwt__Audience`, `Jwt__KeyId`, `Jwt__PublicKeyPem`: exact real IAM trust; RSA at
  least 2048 bits. `Jwt__IamBaseUrl`: configured HTTPS root. Standard TLS validation, no redirects.
- `CompanyMembership__BaseUrl`, `CompanyMembership__AllowedAuthority`: exact HTTPS root/authority.
- `AiPlanning__BaseUrl`, `AiPlanning__AllowedAuthority`: exact private AI HTTPS root/authority.
- `CompanyMembership__AllowLocalHttp`, `AiPlanning__AllowLocalHttp`: false by default; explicit
  Development-only loopback or known local service DNS exceptions. Not accepted in Production.
- `AiServiceAuthentication__Issuer`, `__Audience`, `__KeyId`, `__PrivateKeyPem`: dedicated external
  Community service RSA key. Configure AI matching public key in `AI_IAM_TRUSTED_KEYS_JSON`,
  allowed subject `community-event-service` and matching issuer/audience. End-user IAM private key
  is not needed by Community and must not be reused for this service credential.

Base Compose exposes Community on localhost:5103 (container 8080); Gateway uses the existing
Community DNS route. Compose forwards the shared IAM public trust and external Community AI signer
variables documented in `deploy/.env.example`. Local private HTTP is opt-in, not a Production
exception. The completed-services overlay deliberately keeps Community in the unfinished profile
until the remaining P1 contracts are resolved. This task verified native service runtimes with
a disposable PostgreSQL container; it does not claim a complete Docker deployment.

Run IAM's existing canonical authorization seeder after deploying the catalog update.
It registers the fourteen existing Community permissions for TENANT scope. No SYSTEM role is
created. AA requires live MFA/full administrative baseline; CUSTOM uses exact live grants.
Existing one-active-assignment and permission ownership rules remain IAM authority.

## Fail-closed membership limits

Owner Company and membership pages are validated for IDs, tenant, status and stable pagination;
upstream outages/malformed data return sanitized 503. Known forbidden/nonactive membership denies.
Members-only registration needs Company ACTIVE and that tenant's membership ACTIVE. Public events
still require a usable owned Company; they do not infer active membership.

Content/Survey ALL_MEMBERS or tier evaluation uses the verified owner membership. There is no
owner-facing unit participation lookup. `OrganizationUnitsVerified=false` explicitly marks this
unknown; active-reader unit-dependent detail/list/submission returns 503 rather than treating an
empty unit set as an authoritative negative. Lists remain filtered in SQL before pagination.
ACCOUNT and COMPANY audience validation remains 503 where no usable current lookup exists.
AA can validate tenant-owned tier/unit targets; delegated staff cannot impersonate AA.

Voting active-member/tier provider and frozen membership representation use actual Company APIs;
organization-unit snapshot criteria remain 503. Production voting cannot pass the unavailable
Platform feature gate. The existing atomic OPEN snapshot, duplicate protection and separate
ballot/participation tables are retained and regression-tested with controlled boundary inputs.
No live Platform-backed voting success is claimed.

## Headers, transport and AI mapping

IAM and Company receive the original bearer. AI receives a new dedicated service JWT with fixed
`sub=service=community-event-service`, RS256, configured kid, UUID jti, iat=nbf and 120-second expiry;
no user role/company/permission claims. Existing `X-Correlation-Id` is forwarded; when missing,
one UUID is shared across this request's IAM/Company/AI calls. Unsafe/multiple integration headers
are rejected. AI `Idempotency-Key` is forwarded unchanged. No application retry or HTTP redirect.
IAM/Company timeout five seconds; AI timeout sixty seconds; bounded JSON response reads.
Gateway also strips caller identity and forwarded-authorization aliases. Private AI is not public.

AI input uses objective, optional period label, attendees and constraints. Supported format:
OFFLINE/ONLINE/HYBRID/UNSPECIFIED (missing maps to UNSPECIFIED); at most ten constraints. Inputs
outside AI's current contract return 400 before a provider call. No identity, ballots, survey
responses, QR secrets or private Company records are included.

Strict successful event.planning/v1 proposals are mapped to the existing Community DTO. Summary
becomes description; duration is advisory text, without invented absolute schedule times.
Audience segment is retained; reason and overall rationale are validated but not represented
because the current Community DTO has no such fields. AI checklist permits up to 1000 characters
per item, matching the actual AI contract. Replay metadata without proposal returns 409; bad,
unavailable, unauthorized or malformed upstream output fails safely (503), without provider retry.
Generate does not create an Event. Human confirmation uses the unchanged canonical creator and
produces DRAFT only. AI subscription projection expiry/config/budget/provider rules remain AI-owned.

## Verification and residual risks

The actual local Gateway/IAM/Company/Community/AI runtimes were exercised on disposable normal-role
PostgreSQL databases with ephemeral keys. Real production IAM issuer code signed fixture-created
verified account/session tokens; this proof does not claim HTTP login/MFA enrollment. Company
membership suspension was executed through its actual API; IAM session revocation was fixture-owned.
AI ran its actual private authentication, projection, execution and budget pipeline with a controlled
OpenAI-compatible HTTP provider. No real Ollama, payment or production deployment is claimed.
Development OpenAPI remains 52 paths/63 operations. Production docs are not mapped: the
existing fallback authentication policy returns 401 anonymously and 404 to an authenticated caller.

Normal voting results expose aggregates, not raw ballot identity. Ballots carry no AccountId or
MembershipId; precise ballot/participation timestamps can still correlate for a privileged DB reader.
**Residual privacy risk**: no timestamp/schema redesign was authorized or applied.

Ignored verification artifacts live in `.artifacts/community-integration/`; signing keys, tokens,
certificates and database dumps are never committed. Voting/targeted membership contract gaps prevent
merging this branch into the authoritative backend or claiming complete integration.
