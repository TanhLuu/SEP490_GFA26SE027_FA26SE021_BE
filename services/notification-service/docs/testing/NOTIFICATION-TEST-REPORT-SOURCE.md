# Notification Test Report — canonical Report 5 source

## 0. Source status

Single authoritative Notification Report5 source, updated after HTTPS cleanup and IAM protocol audit. Use this Markdown plus the official blank Word/Excel templates to populate reports; no C# lookup is needed for inventories, representative cases, results or mappings below. Preserve blank-template structure/formulas; match fields by labels, not invented cell coordinates. No Word/Excel artifact or human sign-off is fabricated here.

Production email core IMPLEMENTED; controlled transport VERIFIED. Live IAM-backed admin identity lookup and authenticated internal delivery are IMPLEMENTED on Notification side. IAM caller adapter is EXTERNAL DEPENDENCY / NOT PART OF THIS NOTIFICATION BRANCH; base IAM scaffold remains unchanged. **External SMTP BLOCKED — CREDENTIAL NOT SUPPLIED; mailbox receipt NOT VERIFIED. Frontend action routes BLOCKED / NOT FOUND IN REPOSITORY.** A controlled SMTP_VERIFIED response is not Internet evidence.

Architecture: browser IAM JWT → Notification HTTPS admin → authoritative IAM profile/PLATFORM permission lookup; separately, external IAM producer contract → transient authenticated HTTP delivery → ACTIVE DB config/template → safe renderer → MailKit → safe Attempt metadata. IAM keeps token/reset/invitation/role authority; each service owns only its database. Notification solution has six projects, no cross-service ProjectReference/FK/query or IAM implementation. Independent HTTP fakes/producer fixtures exercise the boundary; old IAM-dependent harness removed.

Authority: approved Final Database_Service, per-service table catalog and Final SRS email-management requirements FR-210/211, UC_SA_20/21; approved transient contract supports only EMAIL_VERIFICATION/PASSWORD_RESET/ASSOCIATION_STAFF_INVITATION. No redesign, Business Staff, Company CUSTOM RBAC, Tenant/Company SMTP or new worker in Phase6.

## 1. Project / report metadata

| Field | Source value |
| --- | --- |
| Project Name / Service | BizConnect / Notification email core |
| Project Code / Document Code / official version | <TBD> |
| Creator / Reviewer / Approver / Official Tester | <TBD> |
| Official Issue Date / Test Date / sign-off | <TBD> |
| Technical execution date | 2026-10-03; user timezone Asia/Saigon; raw TRX timestamps are execution evidence, not official dates |
| Branch | feature/implementation_NotificationService, unchanged |
| Scope | Notification canonical HTTPS5800, optional Docker HTTPS8081/internal HTTP8080 and IAM gRPC source audit |
| Canonical companions | README.md; docs/NOTIFICATION-SWAGGER-TEST-GUIDE.md; docs/NOTIFICATION-SWAGGER-RUNBOOK.md; docs/NOTIFICATION-FE-INTEGRATION.md |
| Evidence directory | .artifacts/notification-https-grpc-audit/ (ignored; safe evidence, no certificate/private key/password) |

Unknown official fields remain <TBD> on Cover, changes, test plans, individual cases and approval tables.

## 2. Record of Changes source data

| Official version/date | Owner | Description | Approval |
| --- | --- | --- | --- |
| <TBD> | <TBD> | Persistence/seed baseline, then admin config/encryption/template version lifecycle | <TBD> |
| <TBD> | <TBD> | SMTP/rendering/delivery core; authenticated IAM integration and nullable pre-account invitation recipient | <TBD> |
| <TBD> | <TBD> | Host/header/logging/concurrency/key/rotation/rate-limit hardening | <TBD> |
| <TBD> | <TBD> | Phase6: final audit; canonical consolidation; independent-account rate-limit regression; historical service/harness/EF/schema/Swagger evidence | <TBD> |

| <TBD> | <TBD> | Branch cleanup: restore base IAM scaffold/remove imported IAM and dependent harness; local5800/container8080; fresh Notification-only verification | <TBD> |

| <TBD> | <TBD> | HTTPS profile5800, optional external-certificate Compose override, Gateway local HTTPS/Docker HTTP; source audit confirms REST, fresh Notification-only checks | <TBD> |

Technical phases are traceability labels, not official report versions. Previous counts/evidence belong in §7 only.

## 3. Scope of Testing

Included: persistence constraints/indexes/migrations; guarded seed/reseed; protected admin config/template lifecycle; AES-GCM and external-key failure; header/host/port validation; controlled rendering and HTTPS URL policy; persisted runtime config/template selection; MailKit TLS/auth/timeout/disposal mapping; safe failures/attempts; concurrent requestId, config version and template activation; key rotation; live IAM authority/revocation/dependency; confidential HTTP/persistence/log scans; per-account /test rate limits; restart/hot changes; health and Swagger. Three allowed template contracts are tested on Notification side with controlled producers; IAM workflows are external.

Excluded: Internet SMTP, real mailbox/browser UAT, OAuth credential acquisition/refresh, production-scale load, external ingress/APM, deployment/gateway integration, broker/push/schedule/general worker. Business Staff/Tenant SMTP/Company SMTP are excluded product scope. IAM action-token lifecycle/RBAC belong to the external IAM implementation, are not reimplemented or freshly tested on this branch.

## 4. Test Strategy

| Type / level | Method and pass criterion |
| --- | --- |
| Unit / functional-security-boundary | Pure Application/Domain policies/cipher/renderer, fake key source; invalid input fails before delivery |
| Infrastructure / integration | Real PostgreSQL migrated owned schemas, DB constraints/races/seed/runtime changes; controlled ISmtpSessionFactory exercises production SMTP adapter without Internet |
| API/System / authorization-contract | WebApplicationFactory with real middleware/controllers/application/DB; test-only verified identity or production IAM adapter with controlled upstream; status/response/log safety |
| HTTP-contract / integration reliability | Controlled IAM authority responses and authenticated producer requests through Notification middleware; no IAM code/DB or full producer workflow claim |
| Automated acceptance criteria | Representative cases §10–11, derived from executed assertions; not human UAT |

Grouped Facts test workflows; assertions/loops are not extra discovered cases. No EF InMemory or silent skip. Fixtures use application identities, create owned validated random schemas and remove only those schemas. Public/unrelated data is preserved.

| Supporting tool | Actual version/use |
| --- | --- |
| .NET / SDK | Target8.0 / SDK10.0.401 |
| EF Core / Npgsql EF provider | 8.0.11 /8.0.8; migrations + real persistence |
| PostgreSQL |18; existing postgres-pgvector, application users; exact server evidence in public audit |
| MailKit |4.18.1; production adapter and controlled session seam |
| xUnit / runner / Microsoft.NET.Test.Sdk |2.9.2 /2.8.2 /17.11.1; TRX |
| WebApplicationFactory / Swashbuckle |8.0.11 /6.6.2; HTTP/OpenAPI |
| PowerShell/Git/Docker/psql | Local orchestration/read-only audits; exact human workstation/tool metadata <TBD> where not measured |

## 5. Test Plan

### Human resources

| Role | Person / responsibility |
| --- | --- |
| Test lead / Tester / Reviewer / Approver | <TBD>; execute/review/sign official report |
| Backend operator | <TBD>; supply approved external runtime secrets and application DB access |
| Human UAT participants / schedule | <TBD>; no signed UAT evidence |

### Environment and resources

| Resource | Setup |
| --- | --- |
| Notification connection | External ConnectionStrings__DefaultConnection / NOTIFICATION_TEST_DB_CONNECTION, notification_db/notification_user |
| IAM HTTP dependency | IamIdentity__BaseUrl and controlled HTTP responses; no IAM DB connection or IAM test project |
| Data isolation | Real PG owned random schemas, fixtures migrate; no public DB recreation |
| Networking | Notification canonical https://localhost:5800 via https profile; optional Docker HTTPS5800:8081, internal HTTP8080; external certificate required, base HTTP fallback unaffected. Gateway5000/IAM5100 unchanged |
| Gateway | Existing5000/notification; local Notification target HTTPS localhost:5800, Docker override explicitly HTTP notification-service:8080; gateway runtime not executed |
| Encryption/service credentials | External versioned base64 random32-byte master key and independent random service key ring; disposable test-only values, never copied to report |
| SMTP | Controlled transport/session; no Internet connection or team mailbox |
| Entry | Current branch preserved, dependencies restored, application DB reachable |
| Exit | Notification build/tests pass; EF clean; public schema/Swagger/auth/security aligned; known blocks truthful |

### Milestones

| Milestone Task | Start Date | End Date | Owner |
| --- | --- | --- | --- |
| M1 — Inspect current source/Git/security boundaries | <TBD> | <TBD> | <TBD> |
| M2 — Fresh independent Notification build/service suites | <TBD> | <TBD> | <TBD> |
| M3 — EF/public DB/Swagger/health and source scan | <TBD> | <TBD> | <TBD> |
| M4 — Canonical docs and Report5 source review | <TBD> | <TBD> | <TBD> |
| M5 — Optional real SMTP/mailbox/human approval | <TBD> | <TBD> | <TBD>; prerequisites blocked |

## 6. CURRENT AUTHORITATIVE RESULT

Fresh HTTPS + IAM protocol audit03-10-2026. No IAM code copied or changed; previous branch cleanup remains intact. Notification business code/SMTP/auth/model/migrations/tests unchanged. Current results derive from fresh Notification TRX and actual Suite traits.

| Category | Total | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Unit |8 |8 |0 |0 |
| Infrastructure |7 |7 |0 |0 |
| API/System |10 |10 |0 |0 |
| Messaging |0 |0 |0 |0 |
| Notification TOTAL |**25** |**25** |**0** |**0** |

| Release check | Fresh result |
| --- | --- |
| Restore/build/EF |PASS;0 errors/0 warnings; no pending model changes |
| Public DB/application user |notification_user@notification_db; non-admin;13 business tables/3 migrations/8FK/53CHECK/0 cross-schema FK |
| Schema/seed |0 added tables/migrations;4 topics/4 templates/5 versions/2 INACTIVE providers,0 configs/attempts; no credential seeded |
| Canonical local URL/profile |https://localhost:5800, profile https; normal ASP.NET Development certificate already trusted; no trust installation/export/bypass |
| Fresh local Swagger |UI/JSON200,10 paths/12 operations; internal delivery hidden |
| Fresh host HTTPS health |https://localhost:5800/health,/health/live,/health/ready all200 |
| Docker internal HTTP |Fresh image build/start and HTTP fallback/internal probe VERIFIED: host UI/JSON/health200, internal localhost:8080/health200; not HTTPS evidence; container8080, service DNS http://notification-service:8080 |
| Docker HTTPS config |Optional deploy/docker-compose.notification-https.yml validated; listener8081, host5800:8081; external read-only PFX/password, absent certificate leaves base HTTP workflow intact |
| Docker HTTPS runtime |BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED; no external PFX/password supplied/exported/fabricated; no HTTPS runtime/mailbox claim |
| Gateway |Local downstream HTTPS localhost:5800; Docker explicit HTTP notification-service:8080; host5000 unchanged, gateway runtime not executed |
| IAM gRPC audit |NO:0 gRPC package/project/generated/transitive references,0 proto files,0 AddGrpc/MapGrpcService/GrpcChannel/CallInvoker/service registrations or gRPC/HTTP2-only config |
| Admin authority |REST/HTTP(S) HttpClient GET /api/accounts/me and GET /api/accounts/me/permissions?scopeType=PLATFORM; controlled live-authority/failure checks pass |
| Inbound delivery |REST/HTTP(S) controller POST /api/internal/email-deliveries; dedicated service auth, hidden Swagger; IAM caller external |
| Security |SMTP TLS/AES-GCM/auth/service keys/idempotency/rate-limit/transient token safety unchanged; fresh controlled regression checks pass; no TLS bypass or sensitive logging |
| External operational limits |SMTP BLOCKED — CREDENTIAL NOT SUPPLIED; mailbox NOT VERIFIED; frontend routes BLOCKED / NOT FOUND |
| Git/scope |0 IAM status/diff paths, no implementation coupling; branch/HEAD/index unchanged, no stage/commit/push; shared changes limited to Notification routing/HTTPS override |

Evidence under `.artifacts/notification-https-grpc-audit/`: final-tests/ TRX, final-tests.json, public-database.txt, runtime-local.json (normal HTTPS validation), runtime-docker.json (HTTP fallback/internal probe only), docker-https-config.json (safe filtered configuration, placeholder check only), grpc-audit.json, changed-files.txt and final-audit.json. No certificate/private key/password saved. Owned runtime processes/containers stopped; no SMTP Internet call.

From Notification directory with external NOTIFICATION_TEST_DB_CONNECTION/ConnectionStrings__DefaultConnection:

```powershell
dotnet restore BizConnect.Notification.sln
dotnet build BizConnect.Notification.sln --no-restore
dotnet test BizConnect.Notification.sln --no-build --logger trx --results-directory ../../.artifacts/notification-https-grpc-audit/final-tests
dotnet ef migrations has-pending-model-changes --project src/BizConnect.Notification.Infrastructure --startup-project src/BizConnect.Notification.Infrastructure --no-build
```

## 7. HISTORICAL TEST EVOLUTION

| Historical execution | Notification Passed / Failed / Skipped | Meaning / evidence |
| --- | --- | --- |
| Phase0–1 |6 /0 /0 | Persistence baseline;13 tables/1 migration |
| Phase2 |14 /0 /0 |5 Unit/4 Infrastructure/5 API;2 migrations; /test then validation-only |
| Phase3 final |21 /0 /0 |8/7/6; SMTP core; .artifacts/notification-phase3/final-verified/ |
| Phase4 final |24 /0 /0 |8/7/9; third migration, IAM integration; separate harness1/1; .artifacts/notification-phase4/final-notification-verified/ |
| Phase5 final |25 /0 /0 |8/7/10; hardening; separate IAM41/41 and harness1/1; .artifacts/notification-phase5/notification-first/, final-iam/, final-cross-service/ |
| Phase6 final (HISTORY, before cleanup) |25 /0 /0 |8/7/10; separate IAM41/41 and harness1/1, .artifacts/notification-phase6/; imported IAM and full harness subsequently removed, not current-branch evidence |
| Branch cleanup (HISTORY, before HTTPS) |25 /0 /0 |8/7/10; scaffold32 restored/imported160 removed/harness3 files removed; local HTTP5800 and Docker5800:8080 verified, .artifacts/notification-branch-cleanup/; superseded by HTTPS current §6 |
| Previous Notification port (HISTORY) |N/A |Local/host5106 before cleanup; current local/Docker host5800, container8080 |
| Phase6 environment preflight | Notification10 passed/15 failed; IAM10 passed/31 failed, no skips | PostgreSQL5432 refused connections because Docker was stopped; owned fixtures could not connect. No product assertion was weakened/skipped. Preserved in preflight-db-unavailable-final-*; final rerun is §6 only |

Counts from previous runs are not added or presented as current. Historical full file inventories remain in ignored phase4/5 artifacts rather than duplicating them in this canonical source. Initial Phase3 corrupt-fixture failure was resolved historically; not a new Phase6 defect.

## 8. Complete automated test inventory

| ID | Suite | Exact method |
| --- | --- | --- |
| U01 | Unit | DependencyInjectionTests.AddApplication_PreservesExistingRegistrations |
| U02 | Unit | NotificationPolicyTests.Approved_fields_validate_boundaries_statuses_times_and_secret_envelopes |
| U03 | Unit | AdministrationPolicyTests.Configuration_validation_rejects_injection_authentication_gaps_and_mask_passwords |
| U04 | Unit | AdministrationPolicyTests.Template_policy_accepts_actual_seed_variables_and_rejects_unknown_malformed_missing_or_injected_content |
| U05 | Unit | AdministrationPolicyTests.Authenticated_encryption_round_trips_and_rejects_tamper_wrong_key_row_or_version |
| U06 | Unit | DeliveryPolicyTests.Rendering_encodes_untrusted_text_and_url_attributes_and_rejects_unsafe_or_incomplete_templates |
| U07 | Unit | DeliveryPolicyTests.Internal_request_only_accepts_supported_templates_logical_identity_and_safe_address_headers |
| U08 | Unit | DeliveryPolicyTests.Transport_result_codes_are_bounded_and_success_does_not_mean_recipient_delivery |
| I01 | Infrastructure | PersistenceFoundationTests.Baseline_schema_constraints_external_ids_and_config_concurrency_are_enforced |
| I02 | Infrastructure | PersistenceFoundationTests.Seeds_are_guarded_atomic_concurrent_create_missing_only_and_preserve_admin_edits |
| I03 | Infrastructure | AdministrationPersistenceTests.Configuration_encrypts_preserves_replaces_and_survives_restart_with_optimistic_conflicts |
| I04 | Infrastructure | AdministrationPersistenceTests.Template_versions_allocate_concurrently_switch_one_active_and_preserve_immutable_history_and_seed |
| I05 | Infrastructure | SmtpAdapterTests.Production_adapter_maps_persisted_modes_headers_authentication_and_sanitized_failures_without_network |
| I06 | Infrastructure | EmailDeliveryPersistenceTests.Delivery_keeps_security_content_transient_records_safe_metadata_and_uses_runtime_updates_without_duplicate_sends |
| I07 | Infrastructure | EmailDeliveryPersistenceTests.Missing_inactive_or_invalid_delivery_state_fails_safely_and_failed_claims_are_not_retried_with_raw_tokens |
| A01 | API | HealthTests.Health_ReturnsOk_WithoutDatabaseConnection |
| A02 | API | StartupWorkflowTests.Development_startup_and_restart_preserve_seed_and_report_external_smtp_not_verified |
| A03 | API | AdministrationApiTests.Every_admin_operation_denies_anonymous_other_roles_and_untrusted_runtime_headers |
| A04 | API | AdministrationApiTests.Super_admin_config_workflow_hides_secrets_rejects_stale_versions_and_verifies_controlled_transport |
| A05 | API | AdministrationApiTests.Super_admin_template_workflow_creates_activates_and_preserves_history_with_validation_and_conflicts |
| A06 | API | SmtpVerificationApiTests.Test_endpoint_calls_controlled_connection_auth_returns_sanitized_outcomes_and_never_sends_or_changes_activation |
| A07 | API | IamIdentityApiTests.Runtime_adapter_uses_live_IAM_authority_denies_other_roles_revocation_and_safe_dependency_failures |
| A08 | API | InternalDeliveryApiTests.Internal_route_requires_separate_IAM_credential_rejects_user_roles_and_free_form_payloads_and_stays_out_of_Swagger |
| A09 | API | InternalDeliveryApiTests.Authenticated_transient_delivery_handles_new_invitees_duplicates_distinct_attempts_and_failure_without_secret_persistence |
| A10 | API | SmtpVerificationApiTests.Production_transport_fails_safely_for_key_errors_redacts_logs_survives_host_restart_and_limits_admin_connection_tests |

Full namespaces: BizConnect.Notification.UnitTests for U01–U08; BizConnect.Notification.IntegrationTests for I01–I07/A01–A10. Assemblies: BizConnect.Notification.UnitTests and BizConnect.Notification.IntegrationTests; Infrastructure/API are exact Suite traits, Messaging absent. Each inventory row is one discovered Fact; branches do not add cases. The former standalone IAM-dependent harness is removed; its result is historical §7 only.

## 9. Security and business invariant coverage

| Invariant | Automated evidence / final audit |
| --- | --- |
| SYSTEM SUPER_ADMIN @ PLATFORM only; anonymous401, AA/BO/CUSTOM/no-role403 | A03/A06/A07; production live IAM lookup |
| Revocation immediate; upstream failures closed503, no header-role bypass | A07; controlled IAM authority/revocation/dependency responses |
| Dedicated service credentials, current/secondary/removal; user JWT/service-name rejected | A08; production HTTPS/constant-time source audit |
| DB-only SMTP destination/sender/content, no caller overrides/fallback | I05–I07/A09; DTO/production source |
| TLS required mapping/certificate trust/auth/cancellation/timeout/close | I05, source scan; no external Internet claim |
| CR/LF/host/port/header/subject validation; encoded text/HTTPS controlled URL | U03/U04/U06/U07/I05 |
| Ciphertext-only at rest; replacement/preserve, safe key failure and realistic memory limit | U05/I03/I05/A04/A10 |
| Variables/token/URL/rendered email/service/JWT not in DB/log/response | I06/I07/A09/A10; Notification owned-schema/response/log scans |
| Safe Attempt metadata/SENT meaning; errors closed categories | U08/I05–I07/A06/A09 |
| Duplicate SENT/PENDING/FAILED no resend; concurrent HTTP claim sends once | I06/I07/A09; durable advisory transaction, not local lock |
| Config version race200+409; one active template per locale/history preserved | I01/I03/I04/A04/A05 |
|10/account/minute/process, Retry-After; independent verified accounts | A10 HTTP within/above limit and second-account bucket |
| Hot config/template update next operation, no rebuild/restart | I06 |
| Fresh host/reseed preserves edits/key/ciphertext/version | I02–I04/A02/A10 |
| DB readiness independent of SMTP/key, liveness independent of DB | A01/A02/A06/A10; actual HTTPS smoke routes |
| IAM protocol REST/HTTP(S), no gRPC | IamNotificationIdentity.cs HttpClient GET profile/permissions; InternalEmailDeliveriesController.cs HTTP POST; six csproj and repository proto/package/source audit |
|13 Notification tables/3 migrations/index/FKs unchanged | I01, Notification public audit and EF check |
| IAM implementation outside branch | Base scaffold restored, no IAM source changes or test/DB coupling; external owner must verify IAM behavior |

## 10. Representative UNIT formal test cases

These are **four composite formal cases**, not eight Unit method rows. Common fields for every case: Test Case ID=Function Code=Sheet Name; Created By/Executed By/Tester/Official Test Date=<TBD>; Lines of Code/Lack of Test Cases/Testcases-per-KLOC=N/A (no approved measurement convention); Defect ID=N/A (no recorded product defect); Actual Result=assertions match Expected in fresh §6 run; Status/P-F=P if that run passes. Type uses N=normal/A=abnormal/B=boundary; a correctly rejected negative input is Passed. No human-UAT implication.

### UT-NOT-001 — Input and configuration safety

Component/Class: AdminValidation, NotificationRules, DeliveryPolicy; tests U02/U03/U07. Function group: Configuration/RawConfiguration/ValidateRequest. Objective: accept valid bounded operational input, reject injection/unsupported delivery before SMTP. Level=Unit; Type=A (includes N/B checks).

Preconditions: valid IDs/timestamps, test-only catalog/config, no DB/socket. Data: mail.example.test, localhost, private IPv4/unscoped IPv6; ports1/65535 vs0/65536; oversized DNS labels, schemes/controls; fake recipient/from/reply email, CR/LF and malformed locale/code/account IDs. Steps: validate valid entity/request; vary one invalid field; test mask/empty/preserve/replacement. Expected/Return: valid accepted; AdminFault EMAIL_CONFIGURATION_INVALID/EMAIL_CREDENTIAL_REQUIRED or EMAIL_DELIVERY_INVALID/EMAIL_TEMPLATE_NOT_SUPPORTED for invalid cases. Confirm Exception=expected AdminFault/ArgumentException policy failures; Log=N/A(no logging). Related evidence=U02/U03/U07; no send/persistence occurs.

### UT-NOT-002 — Template and renderer security

Component/Class: TemplatePolicy/SafeTemplateRenderer; U04/U06/U07. Functions: Validate/Render. Objective: controlled replacement and bounded safe content. Level=Unit; Type=A.

Preconditions: persisted-template-shaped in-memory record; controlled variables. Data: {{displayName}}, {{actionUrl}}, {{expiresAt}}, invitation roleName/associationName; malicious script/img text, HTTPS test URL with placeholder marker, unknown/duplicate/null/missing/expression placeholders, unsafe HTML attribute contexts and oversized output. Steps: render valid; HTML-decode only in assertion to compare URL; render all invalid variants. Expected/Return: textual markup encoded, URL encoded in approved href, no unresolved placeholder or scripting; invalid variables/context/length raise EMAIL_TEMPLATE_VARIABLE_INVALID/EMAIL_TEMPLATE_INVALID/TEMPLATE_PLACEHOLDER_INVALID. Confirm Exception=AdminFault; Log=N/A. Related=U04/U06/U07; no SMTP or token copied to report.

### UT-NOT-003 — Authenticated credential encryption

Component/Class: CredentialCipher; U05. Functions: Protect/Unprotect. Objective: recoverable authenticated encryption with config/key-version binding. Level=Unit; Type=A.

Preconditions: disposable32-byte fake key, random config ID; no real secret/DB. Data: generated in-memory credential, ciphertext mutation, wrong config/key/version and malformed envelope. Steps: round trip; encrypt twice; mutate associated inputs/ciphertext; compare bytes to plaintext. Expected/Return: exact plaintext roundtrip only for matching key/config/version; distinct nonce/envelope, plaintext bytes not stored; mismatch/tamper rejected. Confirm Exception=CryptographicException; Log=N/A. Related=U05. Managed-string erasure is not asserted.

### UT-NOT-004 — Result and DI boundaries

Component/Class: EmailTransportResult and Application.DependencyInjection; U01/U08. Functions: Code/Success/AddApplication. Objective: closed safe categories, success meaning and existing registrations preserved. Level=Unit; Type=B.

Preconditions: fake service collection, each TransportCategory and undefined999. Steps: resolve preserved registration; evaluate all category mappings and unknown category. Expected/Return: safe uppercase codes; only Success=true; undefined→SMTP_PROVIDER_ERROR; SMTP acceptance is not mailbox delivery. Confirm Exception=None for valid mappings; Log=N/A. Related=U01/U08.

## 11. Representative Integration/System/Acceptance formal cases

Six composite formal cases below map the seventeen non-Unit Notification Facts; no retained harness or fresh IAM workflow claim. Common fields: Test Case ID/Function Code/Sheet Name=ID; Creator/Tester/Reviewer/Official Test Date=<TBD>; Defect ID=N/A; Actual=assertions match Expected in §6; automated Status=P on passing run. Human UAT/sign-off=<TBD>; external SMTP/mailbox=BLOCKED/NOT VERIFIED in every case that mentions transport.

### IT-NOT-001 — Database ownership and seed preservation

Feature=Integration Reliability; Level=Integration/System; Type=B. Components: NotificationDbContext/NotificationSeedService/readiness; I01/I02/A01/A02. Preconditions: reachable real notification_db/notification_user, owned random migrated schema and guarded Development seed. Data: seed topics/templates/providers plus administrator edit; invalid FK/check/index values in owned schema only. Steps: migrate/assert schema and concurrency constraints; run concurrent/repeated seed; edit version, create second host and reseed; read health/Swagger. Expected:13 tables/3 migrations/8FK/53CHECK/no cross-service FK, create-missing-only4/4/5/2 seed, providers inactive/no credential/config/attempt seeded, edits preserved, live independent of DB/SMTP and ready DB-aware. Confirm Return=health200/ready503 for deliberately unavailable dependency; Exception=expected PG integrity error for invalid fixture writes; Log=no secret values. Actual=PASS via listed evidence; no public cleanup.

### IT-NOT-002 — Platform email configuration and credential lifecycle

Feature=Email Configuration/Credential Security; Level=Integration/API; Type=A. Components: NotificationAdministration/CredentialCipher; I03/A04/A06/A10. Preconditions: protected verified SA fixture, EMAIL provider, external disposable key. Data: fake persisted SMTP host2525, replacement/omitted/null/empty/mask, stale version, missing/wrong/tampered keys. Steps: GET empty, PUT create, preserve then replace credential, activate/deactivate, same-version race, test key failures, restart API with same key, /test limit including second verified account. Expected: safe DTO credentialConfigured only, version increment/preserve ciphertext, explicit provider activation, concurrent200+409 CONCURRENCY_CONFLICT, missing/version key→CREDENTIAL_ENCRYPTION_UNAVAILABLE, wrong/tampered→SMTP_CREDENTIAL_INVALID; saved data survives restart;10 allowed then429 RATE_LIMITED/Retry-After without transport, different account200. Confirm Return=200/409/429 and safe /test codes; Exception=safe AdminFault on expected validation/conflict; Log=markers absent. /test sends no application email.

### IT-NOT-003 — DB template version management

Feature=Template Management; Level=Integration/API; Type=A. Components: NotificationAdministration/TemplatePolicy; I04/A05. Preconditions: EMAIL template with existing locale/history. Data: new passive HTML versions with allowed {{variables}}, invalid subject/locale/unknown/executable placeholders, expectedActiveVersionId. Steps: allocate concurrently; activate one, race targets with same expected version; read history; invalid versions and direct fixture overwrite/delete attempts; reseed. Expected:201 new inactive N+1,200 switch, stale409, one active EMAIL version per locale, immutable activated content/timestamp/history; invalid400 and DB constraint rejects unsupported writes; no locale fallback. Confirm Return=201/200/400/409 and history DTO; Exception=closed AdminFault/PostgresException on negative fixtures; Log=no security content retained.

### IT-NOT-004 — SMTP transport, transient delivery and hot change

Feature=SMTP Delivery Core; Level=Integration; Type=A. Components: MailKitEmailTransport/PostgresEmailDeliveryStore/EmailDeliveryService; I05/I06/I07/A06. Preconditions: ACTIVE persisted config/provider/exact-locale version, encrypted disposable credential, controlled session/transport (no Internet). Data: controlled ActionUrl marker, untrusted text, DB sender/Reply-To, changed host/port/TLS/from/template, auth/connect/TLS/timeout/provider/cancel failures. Steps: deliver/replay/race, inspect in-memory message, update DB/activate version and deliver new request without restart; scan columns; missing/inactive/corrupt states; /test connection only. Expected: persisted fields used, requiredTLS/auth mapping correct, decrypt only at auth, headers safe/encoding complete; no fallback; closed failure code, attempt SENT/FAILED metadata only; markers/body/subject/address/plain credential absent from DB, Inbox/Outbox empty; failed replay no resend; next delivery uses new config/version. Confirm Return=safe EmailDeliveryResult/categories; Exception=provider exceptions not exposed; Log=no secret content. SMTP accepted≠receipt; Internet not verified.

### IT-NOT-005 — IAM-backed admin authority and service authentication

Feature=Admin Authorization/Internal Service Authentication; Level=API/Security; Type=A. Components: IamNotificationIdentity/NotificationAuthentication/InternalDeliveryAuthentication; A03/A07/A08. Preconditions: controlled authoritative IAM HTTP upstream; external key ring. Data: SA/AA/BO/CUSTOM/no-role, invalid/revoked identity, IAM timeout/malformed/down; current/secondary/wrong/missing/removed service keys, user JWT/X-Role/service-name headers. Steps: call every admin endpoint; change live authority/revoke; induce dependency failure; call hidden internal route with credentials/rotation/removal and free-form fields. Expected: only SYSTEM SA PLATFORM passes,401/403 as applicable; IAM failure503 closed; no cached authority; service key independently required, rotation supported/removal next-request rejection, HTTPS outside Dev; internal endpoint hidden from10-path/12-operation Swagger. Confirm Return=200/401/403/503 and safe codes; Exception=no upstream private error exposed; Log=no JWT/service secret.

### IT-NOT-006 — External producer contract and confidential idempotency

Feature=IAM HTTP Contract/Integration Reliability; Level=API; Type=A. Components: Notification internal controller/durable store; A09/A10 plus I06/I07. Preconditions: real owned Notification DB schema, Notification production middleware/application, disposable dedicated key and controlled SMTP. No IAM project/database.

Data: generated transient action markers; EMAIL_VERIFICATION/PASSWORD_RESET/ASSOCIATION_STAFF_INVITATION contracts, null account only for pre-account invitation; duplicate/distinct IDs, changed request identity, PENDING concurrent HTTP and FAILED replay. Steps: authenticated controlled producer submits contract; inspect rendered in-memory message and safe attempt; replay while SMTP held; simulate failure; scan Notification columns/response/logs. Expected: contract accepted, no caller SMTP/subject/body override; same ID sends at most once through application port, SENT/PENDING/FAILED no blind resend; distinct IDs separate attempts; changed identity409; safe null invitation recipient; no raw token/ActionUrl/rendered body/JWT/service/SMTP credential retained. Confirm Return=safe internal200 metadata or safe conflict; Exception=no raw provider error; Log=IDs/closed categories only. IAM token hashing/expiry/single-use/commit visibility/generic forgot-password and real caller mapping are external IAM responsibilities, not asserted by this Notification-only run. No global exactly-once, durable raw-token retry or mailbox receipt claim.

## 12. Test Statistics template data

| Population | Total | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| Notification Unit |8 |8 |0 |0 |
| Notification Infrastructure |7 |7 |0 |0 |
| Notification API/System |10 |10 |0 |0 |
| Notification Messaging |0 |0 |0 |0 |
| Notification discovered tests |**25** |**25** |**0** |**0** |

Notification service pass rate100% for this fresh population; no test coverage/load/UAT percentage is implied. IAM/harness historical results are excluded from the current population.

Formal report population is separate:4 Unit representative cases +6 Integration/System representative cases. If fresh associated automated tests pass, formal automated P/F is4/0 and6/0, Untested0 for those automated representations only. Human UAT and manual Internet/mailbox cases are NOT VERIFIED/BLOCKED, never P. Do not add10 formal cases or historical harness results to the Notification discovered-test denominator.

Formal type distribution: Unit N0/A3/B1, other N0/A5/B1; categories are primary per composite case (normal checks remain inside cases). Normal/Abnormal/Boundary is not Not Applicable. Pass rate=Passed/Total for the chosen population; no coverage percentage, LOC/density or defect count is fabricated. KLOC/Lack/LOC=N/A; human metadata=<TBD>. Ensure workbook formulas reference populated representative rows only, excluding sample/template/historical entries.

## 13. Feature Summary template data

| Feature | Implemented behavior / representative cases | Automated status | External/UAT status |
| --- | --- | --- | --- |
| Email Configuration | Runtime Platform config/version/activation/hot edits, IT002 | See fresh §6 | Manual admin deployment not human-UAT signed |
| Credential Security | AES-GCM/external keys/preserve/replace/restart, UT003/IT002 | See fresh §6 | Real SMTP credential not supplied |
| Template Management | DB versions/history/locale/activation, UT002/IT003 | See fresh §6 | Browser UI not supplied |
| SMTP Delivery Core | DB selection/safe renderer/MailKit/attempts, UT001/UT002/UT004/IT004 | Controlled transport verified on passing run | Internet blocked; mailbox not verified |
| Admin Authorization | Live authoritative IAM state, IT005 | See fresh §6 (controlled IAM HTTP contract) | External deployment trust config required |
| Internal Service Authentication | Dedicated keys/HTTPS/rotation/no browser impersonation, IT005 | See fresh §6 | Operator secret provisioning required |
| IAM HTTP Contract | Three allowed transient template contracts, IT006 | Notification-side controlled producer tests | Real IAM caller adapter external; frontend/mailbox blocked |
| Integration Reliability | Schema/seed/concurrency/idempotency, IT001/IT006 | See fresh §6 | No global exactly-once/load guarantee |

Cases may cover multiple features; do not sum feature rows as tests. Overall technical email core completion is distinct from operational Internet delivery and human approval.

## 14. Test Reports / Analysis

Pre-audit networking (HISTORY): local HTTP5800 and base Docker HTTP5800:8080. Current canonical profile HTTPS5800 uses normal ASP.NET Development certificate, already trusted on this machine; no trust installation/private-key export/validation bypass. Fresh HTTPS Swagger UI/JSON and three health routes200,10 paths/12 public operations, internal route still hidden.

Optional Docker HTTPS override enables HTTPS8081 and retains HTTP8080; replaces host mapping with5800:8081, read-only external PFX plus externally supplied password. Base Compose remains usable without certificate. No external PFX supplied, so Docker HTTPS runtime is BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED. HTTP fallback/internal runtime is measured separately, not promoted to HTTPS evidence. No automatic Notification HEALTHCHECK added; actual internal8080 HTTP probe is separate. Conditional redirection unchanged, avoiding internal Docker/proxy loops.

Source/project/proto/generated-package audit confirms no active or dead gRPC integration: no gRPC references/proto files/registrations/client/channel/protocol settings. Notification identity uses JSON HttpClient GET /api/accounts/me and GET /api/accounts/me/permissions?scopeType=PLATFORM; inbound delivery uses protected POST /api/internal/email-deliveries. REST/HTTP(S), no new transport framework. Gateway local scheme changed to HTTPS; Docker gateway has explicit HTTP override to preserve service DNS8080. No unrelated service port or IAM file changed.

Prior IAM cleanup remains intact and its results are historical §7. No Notification business/model/test/SMTP/auth change, no migration/new table. Fresh Notification build/tests/EF, app-user database checks and runtime evidence alone determine §6. Certificate configuration is unrelated to SMTP TLS; controlled security/regression tests remain meaningful, no Internet/mailbox/UAT claim. Five canonical docs retain master§0–16 and current25-method inventory; unknown official metadata stays <TBD>. Scope inventory: .artifacts/notification-https-grpc-audit/changed-files.txt; branch/HEAD/index unchanged, no stage/commit/push.

## 15. Known limitations / BLOCKED items

| Item | Exact status / boundary |
| --- | --- |
| Docker HTTPS | BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED; optional configuration supports external cert, base HTTP fallback still usable |
| External SMTP / actual Internet /test | **BLOCKED — CREDENTIAL NOT SUPPLIED**; not required for this final technical completion |
| Verification/reset/invitation mailbox receipt | **NOT VERIFIED**; no real mailbox flow executed |
| Frontend action routes/browser click | **BLOCKED — FRONTEND ACTION ROUTE / NOT FOUND IN REPOSITORY**; deployment settings remain generic |
| SMTP crash/network ambiguity | No global exactly-once; durable PENDING can remain; no raw-token retry payload |
| /test quotas | Per-process10/account/minute, not distributed |
| External ingress/APM | Deployment responsibility; exclude internal body and redact Authorization/X-IAM-Delivery-Credential, no external certification |
| Production-scale load | NOT VERIFIED; grouped race tests are correctness evidence, not load benchmark |
| Broker/general workers/push/scheduling | Outside current email core, no new worker added |
| OAuth/key operations | Supplied OAuth access credential only; no acquisition/refresh or automatic master-key rotation/rewrapping |
| Gateway/deployment/human UAT | Not verified/signed by this automation; people/dates/approval <TBD> |
| IAM UNIT relationship | Authoritative external adapter remains separate dependency; use legitimate TENANT invitation unless configured |

Live/readiness never connects to SMTP; missing key does not generate a replacement silently. Token-bearing frontend URL must be removed from history where practical after posting token to IAM; never analytics/log it. SMTP NONE is unencrypted and should not be used in production.

## 16. Template Coverage Matrix

| Official report/template area | Source here | Population / mapping instruction |
| --- | --- | --- |
| Word Cover/document control | §1–2 | Project/service known; official codes/people/dates/sign-off <TBD> |
| Word Scope / Strategy / Levels / Tools | §3–4 | Included/excluded, test types/levels, tools and controlled-vs-external boundary |
| Word Test Plan / Resources / Environment / Milestones | §5 | Human resources and official dates <TBD>; actual technical setup retained |
| Word Statistics/current result/history | §6–7, §12 | Fresh Notification single run only; old IAM/harness counts exclusively history |
| Word Feature Summary / Reports / Analysis / Limits | §13–15 | Technical completion vs blocked Internet/UAT; no fabricated Pass |
| Unit Excel Cover / Functions index | §1–2, §10 | Four rows UT-NOT-001..004; Requirement=Objective, Class/Function=component/function group, Sheet/Code=ID, Description=steps, Precondition=case prerequisites |
| Unit Excel Function/Condition/Input/Confirm | §10 | Input/steps/expected/return/exception/log supplied; composite branches remain one case, P/F from associated fresh run |
| Unit Excel Statistics | §12 | Representative4 cases; separate automated8 tests, never mixed; types N0/A3/B1; LOC/density N/A |
| Other Excel Test Cases index / Functions | §11 | Six rows IT-NOT-001..006; feature/component/level/type/precondition/data/procedure/expected/actual/evidence supplied |
| Other Excel results / Test Reports | §11, §14–15 | Passing negative assertions are P; manual SMTP/mailbox/UAT not P; no invented defect IDs/persons |
| Other Excel Statistics | §12 | Representative6 cases; actual service non-Unit population is17; no current harness; types N0/A5/B1 |
| Traceability / complete discovered inventory | §8–9 | Every retained method maps to representative coverage; one Fact is one discovered case |

Preserve official blank templates and only populate a copy. Any official field/formula/layout not identifiable by its supplied label remains <TBD> until template review; do not copy sample dates/test counts into current results. N/A denotes explicitly inapplicable measurement, not unknown official data. This master plus the blank templates is sufficient source data; no one-case-per-assertion expansion or duplicate phase report is needed.
