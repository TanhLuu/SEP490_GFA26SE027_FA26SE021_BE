# Platform → AI entitlement synchronization

`AI_ACCESS` is the one canonical, case-sensitive `FeatureDefinition.Code` for provider-backed AI access. Create the definition using the existing SuperAdmin catalog API with name `Provider-backed AI access`. Assign its boolean explicitly when creating a PlanVersion, or grant a reasoned tenant feature override. No migration assigns it to existing plans. Missing definition/mapping is denied. Plan names, prices, Billing events and Platform quotas do not determine AI access or token budgets.

The reconciliation source calls the existing effective feature resolver: current ACTIVE subscription and immutable PlanVersion mapping → active privileged override → tenant preference → Tenant ACTIVE. The exported boolean is `OperationalEnabled`. An ACTIVE Tenant with no current ACTIVE subscription produces a denied snapshot. Catalog INACTIVE retains the existing immutable-rights semantics; this integration does not redesign that rule.

## Ordering and validity

Migration `20261006062314_AddAiEntitlementRevision` adds PostgreSQL BIGINT sequence `platform_ai_entitlement_revision_seq`; no table, column or business aggregate version changes. Each evaluation uses a READ COMMITTED transaction, a transaction-scoped advisory lock keyed by `PLATFORM_AI_ENTITLEMENT:<tenant UUID>`, then the existing tenant row lock. SHARE locks fence independent subscription/override/preference/catalog updates during resolver reads. Current time is sampled **after** acquiring these locks. Do not switch to repeatable-read with a snapshot taken before waiting for the lock: that could attach a newer revision to an older evaluation.

After resolving the current state, the source allocates `nextval`, constructs an immutable snapshot and commits. HTTP happens after commit. Sequence gaps on rollback are safe; revisions need not be consecutive. They are integration ordering, never Tenant.Version or Subscription.Version.

The half-open validity interval starts at evaluation and ends at the earliest future relevant subscription/AI override/plan-version boundary, capped by `AiEntitlement:ValiditySeconds` (default120, range10–3600). Historical plan-version selection boundaries do not revoke an in-use immutable version; only a future boundary shortens this conservative lease. A grant expires locally in AI even if reconciliation stops. Unexpected mutations propagate on the next sync; the lease bounds the delay. Admission already committed before a later change may finish; this does not cancel an in-flight provider call.

Do not reset this sequence during normal deployment. Database restore requires coordinated Platform/AI projection recovery preserving revision ordering; do not restore a lower source counter while retaining newer AI projections.

## Dedicated service credentials

Configure Platform externally:

```text
AiEntitlement__BaseUrl=https://<private-ai-authority>/
AiEntitlement__AllowedAuthority=<private-ai-authority>
AiEntitlement__AllowLocalHttp=false
AiEntitlement__ValiditySeconds=120
AiServiceAuthentication__Issuer=<existing-AI-trusted-service-issuer>
AiServiceAuthentication__Audience=<existing-AI-service-audience>
AiServiceAuthentication__KeyId=<dedicated-platform-ai-key-id>
AiServiceAuthentication__PrivateKeyPath=/run/secrets/platform-ai-private.pem
```

Production requires HTTPS with normal certificate verification. Development alone may explicitly enable `http://ai-service:8080/` or loopback HTTP. Destination authority must match exactly; redirects and HTTP retries are disabled. No caller chooses URL, issuer, subject, tenant or key. The dedicated RSA key must be >=2048 bits. JWT uses RS256, `typ=JWT`, `kid`, fixed `sub=service=platform-tenant-service`, `iat=nbf`, expiration120 seconds and UUID `jti`. `X-Correlation-Id` is generated once per operator HTTP request as a UUID. Tokens and snapshot bodies must not be logged. Mount only this private key in Platform; AI receives its public key.

Add the public key to AI's existing trusted key ring, add exactly `platform-tenant-service` to `AI_ALLOWED_SERVICE_SUBJECTS`, and set `AI_PLATFORM_ENTITLEMENT_KEY_ID` to this dedicated key ID. Existing other service keys/subjects stay intact. AI also pins this writer to the key ID so another trusted service key cannot impersonate the Platform writer. This is independent of IAM end-user authentication; no IAM changes are needed.

## Operator bootstrap and periodic reconciliation

Run the existing Platform owned-database migration operator first. Then invoke the built API in operator mode on its normal private Docker network:

```text
dotnet BizConnect.PlatformTenant.API.dll --sync-ai-entitlements --page-size=50 --max-pages=10
```

This mode starts no HTTP listener or hosted workers. Normal externally injected service configuration and owned DB credentials remain required. It emits only `Sent` and `NextTenant`, never tokens/content. UUID keyset pagination includes all Tenant states, including previously established tenants, so suspended/closed/expired tenants receive denies. Bounds: page-size1–200, max-pages1–100. Continue unfinished runs with `--after-tenant=<NextTenant>`. Stop when `NextTenant=DONE`. Run without a cursor again for the next complete reconciliation cycle. Inserts before a cursor are discovered in the following full cycle.

Schedule externally using the existing operator/deployment-job convention. With the default120-second lease, aim to revisit **every tenant** within30–60 seconds; size/partition jobs and follow continuation cursors accordingly. An individual HTTP request times out after15 seconds. On failure the job exits nonzero without advancing its returned cursor; resume from the last completed cursor or repeat the batch. Re-evaluation produces a newer ordered snapshot. Re-sending the same immutable snapshot is safe. Alert on failures and on cycles exceeding the configured lease; downtime causes safe denial, not unlimited access.

The payload includes only tenant/capability, resolved boolean, effective interval, diagnostic subscription/plan-version UUIDs, revision and evaluation time. Transport is private `PUT /internal/ai/entitlements`. There is no Gateway AI route, financial payload, cross-service SQL/FK, LLM call or token charge in reconciliation.
