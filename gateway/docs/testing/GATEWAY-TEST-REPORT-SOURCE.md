> Historical source-branch audit at Gateway `60b116c`, before completed-services
> integration. Its scaffold/port/AI-runtime conclusions are not the current baseline.
> For current routes, authority, tests and runtime procedure, see [Gateway README](../../README.md)
> and [runbook](../GATEWAY-RUNBOOK.md). Integrated Gateway has 20 tests; AI runs privately.

# Gateway Test Report — Master Source

## 0. Source status

Canonical **Gateway Phase 0–3 final audit**, branch `feature/implementation_Gateway`,
base local develop `3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788`. Fresh controlled code/runtime evidence,
không official sign-off. Prompt finalization authoritative; không giả định unseen SRS/BA.
Không import feature implementation; Notification contract chỉ read-only audit commit `9e8dd33`.

## 1. Project/report metadata

| Field | Value |
|---|---|
| Project | BizConnect Gateway |
| Document code | `<TBD>` |
| Official date | `<TBD>` |
| Tester | `<TBD>` |
| Reviewer | `<TBD>` |
| Sign-off | `<TBD>` |

## 2. Record of Changes

| Scope | Change |
|---|---|
| Phase 0–1 / HISTORY | Evidence audit, HTTPS profile5000, local HTTPS5100–5107, Docker HTTP overrides, internal guard, 7 tests |
| Prior shared pending work | Root README/Compose/solution changes remain; not modified in Phase 2 |
| Phase 2 CORS | Config-driven exact origins, empty default, no credentials; local preflight, downstream CORS cleanup |
| Phase 2 headers | Verified IAM internal credentials and untrusted forwarded claims removed; observed hop-by-hop leak fixed |
| Phase 2 logging | Observed Ocelot full URI/query logging; default Ocelot category disabled to prevent secret query leakage |
| Phase 2 tests/docs | Existing test project enhanced, 13 methods; same five canonical docs updated |
| Pre-Phase-3 correction / HISTORY | Focused Production502 test, 14/14 methods; no production change |
| Phase3 / HISTORY | Native config-only rate limiter, opt-in Ocelot timeout, no retry/circuit breaker; 19/19 grouped tests |
| Finalization | Fresh audit/build/tests/HTTPS/Docker; root README stale CORS/rate claim corrected, five docs aligned; no production/test source or package change |

## 3. Scope of Testing

Rate/timeout requirement and configuration audit, process-local limiting, timeout/cancellation,
no mutation replay, status/body transparency; all Phase0–2 CORS/header/internal/health regressions.
Fresh actual HTTPS profile + controlled TLS downstream, fresh isolated Docker image/container smoke.
No real FE, business login/payment/SMTP, full-stack feature runtime, DB, gRPC or API aggregation.

## 4. Test Strategy

One existing xUnit project: config/path Unit assertions and WebApplicationFactory with real Ocelot
plus disposable loopback downstream. Fake headers/JSON in memory only; no DB/Internet/services required.
Production-controlled tests explicitly cover unavailable502, preserved error statuses, rate429,
timeout503, POST1attempt and caller cancellation. They do not certify deployment/business workflows.
Slow/cancel tests use receipt gates and downstream RequestAborted; test-only5s wait guards, no fixed sleep.
TLS smoke uses trusted dev certificate and default validation; cleanup only owned processes/container.

## 5. Test Plan

1. Capture branch/HEAD/origin/index and prior pending file hashes; audit embedded policy/current source.
2. Report missing numeric policy as NOT DEFINED; add opt-in config, no production fallback/retry/QoS.
3. Grouped tests: limits/order/CORS/header security, slow503 vs explicit504, cancellation and POST counts.
4. Fresh restore/build/test, trusted HTTPS default + rate-enabled test-only, new Docker image/smoke.
5. Scan production/config/docs/logs, compare all service hashes/root/deploy/index/HEAD; five canonical docs.

## 6. CURRENT AUTHORITATIVE RESULT

| Item | Fresh final audit result |
|---|---|
| Restore / build | PASS; **0 errors / 0 warnings** |
| Unit | **5 passed** |
| Integration/System | **14 passed** |
| Total | **19 passed / 0 failed / 0 skipped** |
| Structure/packages | 1 solution, 1 production + 1 existing test project; no new package/project |
| Rate business threshold | **NOT DEFINED** |
| Rate implementation | **CONFIGURATION-ONLY**, native .NET8 fixed window, disabled by default; no numeric fallback |
| Rate tests | TEST-ONLY2 permits/60s: public200x2 then429; correct Retry-After1..60s; disabled200x3 |
| Partition/limits | One shared bucket/process, queue0; not per-user/distributed; restart resets; no caller identity keys |
| Rate order/CORS | Internal404/preflight204/health200/unknown404 do not consume quota; allowed429 ACAO exact, no credentials |
| Retry-After browser limit | Emitted from lease with ceiling seconds; current CORS does not expose it to cross-origin JS |
| Timeout business value | **NOT DEFINED** |
| Timeout implementation | Opt-in validated Seconds; default no override of existing Ocelot24.0.1 transport fallback90s (library, not approved business policy) |
| Timeout scope | MessageInvoker send until response headers; not total streamed-body deadline |
| Timeout tests | TEST-ONLY1s: fast200, slowPOST503, observed body0; downstream abort; POST exactly1 |
| Explicit downstream504 | Preserved504/application-json/body, distinct from Gateway-generated503 |
| Caller cancellation | Canceled client task + downstream RequestAborted verified; POST1attempt; no claim client receives wire499 |
| Retry / circuit breaker | GET/mutation automatic retry NOT IMPLEMENTED; circuit breaker NOT IMPLEMENTED — THRESHOLDS NOT DEFINED |
| Mutation safety | Error400/401/403/404/422/500/503/504 workflows and delayedPOST each exactly1 downstream request; no exactly-once/rollback claim |
| Error transparency | All listed downstream statuses/content-type/body preserved in controlled Production; no conversion to200 |
| Unavailable | Production502 observed body0, no sensitive disclosure; Testing502 regression too |
| Health |200 independently of unavailable/timeout/cancel/quota |
| Headers/auth | Bearer/correlation/query/method/body/prefix preserved; internal credentials/forwarded claims/hop-by-hop sanitized; no JWT/RBAC decisions |
| CORS | Exact external origins; default[]; no wildcard/credentials/exposure; preflight local; downstream cannot widen policy |
| Frontend origin | **NOT DEFINED IN CURRENT REPOSITORY**; test origins do not approve real FE |
| HTTPS runtime | Fresh profile5000 + trusted TLS target PASS: normal/Bearer/correlation/query200, unknown/internal404, unavailable502/body0, rate429/Retry-After, timeout503/body0/POST1/abort, explicit504; cleanup |
| Docker runtime | Fresh image/container PASS; HTTP8080/host5000, user app,8DNS HTTP8080 overrides, health200/internal+unknown404; cleanup |
| Local downstream contract | HTTPS5100–5107, Notification5106 unchanged;8service runtime probes remain HISTORY |
| Real feature/full-stack runtime | NOT VERIFIED; no feature branch import |
| AI | Scaffold only; port/container/route NOT DEFINED |
| Database / EF / migrations / gRPC / aggregation | NONE / NONE / NONE / NONE / NONE |
| Source/security | 259 service file hashes unchanged; production/test source, deployment and port config unchanged in final audit; root README obsolete Gateway sentence corrected; no sensitive logging/TLS bypass/body persistence |
| Docs | Exactly five canonical Gateway files updated, no extra phase Markdown |
| Git audit/publication | Pre-publication: same branch/base/origin; 20 intentional candidates, index0, remote Gateway NOT FOUND. Final task authorizes one commit and normal upstream push after checks; publication result verified from Git in final response |
| Candidate scope | Gateway source/config/solution/tests/five docs plus justified root README and Compose HTTP overrides; no unrelated files/deletions/artifacts/secrets |

Fresh final evidence ignored: `.artifacts/gateway-finalization/tests/` (TRX),
`https-runtime.json`, `https-rate-runtime.json`, `https-failure-runtime.json`, `docker-runtime.json`.
Full candidate inventory, classifications/hash comparison and publication evidence remain local artifacts.
Tests record status/body length only for proxy failures. Gateway503/body0 was observed, not forced.
Suite uses timeout TEST-ONLY1s; the real TLS helper uses TEST-ONLY5s because its first1s probe
expired during initial connection setup. No production config was changed to pass the probe.
Controlled evidence does not certify real FE/business workflows or full production deployment.
Final commit contains the existing20 intentional files; no extra canonical Markdown or package.

## 7. Historical evolution

Base: .NET8/Ocelot24.0.1, eight routes, HTTP5000, no tests or internal guard.
Phase 0–1 correction: **3 Unit + 4 Integration/System = 7/7**, 0failed/skipped, build0errors/warnings;
8 actual scaffolds launched externally on HTTPS5100–5107, direct Swagger/health and Gateway health passed.
Those eight-service probes are HISTORY, not fresh Phase 2 verification.
Previous Notification branch decision used HTTPS5800, not develop evidence; corrected Gateway target HTTPS5106.
**Branch mismatch:** separate Notification commit `9e8dd33` still HTTPS5800, not imported/changed.
Phase 2 first controlled run found hop-by-hop leak: 11pass/1fail out12; fixed request/response sanitation
and added downstream CORS override regression. §6 contains only final fresh passing run.
Phase 2 final baseline: **4 Unit + 9 Integration/System = 13/13**, 0failed/skipped, build0errors/warnings.
HTTPS runtime evidence: `.artifacts/gateway-phase2/https-runtime.json`; Docker build/isolated smoke:
`.artifacts/gateway-phase2/docker-runtime.json` (health200/internal+unknown404, user app, cleanup).
Pre-Phase-3 audit found the report's Production502 claim relied on a Testing-environment test;
the existing Production test covered422. Correction adds a focused Production unavailable workflow
and observes502 with empty body; no production proxy code changed.
Pre-Phase-3 correction final: **4 Unit +10 Integration/System =14/14**, failed0/skipped0,
build0errors/warnings; artifacts `.artifacts/gateway-pre-phase3-evidence-correction/tests/`.
Phase3 initial controlled run:17pass/2fail because early config binding missed host overrides;
policy resolution moved after complete host config; Phase3 final **5 Unit +14 Integration/System =19/19**,
failed0/skipped0/build0errors/warnings, artifacts `.artifacts/gateway-phase3/` are HISTORY.
§6 contains only fresh finalization evidence.

## 8. Complete automated test inventory

Methods in `gateway/tests/BizConnect.Gateway.Tests`; categories from file/workflow, no new project.

| Category/file | Method | Coverage |
|---|---|---|
| Unit / RoutingPolicyTests.cs | `LocalRoutes_MatchServiceEvidence_AndAiRemainsUndefined` | Eight route schemes/ports/profile, AI undefined |
| Unit / RoutingPolicyTests.cs | `DockerRoutes_UseExistingServiceDnsHttp8080_AndHostMappings` | DNS/HTTP8080/host mappings unchanged |
| Unit / RoutingPolicyTests.cs | `InternalBoundary_BlocksEquivalentNotificationPaths_WithoutBlockingPublicPaths` | Normalized internal/benign paths |
| Unit / RoutingPolicyTests.cs | `CorsPolicy_DefaultsDenyOrigins_AndRejectsUnsafeConfiguration` | Empty deny, exact origins, invalid wildcard/path/query/fragment/user-info, no credentials/exposure |
| Integration/System / ProxyWorkflowTests.cs | `PublicRoutes_StripPrefix_AndForwardHeadersQueryBodyAndMethod` | IAM/Notification prefix/query/POST/body/Bearer/correlation |
| Integration/System / ProxyWorkflowTests.cs | `NotificationInternalPaths_Return404WithoutAnyDownstreamRequest` | GET/POST/OPTIONS root/subpath/case/trailing/query/encoded/slash/dot variants; public positive |
| Integration/System / ProxyWorkflowTests.cs | `AllConfiguredFamilies_ProxyTheirHealthPath_ToControlledDownstream` | Eight families strip prefix |
| Integration/System / ProxyWorkflowTests.cs | `Health_IsIndependentOfUnavailableDownstream_AndUnknownRouteIs404` | Testing environment: health200/unknown404/unavailable502, safe error |
| Integration/System / ProxyWorkflowTests.cs | `Production_UnavailableDownstream_Returns502WithoutSensitiveDetails` | Assert actual Production environment, stopped controlled target502, no sensitive response details, independent health200 |
| Integration/System / ProxyWorkflowTests.cs | `Cors_PreflightIsLocal_AndOnlyConfiguredOriginGetsApproval` | Allowed/disallowed/empty config, local preflight, internal OPTIONS, actual Origin behavior |
| Integration/System / ProxyWorkflowTests.cs | `PublicProxy_RemovesKnownInternalCredentialsAndForwardedClaims_PreservesNormalHeaders` | Evidence-backed sanitation, normal headers, no correlation generation |
| Integration/System / ProxyWorkflowTests.cs | `Proxy_PreservesQueryMethodBodyAndDownstreamStatusContentTypeBody_InProduction` | GET/POST, harmless JSON/query, downstream422 JSON body |
| Integration/System / ProxyWorkflowTests.cs | `Proxy_ManagesHopByHopHeaders_WithoutBlindForwarding` | Connection/Keep-Alive/nominated header removal both directions |
| Integration/System / ProxyWorkflowTests.cs | `Cors_DownstreamCannotWidenGatewayPolicy_OrEnableCredentials` | Wildcard/credentials/expose header response cannot override policy |
| Unit / RoutingPolicyTests.cs | `TrafficPolicy_DefaultsInactive_AndRejectsInvalidEnabledConfiguration` | Defaults/no numeric fallback, invalid enabled/disabled values, timer range, prefix scope |
| Integration/System / ProxyWorkflowTests.cs | `RateLimit_OptInRejectsWithoutProxy_AndPreservesSecurityCorsAndHealth` | Defaults/on, process bucket/spoofed keys,429/Retry-After/CORS/order/header regressions |
| Integration/System / ProxyWorkflowTests.cs | `Production_DownstreamErrorsRemainTransparent_AndPostIsNeverReplayed` |400/401/403/404/422/500/503/504 status/content-type/body and POST1 |
| Integration/System / ProxyWorkflowTests.cs | `Production_TransportTimeoutIs503_ExplicitDownstream504IsPreserved_AndPostIsNotReplayed` | Fast200/slow503/abort/body0/POST1 vs explicit504, health |
| Integration/System / ProxyWorkflowTests.cs | `CallerCancellation_AbortsDownstreamWithoutContinuingOrReplayingPost` | Gated cancellation, client canceled task/downstream abort/POST1, health |

`GatewayTestSupport.cs` manages controlled target/receipt memory/disposal and host config overrides.
Fake Bearer `gateway-test-token`; fake origins `browser.example`/`unapproved.example` are test-only values.

## 9. Routing/security/resilience invariant coverage

- Local HTTPS5000, downstream HTTPS5100–5107 unchanged; Docker private HTTP DNS8080 unchanged.
- Internal guard before CORS before sanitation/Ocelot: internal OPTIONS cannot short-circuit to approval.
- Config-driven exact origins, six CORS methods/four headers, no credentials or exposed sensitive headers.
- Downstream CORS removed before outer Gateway CORS writes approved headers; disallowed actual requests
  still proxy, because CORS does not authenticate. Business authority remains downstream.
- Bearer/correlation pass-through, no JWT decode, correlation/identity/service-credential synthesis.
- A ordinary headers: Authorization/Accept/Content-Type/Cookie pass unless transport-nominated; not logged.
- B correlation: X-Correlation-ID preserved; missing stays missing.
- C identity: no trusted X-Role/User/Account/Tenant/Company/Permissions semantics found in current base.
  No invented role filters/identity claims; downstream must authenticate Bearer.
- D credentials: read-only Notification contract verifies X-IAM-Delivery-KeyId/Credential; remove from public traffic.
- E proxy: no trusted ingress/IP configuration; remove Forwarded and X-Forwarded-For/Proto/Host, no trust-all.
- Remove Connection-nominated and standard hop-by-hop headers both directions; framework owns framing.
- Known Notification namespace only; no blanket claim for all future internal API families.
- Process health independent of downstream/database/rate quota; no readiness aggregation.
- Internal guard → CORS → header sanitation → health → opt-in limiter → Ocelot.
- No trusted rate key, no JWT decode or header-based bucket identity; no automatic retry or durable request buffering.

## 10. Representative Unit cases

| Case | Input | Result |
|---|---|---|
| U-01 | Ocelot/service evidence/profile/AI | Eight HTTPS families and undefined AI; PASS |
| U-02 | Compose/Dockerfiles | Real DNS/HTTP8080/host mappings; PASS |
| U-03 | Internal and benign normalized variants | Block known namespace only; PASS |
| U-04 | Empty/valid/invalid origins | Deny default, exact valid, fail unsafe config; credentials/exposure disabled; PASS |
| U-05 | Traffic defaults/required integers/timer limits/prefixes | No fallback; invalid configuration rejected; PASS |

## 11. Representative Integration/System cases

| Case | Grouped workflow | Result |
|---|---|---|
| I-01 | IAM/Notification POST + eight family probes | Prefix/headers/query/method/body preserved; PASS |
| I-02 | Internal GET/POST/OPTIONS variants then public route | 404/zero sends then public200; PASS |
| I-03 | Testing + Production stopped-target/health workflows | 502/health200 in both; unknown404 in Testing; Production observed empty body and no sensitive details; PASS |
| I-04 | Allowed/disallowed/default origins + malicious downstream CORS | Local preflight and exact response approval, no credentials/override; PASS |
| I-05 | Public credentials/forwarded claims + hop-by-hop both ways | Strip proven unsafe metadata, keep normal Bearer/correlation; PASS |
| I-06 | Production GET/POST/query/body and downstream422 | Transparent status/content-type/body, no fake success; PASS |
| S-01 | Actual HTTPS profile / controlled TLS target | Normal cert validation, health/proxy/CORS/headers,404/502/429/503/explicit504, slowPOST1/abort; PASS |
| S-02 | Isolated Docker image/container | Build, HTTP8080/host5000, app user, health200/internal+unknown404, cleanup; PASS |

S-01/S-02 are fresh final audit external runtime probes, not counted as automated methods.

| Case | Grouped workflow | Result |
|---|---|---|
| I-07 | Rate defaults/on, quota/spoofed headers/CORS/order | Off200x3; on200x2 then429/Retry-After; process-local, guards unaffected; PASS |
| I-08 | Production eight downstream error statuses + POST counts | Preserve status/content-type/body, POST1 each; PASS |
| I-09 | Fast / delayedPOST / explicit504 | Fast200, Gateway503/body0/abort/POST1, downstream504 preserved, health200; PASS |
| I-10 | Gated caller cancellation | Client canceled task, downstream RequestAborted, POST1, health200; PASS |

## 12. Statistics

**5 Unit +14 Integration/System =19 passed; 0 failed, 0 skipped.** Build0errors/0warnings.
No standalone system project or measured coverage percentage. Count is not production coverage.

## 13. Feature summary

Phase3 adds native .NET8 opt-in rate limiting and validated Ocelot transport timeout configuration.
Numeric production values absent; no production defaults invented. No package addition. Final audit makes documentation-only corrections; dependencies all required,
no duplicated business/security middleware, dead feature or service reference found.
No retry, circuit breaker, body persistence, IAM/business responsibility or new route.
Phase0–2 guards/CORS/header/logging preserved; single test project and five canonical docs retained.

## 14. Analysis

Controlled tests observe real Ocelot behavior: Gateway transport timeout maps503, while explicit
downstream504 remains504. Retry absent and POST counter1 even for delayed/error workflows.
Cancellation proves abort propagation, not rollback of an already executed mutation.
Rate counter is shared/process-local: it is infrastructure preparation, not a complete approved
production anti-abuse/per-user/distributed policy. Numeric thresholds still require product/operations decision.

Ocelot24.0.1 NuGet repository commit `6d4cc632ec141c37db6d47a7da3a2d9585885c8b` was inspected:
`MessageInvokerPool` exposes RequestTimeoutSeconds and retains default90s without override;
`TimeoutDelegatingHandler` links caller token and maps own timeout to TimeoutException;
`MessageInvokerHttpRequester` passes HttpContext.RequestAborted; mapper returns503 for timeout,
502 for unavailable and internal499 for caller cancellation. Canceled client wire response not asserted.
No retry/QoS handler is registered; no certificate bypass flag set. Transport scope is until response headers.

Source: [Ocelot exact-commit transport](https://github.com/ThreeMammals/Ocelot/blob/6d4cc632ec141c37db6d47a7da3a2d9585885c8b/src/Ocelot/Requester/MessageInvokerPool.cs),
[ASP.NET Core8 rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-8.0).
Copied dependency audit files stay ignored, not compiled production code.

Ocelot=None remains because prior runtime audit observed full downstream URI/query logging.
Fresh helper/Gateway logs checked for fake Bearer, internal credential and test query marker;
no new custom raw header/body/URI logs. No real secret/private certificate export.
Fresh HTTPS/Docker probes prove Gateway listeners/policy only, not full-stack readiness.

Security scan classification: Authorization/correlation/header names are forwarding/sanitation contracts;
fake tokens/origins/numeric2/60/1 are controlled tests only. Password/certificate/ActionUrl mentions
are negative security instructions. Existing dependency90s is documented, not a new numeric policy.
5800 matches only HISTORY/branch mismatch; no current route. No real JWT/API key/private key,
secret/body logging/persistence, enabled TLS bypass, mutation retry, AI port or DB/EF/gRPC added.
Root README/Compose stayed unchanged during Phase3 (HISTORY). Final audit corrects root README's
obsolete CORS/rate statement; Compose remains unchanged with only intentional pending Gateway HTTP overrides.
Existing Compose password matches are obvious development fallback placeholders/env references, not real secrets;
local .env, user secrets, certificates, binaries and artifacts are excluded from candidate commit.

## 15. Known limitations/BLOCKED

- Production rate-limit business threshold and timeout value NOT DEFINED; config defaults remain inactive/no override.
- No trusted identity/IP key; shared process-local bucket, no multi-instance coordinated quota; restart resets.
- Cross-origin browser JS cannot read Retry-After under unchanged CORS exposure policy.
- Timeout is transport-to-response-headers, not full streamed response deadline.
- FE Development origin NOT DEFINED; real browser integration requires exact external config.
- AI runtime/port/container/route BLOCKED until defined.
- Real IAM/Notification business implementations remain separate branches, not imported/verified.
- Production ingress/trusted proxy architecture and real full-stack auth/payment behavior NOT VERIFIED.
- Docker smoke only Gateway; downstream reachability/auth not verified.
- Retry/circuit breaker/Swagger aggregation/tracing framework not implemented by design.
- `scripts/verify.ps1` absent; Gateway solution/boundary scans used.
- Full publication identity/commit/hash/upstream status is verified through Git; no self-referential commit hash embedded here.

## 16. Coverage matrix

| Requirement | Evidence | Status |
|---|---|---|
| Branch/service isolation | Git/HEAD/index, before/service hashes | PASS |
| Ports/Docker/AI honesty | U-01/U-02, S-01/S-02 | PASS; AI runtime BLOCKED |
| CORS config/security | U-04/I-04/S-01 | PASS; real FE origin NOT DEFINED |
| Auth/header trust | I-01/I-05, source/contract audit | PASS |
| Internal protection | U-03/I-02/S-01/S-02 | PASS |
| Proxy transparency | I-01/I-06 | PASS |
| Health/error/TLS | I-03/S-01/S-02 | PASS |
| Production unavailable confidentiality | Focused Production502 method + grouped I-03; Production422 is separate | PASS, controlled scope only |
| No DB/EF/gRPC/business workflow/aggregation | Project/source scan | PASS |
| No invented production numbers | U-05/config/prompt audit | PASS; thresholds NOT DEFINED |
| Rate config/order/429 | U-05/I-07/HTTPS rate smoke | PASS; configuration-only |
| Timeout/cancellation | I-09/I-10/exact dependency source | PASS;503 vs explicit504 |
| No mutation replay | I-08/I-09/I-10, downstream counts | PASS; POST1, no retry/circuit breaker |
| Build/tests/docs/logging/Git | Fresh restore/build/TRX, canonical docs/source/log scans | PASS |
