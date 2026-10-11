# Platform → AI entitlement synchronization

`AI_ACCESS` is the one canonical, case-sensitive `FeatureDefinition.Code` for provider-backed AI access. Create the definition using the existing SuperAdmin catalog API with name `Provider-backed AI access`. Assign its boolean explicitly when creating a PlanVersion. No migration assigns it to existing plans. Missing definition/mapping is denied. Plan names, prices, Billing events and AI_ACCESS determines access; purchased AI token/output quotas determine the signed token policy.

The reconciliation source calls the existing effective feature resolver: current ACTIVE subscription and immutable PlanVersion mapping → tenant preference → Tenant ACTIVE. The exported boolean is `OperationalEnabled`. An ACTIVE Tenant with no current ACTIVE subscription produces a denied snapshot. Catalog INACTIVE retains the existing immutable-rights semantics; this integration does not redesign that rule.

## Ordering and validity

Migration `20261006062314_AddAiEntitlementRevision` adds PostgreSQL BIGINT sequence `platform_ai_entitlement_revision_seq`; no table, column or business aggregate version changes. Each evaluation uses a READ COMMITTED transaction, a transaction-scoped advisory lock keyed by `PLATFORM_AI_ENTITLEMENT:<tenant UUID>`, then the existing tenant row lock. SHARE locks fence independent subscription/preference/catalog updates during resolver reads. Current time is sampled **after** acquiring these locks. Do not switch to repeatable-read with a snapshot taken before waiting for the lock: that could attach a newer revision to an older evaluation.

After resolving the current state, the source allocates `nextval`, constructs an immutable snapshot and commits. HTTP happens after commit. Sequence gaps on rollback are safe; revisions need not be consecutive. They are integration ordering, never Tenant.Version or Subscription.Version.

The half-open validity interval starts at evaluation and ends at the earliest future relevant subscription/plan-version boundary, capped by `AiEntitlement:ValiditySeconds` (default120, range10–3600). Historical plan-version selection boundaries do not revoke an in-use immutable version; only a future boundary shortens this conservative lease. A grant expires locally in AI even if reconciliation stops. Unexpected mutations propagate on the next sync; the lease bounds the delay. Admission already committed before a later change may finish; this does not cancel an in-flight provider call.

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

This mode starts no HTTP listener or hosted workers. Normal externally injected service configuration and owned DB credentials remain required. It emits only `Sent` and `NextTenant`, never tokens/content. UUID keyset pagination includes all Tenant states, including previously established tenants, so closing/closed/expired tenants receive denies. Bounds: page-size1–200, max-pages1–100. Continue unfinished runs with `--after-tenant=<NextTenant>`. Stop when `NextTenant=DONE`. Run without a cursor again for the next complete reconciliation cycle. Inserts before a cursor are discovered in the following full cycle.

Schedule externally using the existing operator/deployment-job convention. With the default120-second lease, aim to revisit **every tenant** within30–60 seconds; size/partition jobs and follow continuation cursors accordingly. An individual HTTP request times out after15 seconds. On failure the job exits nonzero without advancing its returned cursor; resume from the last completed cursor or repeat the batch. Re-evaluation produces a newer ordered snapshot. Re-sending the same immutable snapshot is safe. Alert on failures and on cycles exceeding the configured lease; downtime causes safe denial, not unlimited access.

The payload includes only tenant/capability, resolved boolean, effective interval, diagnostic subscription/plan-version UUIDs, revision and evaluation time. Transport is private `PUT /internal/ai/entitlements`. There is no Gateway AI route, financial payload, cross-service SQL/FK, LLM call or token charge in reconciliation.

## Deployment configuration and explicit migrations

The standalone [targeted Compose stack](../../../deploy/docker-compose.ai-entitlements.yml) starts only the owned PostgreSQL, Platform, AI and a reconciliation sidecar. It publishes no ports. Use a unique project name for disposable verification; never point the Development database initializer at an existing cluster. Production provisions databases/normal roles externally and retains normal TLS, IAM and other integration configuration.

Copy the selector and runtime examples in [deploy/ai-entitlements](../../../deploy/ai-entitlements/) **outside Git**. The selector file contains absolute external paths only. Complete `platform.env` and `platform-settings.json` with the current Platform configuration, including real IAM public trust/live authority and existing workers. The JSON mounts as `/app/appsettings.json`; environment values take precedence. Mount the dedicated private key at `/run/secrets/platform-ai-private.pem`, readable only by the container app UID1654. AI's directory must contain public keys only. Do not dump resolved Compose configuration or runtime environments into logs.

Development explicitly selects `ASPNETCORE_ENVIRONMENT=Development`, `AI_ENVIRONMENT=Development`, `http://ai-service:8080/` and `AllowLocalHttp=true`. Production uses the separate Production example, HTTPS private authority with normal certificate validation, `AllowLocalHttp=false`, externally managed database credentials and public trust. Preserve other trusted service keys/subjects; do not replace the existing key ring with the example.

From repository root (replace `/external/deployment.env` with the external selector file):

```sh
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml build
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml build platform-migrate
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml up -d postgres
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml run --rm platform-migrate
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml run --rm ai-migrate
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml up -d platform-tenant-service ai-service ai-entitlement-reconciler
```

Platform's Docker `migrate` target packages an EF8.0.8 migration bundle. It receives the normal-role connection through `ConnectionStrings__DefaultConnection`; it is an explicit operator image, never the API entrypoint. All eight migrations apply to a fresh Platform database, including the sequence. The default image remains the API. AI's explicit job runs `alembic upgrade head`. Neither health endpoint nor API startup applies migrations. Existing EF design-time drift checks and AI Alembic metadata comparison remain the verification procedures.

## Scheduler, coverage and operational checks

[reconcile.sh](../../../deploy/ai-entitlements/reconcile.sh) invokes the existing bounded operator serially, follows `NextTenant` until `DONE`, then starts the next full keyset scan. Default start-to-start interval is30 seconds (`RECONCILE_INTERVAL_SECONDS`); page size50, max pages10 per invocation. Configure for **every tenant** to be revisited within30–60 seconds, not merely the first batch. Cycle duration includes every continuation. Development proof can shorten interval and lease; deployment default lease remains120 seconds. Large fleets need measured sizing; these settings do not guarantee coverage independently of HTTP latency.

Run exactly one sidecar replica per Platform database. A process-held `flock` prevents overlap within a shared state directory and releases after a crash. The shell waits for each operator invocation; no background overlapping scans or mutation retries. `RECONCILE_INVOCATION_TIMEOUT_SECONDS` defaults60; timeout/failure stops the scan and next cycle starts from the beginning, producing safely newer revisions for partial sends. Shutdown terminates the running invocation. Multi-replica deployment is unsupported by this wrapper; source advisory locks still preserve ordering but duplicated scans waste coverage.

JSON stdout events expose cycle start/completion, duration, completed tenant/batch counts, cumulative success/failure counts, exit code and coverage age. Raw operator output is discarded; tokens, prompts, tenant profiles and exception details are not emitted. Inspect:

```sh
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml logs --tail 30 ai-entitlement-reconciler
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml ps
docker compose -p ai-entitlements --env-file /external/deployment.env -f deploy/docker-compose.ai-entitlements.yml exec ai-entitlement-reconciler sh /opt/entitlements/reconcile.sh --health
```

`coverage_lag` warns when conservative full-cycle coverage exceeds60 seconds or lease. Scheduler health requires the latest attempt to succeed and the **start of the last fully completed cycle** to be younger than the configured lease; it includes time spent processing pages. Unfinished/failed scans never refresh this timestamp. Docker health does not automatically restart an unhealthy process: alert on health failure, `reconciliation_failed`, `coverage_lag`, and missing completions. Counters/state are ephemeral and restart resets them; forward JSON logs to the deployment's existing collector. This is scheduler health only; individual denied tenants do not make AI globally unhealthy.

Troubleshooting: no completion means inspect sanitized exit code, DB connectivity, exact destination authority/TLS, key mount/read permission, issuer/audience, subject allowlist and AI kid pin. Exit124 is invocation timeout. AI401 indicates signature/lifetime/trust failure;403 indicates subject/key policy. Inspect private responses only with an authorized diagnostic client, without logging JWTs. Empty scans legitimately complete with zero tenants. A finite lease expiring during interruption yields `AI_ENTITLEMENT_DENIED` before reservation/provider; restarting restores access only after a fresh authoritative entitled snapshot. Reconciliation never extends an old snapshot locally or changes Tenant/Subscription versions.

Verification should measure two tenants across automatic cycles, revisions and revisit intervals; pause/stop the scheduler past a finite lease and verify403 with zero provider/reservation/usage delta; restart and verify newer projection; run one entitled strict Ollama proposal. Check Platform `/health/live` and `/health/ready`, and AI `/health` and `/health/ready`, privately after explicit migrations. No Gateway change is needed.

For key rotation, provision a new dedicated RSA pair externally, add its public key to AI's existing ring, then coordinate the AI pin and Platform signing kid/private reference. There is one exact active writer pin, so a mismatched rollout temporarily denies sync; deploy within the lease or accept safe temporary AI denial. Retire the old public/private key after old120-second tokens expire and new cycles cover every tenant. Never relax the pin or permit a second subject to avoid downtime.


## Ordered package model policy

`20261010132046_AddPackageAiModelPriority` adds nullable text `plan_versions.ai_model_policy_json`.
The PlanVersion owns an immutable ordered list of provider/model codes (`AiModels`).
New AI-enabled configurations must choose 1-8 distinct enabled CHAT models from enabled
providers; Platform validates the real AI metadata through its existing signed admin client.
Metadata/status-only edits preserve the current policy without requiring provider availability.
Price, benefits or model-policy edits publish a successor; purchased subscriptions keep their
original version until renewal/change-plan. Billing-period immutability remains unchanged.
No cross-service FK, provider key, URL, token or credential is stored in this policy.

Evaluation exports that purchased version's list in `ai_models`, alongside the existing
boolean AI_ACCESS decision, revision and validity lease. REST and gRPC carry identical
ordered identities. gRPC uses optional `ai_models_json` and a `model_policy_applied`
acknowledgement so an old receiver cannot silently ignore the extension. Missing acknowledgement
falls back to the securely authenticated REST path; an unsupported contract fails closed.
NULL on a legacy version denies model execution until package policy is configured and synced. Explicit [] is a policy
without AI models and never falls back to that default. New configurations cannot use NULL
to bypass model selection. No migration grants models to existing subscriptions.

Apply the Platform migration and AI `e91ac042f773` then `f30b98e176a4` before deploying their updated processes,
then use the existing bootstrap/periodic sync operator. No automatic schema migration was
added at application startup. Connection checks only probe stored provider `/v1/models`;
execution does not perform health probes. The first eligible model is selected; provider
availability failure may advance once per candidate through the purchased package list.
Entitlement and token budget are rechecked before each next attempt. Invalid completed
output or business validation does not trigger failover.


The purchased ai_token_policy contains max_output_tokens, daily_total_token_budget and
monthly_total_token_budget from AI_OUTPUT_TOKENS, AI_TOKENS_PER_DAY and AI_TOKENS_PER_MONTH.
An omitted quota is serialized as null (no package ceiling); 0 permits no further usage.
These limits are per Tenant and UTC period, not a shared pool for all subscribers to a plan.
No counter reset or legacy operational configuration write is performed by sync. REST and gRPC
carry the same object. Missing token_policy_applied acknowledgement triggers secure REST fallback.
A receiver rejects a newer revision attempting to mutate an established policy for the same
purchased PlanVersion. All normal subscription/lease/authentication checks remain in place.

Historical tenant feature/quota overrides are ignored. Their administrative APIs were removed; package-only resolution preserves existing history without a schema migration.
