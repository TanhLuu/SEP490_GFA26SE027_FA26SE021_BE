# IAM Test Report Source

Ngày kiểm chứng kỹ thuật: 01-10-2026. Đây là **nguồn dữ liệu Markdown**, không tái tạo Word/Excel template. Người lập tài liệu sau này dùng nội dung dưới để điền Software Test Documentation, Unit Test spreadsheet và Test Report spreadsheet; không cần đọc source. Tên người/tester và lịch chính thức chưa được cung cấp: giữ <TBD>. Không bịa kết quả manual hoặc production integration.

## 1. Project testing overview

Project BizConnect, IAM Service, một trong chín microservices. IAM sở hữu identity, account lifecycle, authentication, JWT/session/device, refresh rotation/reuse, TOTP/recovery MFA, SYSTEM/CUSTOM RBAC, scope authorization, staff invitations, platform account administration và Inbox/Outbox reliability. Database riêng iam_db, application user iam_user. Không sở hữu Company/Association business profile.

Implementation target net8.0 / ASP.NET Core8; EF Core8.0.11, Npgsql EF provider8.0.8, PostgreSQL18.4; xUnit2.9.2, test SDK17.11.1, VS runner2.8.2, Microsoft.AspNetCore.Mvc.Testing8.0.11, Swashbuckle6.6.2/OpenAPI3.0.1, Otp.NET1.4.1. SDK thực thi10.0.401 build target net8.0.

## 2. Scope of testing

In scope: account registration/verification/reset/change, canonical validation, adaptive password hashing, JWT/server-state validation, refresh rotation, MFA encryption/replay/recovery, role permission delegation, cross-scope isolation, invitation recipient binding/atomicity, account administration/last-admin protection, real PostgreSQL schema/constraints/transactions, event idempotency and publish failure handling, safe API errors/readiness.

Out of scope: browser/mobile UI rendering, real SMTP/Notification provider, production broker, full business logic/end-to-end của tám service khác, production-scale load/performance và disaster recovery. Automated tests dùng real IAM components với fake external boundaries; không chứng minh production delivery.

## 3. Test strategy

Representative suite nhỏ, tập trung invariant có rủi ro cao thay exhaustive role/input combinations. Pure validators dùng Unit; database/concurrency dùng real PostgreSQL (không EF InMemory); HTTP workflow dùng WebApplicationFactory. Mỗi test có các assertion liên quan cùng workflow. Bộ test giảm để bảo trì trong dự án chín service; không Skip/Ignore để che lỗi.

## 4. Test types

| Type | Objective | Technique | Completion criteria |
| --- | --- | --- | --- |
| Functional | Luồng account/auth/invitation hoàn tất đúng | Arrange action sequence, assert DTO/state | Expected outcomes pass |
| Validation/Negative | Chặn malformed/boundary input | Representative equivalence/boundary cases | Safe4xx, no partial effects |
| Security/Authorization | Secret safety, MFA, scope, delegation | Negative actor/scope/replay tests | Forbidden access rejected, hash/cipher storage |
| Database integration | Mapping/constraint/transaction đúng | Real migration, SQL introspection, EF assertions | 17 tables, indexes/FKs, atomic effects |
| Concurrency/Idempotency | Không double consume/grant | Task.WhenAll inside isolated test | Exactly one winner or duplicate-safe result |
| API/System | Contract qua HTTP middleware/controller | WebApplicationFactory with real application/DB | Status/body/auth invariants pass |

## 5. Test levels

UNIT: Domain/Application validators, policies và delegation service với fake ports, không database. Pure Infrastructure crypto adapters được ghi riêng trong section12. INTEGRATION: IAM persistence/infrastructure with PostgreSQL and explicit concurrency. SYSTEM: HTTP within IAM test host. ACCEPTANCE: representative business workflows mapped to real automated tests; not a claim of signed human UAT. Only AT-labeled scenarios below represent acceptance criteria; not every test is acceptance.

## 6. Supporting tools

| Purpose | Tool | Vendor | Version |
| --- | --- | --- | --- |
| Compile/runtime target | .NET / ASP.NET Core | Microsoft | Target8;SDK10.0.401 used |
| Tests | xUnit / test SDK / runner | xUnit.net / Microsoft | 2.9.2 /17.11.1 /2.8.2 |
| Database | PostgreSQL | PostgreSQL community | 18.4 |
| Persistence | EF Core / Npgsql provider | Microsoft / Npgsql | 8.0.11 /8.0.8 |
| HTTP test host | WebApplicationFactory | Microsoft | Mvc.Testing8.0.11 |
| Manual API | Swagger/OpenAPI | Swashbuckle / OpenAPI Initiative | 6.6.2 /3.0.1 |
| TOTP | Otp.NET | Otp.NET maintainers | 1.4.1 |
| Fixtures/fakes | PostgresFixture,TestClock,CapturingSender,Publisher | In-house | Repository version |

## 7. Test environment

Windows10.0.26200 win-x64; PowerShell; SDK10.0.401. PostgreSQL18.4 at127.0.0.1:5432, iam_db, iam_user (not superuser). Connection injected via IAM_TEST_DB_CONNECTION or ConnectionStrings__DefaultConnection; never committed. Example password placeholder: <YOUR_LOCAL_IAM_DB_PASSWORD>.

Each PostgreSQL fixture creates a unique iam_test_GUID schema, migrates it and drops only its own schema on cleanup. Production public schema not dropped/recreated. Integration assembly serial across classes; intentional concurrent operations remain inside tests. Unit assembly may parallelize. RSA2048/AES32-byte keys ephemeral per test host; controlled clock; fake capturing email/invitation and publisher; production messaging/bootstrap disabled. Normal tests require no SMTP/broker/frontend/physical authenticator.

## 8. Entry and completion criteria

Entry: restore/build succeed, authorized PostgreSQL reachable, connection environment available, migration available, test host keys/fakes configured. Completion: all32 retained pass,0 failed,0 skipped,build0 warnings/errors; high-risk invariants covered;17 business tables,no pending model changes/no unnecessary migration; docs matched controllers/DTOs. No known Critical/High defect identified by this audit; this is not proof of absence of all vulnerabilities or production readiness of external transport.

## 9. Constraints and assumptions

No real production email/broker/gRPC validation. UNIT-to-TENANT authoritative relationship adapter unavailable => fail closed. Test schema permissions required. API rates raised inside normal workflows; dedicated safe-error test checks rate rejection. Manual delivery-dependent steps remain blocked until adapter available. Local IDE started before environment correction must restart to inherit user environment. Test logs/TRX stored in ignored .artifacts; no secrets committed.

## 10. Human resource source data

| Worker/Doer | Role | Responsibilities/comments |
| --- | --- | --- |
| <TBD> | Backend developer | Fix validators/contracts, maintain test fixtures |
| <TBD> | Tester | Run cases, record evidence and defects |
| <TBD> | Security reviewer | Review auth/MFA/RBAC/secret invariants |
| <TBD> | Test lead/reviewer | Review coverage/results, sign release decision |
| <TBD> | DevOps/integration owner | Configure DB, keys, confidential delivery and broker |

## 11. Milestones

| ID | Activity | Planned date | Actual official date | Deliverable |
| --- | --- | --- | --- | --- |
| M1 | Diagnose baseline | <TBD> | <TBD> | Reproduced 48/48 baseline |
| M2 | Verify local dependencies | <TBD> | <TBD> | PostgreSQL iam_user reachable |
| M3 | Consolidate and audit | <TBD> | <TBD> | 32 tests with security coverage preserved |
| M4 | Document contracts/cases | <TBD> | <TBD> | 14 representative cases; existing FE/Swagger guides preserved |
| M5 | Final build/test review | <TBD> | <TBD> | TRX/build/model evidence |

## 12. Actual results and consolidation accounting

Baseline của lần tinh gọn này đã chạy lại: **48 discovered, 48 passed, 0 failed, 0 skipped**. Sau tinh gọn: **32 discovered, 32 passed, 0 failed, 0 skipped**. Restore thành công; build 0 errors, 0 warnings. PostgreSQL thật: iam_db, iam_user, non-superuser, 17 business tables; EF không có pending model changes. Không sửa production code, API contract hoặc migration trong lần tinh gọn này.

| Suite label / assembly | Before | Final | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unit / UnitTests | 12 | 8 | 8 | 0 | 0 |
| Infrastructure / IntegrationTests | 19 | 10 | 10 | 0 | 0 |
| API/System / IntegrationTests | 12 | 10 | 10 | 0 | 0 |
| Messaging / IntegrationTests | 5 | 4 | 4 | 0 | 0 |
| Total | 48 | 32 | 32 | 0 | 0 |

Phân loại Infrastructure gồm **8 workflow PostgreSQL và 2 test adapter mật mã thuần**, nằm trong IntegrationTests để UnitTests tiếp tục chỉ reference Domain/Application. MFA/RBAC persistence được assert trong các workflow HTTP có PostgreSQL thật, không bị bỏ vì chuyển nhóm. IntegrationTests tổng cộng 24 discovered cases; theory Tenant/Company là hai cases độc lập. API có thêm một workflow error/rate-limit/readiness nên là 10 thay vì gợi ý 9. Messaging có bốn workflow tự nhiên, gồm rollback/concurrency và integrity gộp trong trusted event.

Accounting: **0 standalone entry bị xóa mà không chuyển kiểm tra hành vi cần thiết; 17 entry được gộp/thay thế; 1 Unit delegation test mới**; net giảm 16 (48 → 32). Unit: valid/boundary, email valid/invalid, custom-role code/scope gộp ba entry; profile và pagination/version chuyển hai entry vào HTTP; thêm một pure delegation test (12 − 5 + 1 = 8). Integration: 12 donor entries gộp vào 10 workflow (36 − 12 = 24). Assertion helpers là private, được gọi và await trong retained Facts/Theories; không Skip/Ignore, không đổi sang EF InMemory.

| Workflow retained | Kiểm tra trước đây tách riêng, nay chạy trong workflow |
| --- | --- |
| D2 registration | Concurrent case-insensitive email registration → AssertConcurrentEmailRegistration |
| D5 login | Non-active account login + revoked session/stamp JWT → AssertNonActiveAccountsCannotLogin, AssertRevokedSessionAndRotatedStampInvalidateJwt |
| D7 invitation | Concurrent accept + injected rollback → AssertConcurrentAcceptAndRegistrationRollback |
| A6 Tenant RBAC | Unowned permission/stronger role escalation → AssertActorCannotDelegateUnownedAuthority (trước khi catalog bị deactivate) |
| A4 optional MFA | Concurrent OTP/challenge và recovery/reuse → AssertConcurrentOtpAndRecoveryConsumption |
| A8 staff invitation | Resend/stale inviter → AssertResendInvalidatesTokenAndRevalidatesInviter; thêm nhánh existing-account HTTP trong cùng Fact |
| A10 safe API | Readiness transport/schema → AssertReadinessDetectsTransportAndSchemaFailure |
| M1 Outbox | Acceptance/commit-abort window → AssertCommitAbortRedeliversStableEventId |
| D9 password/token adapter | Opaque token entropy/hash → AssertOpaqueTokenEntropyAndHashing |
| D10 MFA adapter | TOTP window + recovery generation → AssertTotpValidationWindowAndSafeSetup, AssertRecoveryCodeEntropyAndNormalization |

Profile bounds (150/151, phone 30/31, trim/null) chạy trong A2; pagination (page 0/100001, size 0/101 và hợp lệ 1/100), missing/stale version chạy trong A6/A7. Các donor không còn được discover độc lập; assertions vẫn thực thi và làm workflow fail khi sai. Schema test giữ exact tables/migration, restrictive FKs và security-critical indexes/checks, bỏ mirror mọi column thường và helper không được gọi.

### Inventory và mã tham chiếu automated tests

Mỗi mã dưới đây trỏ tới method thật trong repo. Unit namespace: BizConnect.IAM.UnitTests; các class khác nằm trong BizConnect.IAM.IntegrationTests, subnamespace Accounts, Authentication, Mfa, Authorization, Administration, Persistence hoặc Integration theo tên component. Các mã là shorthand trong tài liệu, không phải test mới hoặc test-case ID đại học. A6/A7 cùng method nhưng hai InlineData khác nhau, được discover thành hai tests.

| Ref | Class.Method thực thi | Evidence chính |
| --- | --- | --- |
| U1 | SecurityPolicyTests.Password_policy_accepts_valid_input_and_exact_length_boundaries | Composition + 10/128 vs 9/129; giữ whitespace |
| U2 | SecurityPolicyTests.Invalid_password_composition_is_rejected | ASCII groups, special không phải whitespace |
| U3 | SecurityPolicyTests.Email_validation_normalizes_canonical_input_and_rejects_unsafe_formats | Canonical email + unsafe syntax |
| U4 | SecurityPolicyTests.System_roles_accept_only_their_scope | SA PLATFORM, AA TENANT, BO COMPANY |
| U5 | SecurityPolicyTests.Custom_roles_reject_reserved_codes_cross_scope_and_unverified_inheritance | Reserved code, exact owner scope, fail-closed UNIT relationship |
| U6 | SecurityPolicyTests.Permission_delegation_rejects_unowned_and_platform_only_authority_before_writes | Real application service với fake ports; không viết permissions/event |
| U7 | SecurityPolicyTests.Account_transitions_require_valid_state_verified_email_and_reason | State/verified-email/reason rules |
| U8 | SecurityPolicyTests.Failed_login_lockout_expires_and_success_clears_failures | Controlled clock, lockout boundary/reset |
| D1 | PersistenceTests.Migration_creates_exact_schema_and_physical_constraints | 17 tables, 1 migration, no model drift, FK/index/check |
| D2 | AccountWorkflowTests.Registration_security_transaction_and_case_insensitive_concurrency | Hash-only registration + one email winner |
| D3 | AccountWorkflowTests.Verification_is_atomic_single_use_and_updates_account_and_outbox | Concurrent verification + replay |
| D4 | AccountWorkflowTests.Reset_rotates_credentials_stamp_invalidates_tokens_and_revokes_sessions_atomically | Concurrent reset, hashes, credentials/stamp/session |
| D5 | AuthenticationWorkflowTests.Login_secret_storage_account_state_and_live_session_validation | RS256 claims, hash-only session/device token, account statuses, live stamp/session |
| D6 | AuthenticationWorkflowTests.Concurrent_refresh_exactly_one_consumes_then_strict_reuse_revokes_winner | Normal rotation, parent/successor, race/reuse, family revoke |
| D7 | AdministrationWorkflowTests.Invitation_recipient_binding_single_grant_and_atomic_concurrency | Hash-only token, email binding, existing credential unchanged, accept/race/rollback |
| D8 | AdministrationWorkflowTests.Concurrent_admin_disables_and_trusted_revoke_cannot_remove_final_usable_super_admin | Concurrent disables + trusted final-admin revoke denied |
| D9 | SecurityAdapterTests.Password_and_opaque_token_representations_preserve_secret_security | PBKDF2V3 salt/algorithm, whitespace, opaque token/hash |
| D10 | MfaAdapterTests.Mfa_cryptography_binds_encrypted_secrets_and_validates_totp_window | AES-GCM binding/tamper; TOTP window/recovery hashes |
| A1 | AccountWorkflowTests.Public_api_full_flow_and_openapi_never_expose_secret_response_fields | Public lifecycle + safe contracts |
| A2 | AuthenticationWorkflowTests.Profile_change_password_and_logout_http_flow | Profile bounds; change password, refresh/logout |
| A3 | AuthenticationWorkflowTests.Session_device_lists_ownership_device_scope_and_logout_all | Ownership, device scope, pagination, logout-all |
| A4 | MfaWorkflowTests.Optional_mfa_enrollment_secret_storage_and_atomic_code_consumption | Optional enrollment, encrypted seed/hash recovery, challenge/replay/concurrency |
| A5 | MfaWorkflowTests.Mandatory_enrollment_promotes_same_session_with_new_stamp_and_cannot_disable | SA và AA branches, same-session promotion, disable denied |
| A6 | AuthorizationWorkflowTests.Scoped_role_workflow_enforces_delegation_live_revocation_and_idor("ASSOCIATION_ADMIN") | Tenant HTTP + real delegation DB checks |
| A7 | AuthorizationWorkflowTests.Scoped_role_workflow_enforces_delegation_live_revocation_and_idor("BUSINESS_OWNER") | Company HTTP isolation/live revoke |
| A8 | AdministrationWorkflowTests.Staff_invitation_http_onboarding_existing_accept_and_authority_revalidation | New/existing recipient, exact scope, resend/stale inviter |
| A9 | AdministrationWorkflowTests.Api_admin_state_change_revokes_old_jwt_refresh_and_enforces_login_status("suspend", "reactivate") | MFA SA management, JWT/refresh invalidation |
| A10 | OperationalSecurityTests.Safe_api_validation_rate_limit_and_dependency_readiness | Safe 400/401/404/429, readiness/live |
| M1 | MessagingIntegrationTests.Outbox_publish_retry_and_commit_failure_preserve_delivery_identity | Publish/retry/backoff/exhaustion/commit failure |
| M2 | MessagingIntegrationTests.Concurrent_dispatchers_skip_locked_rows_and_bound_batches | SKIP LOCKED, two workers, bounded batches |
| M3 | MessagingIntegrationTests.Trusted_role_event_atomic_idempotent_exact_scope_and_causation(true) | Idempotency, integrity/producer, exact grant/revoke, causation |
| M4 | MessagingIntegrationTests.Handler_failure_after_flushed_side_effects_rolls_back_role_session_stamp_and_outbox | Flushed side effects rollback, sanitized error, retry |

### Security coverage retained — 25 invariants

| # | Invariant | Retained test evidence |
| --- | --- | --- |
| 1 | Plaintext password không persist | D2 PasswordHash khác raw và verify được; D9 salted adaptive hash |
| 2 | Raw verify/reset token không persist | D2/D4 TokenHash = SHA-256(raw); D2 khác raw/base64, safe event/log |
| 3 | Raw RefreshToken không persist | D5 hash32 bytes; raw không nằm trong serialized persisted session/device/token |
| 4 | Raw invitation token không persist | D7 TokenHash = hash(raw), length32, không trong row/event |
| 5 | Access JWT không persist | D5 JWT không trong persisted auth entities/event/log; D1 schema whitelist |
| 6 | TOTP encrypted at rest | A4 pending.SecretCiphertext khác decoded seed; D10 AES-GCM roundtrip/tamper/binding |
| 7 | Recovery code không persist raw | A4 CodeHash = hash(raw), raw không trong serialized rows; D10 entropy/normalization |
| 8 | Verify/reset single-use | D3/D4 hai consumers một success, replay400, consumed marker |
| 9 | Refresh rotation | D6 normal rotate cùng session, khác raw, parent consumed/successor.ParentTokenId đúng |
| 10 | Refresh reuse detected | D6 race một winner; ReuseDetectedAt; toàn family/session revoked |
| 11 | Session revoke vô hiệu access | D5 helper và A2/A3/A9: old JWT401 |
| 12 | Stamp change vô hiệu auth cũ | D5 stamp helper401; D4/A4/A5 đổi stamp |
| 13 | TOTP replay rejected | A4 MFA_CODE_REPLAYED; concurrent OTP chỉ một200 |
| 14 | Recovery code không dùng hai lần | A4 hai challenge dùng một recovery: một200, còn lại/replays401, UsedAt một row |
| 15 | SUPER_ADMIN bắt buộc MFA | A5 SA branch trả challenge, không access trước confirm, disable bị policy chặn |
| 16 | ASSOCIATION_ADMIN bắt buộc MFA | A5 AA branch; A6/A8 login qua enroll/confirm |
| 17 | Tenant A không authorize Tenant B | U5/A6 foreign permissions empty; foreign resources404/write403 |
| 18 | Company A không authorize Company B | U5/A7 foreign permissions empty; foreign resources404/write403 |
| 19 | Delegation không vượt authority | U6 unowned/platform-only rejected, zero writes/events; A6 stronger role grant bị FORBIDDEN |
| 20 | Invitation recipient bound | D7 wrong actor INVITATION_EMAIL_MISMATCH; A8 email override400 |
| 21 | Invitation concurrency-safe | D7 helper hai accepts một winner, một account/grant; injected consumption failure rollback |
| 22 | Last usable SUPER_ADMIN protected | D8 concurrent disables một success; cuối cùng trusted revoke LAST_SUPER_ADMIN_PROTECTED |
| 23 | Inbox idempotent | M3 repeated ID Duplicate và concurrent grant Processed+Duplicate |
| 24 | Altered/wrong producer event rejected | M3 altered payload/version/type/producer và untrusted identity ném IamException; chỉ hai legitimate scoped assignments |
| 25 | Outbox không false PUBLISHED | M1 disabled/unconfigured/failed không PublishedAt, failure FAILED, success mới PUBLISHED; commit abort PENDING và resend same ID |

## 13. Representative Unit Test Cases (6)

**6 ca đại diện trong report, mapped tới 8 Unit automated tests; không phải sáu test discover mới.** Mỗi case có đủ dữ liệu để điền Unit Test spreadsheet. Preconditions chung: Domain/Application thực, fake ports chỉ khi cần; không DB/network. Actual/Status là automated evidence của lần chạy cleanup-final sau đổi tên file/class, không phải manual UAT. Inventory ở section12 cung cấp tên method đầy đủ cho mọi mã tham chiếu.

### UT-IAM-001 — Password policy valid + boundary

- Test Case ID: UT-IAM-001.
- Component / Class: PasswordPolicy; SecurityPolicyTests.
- Function / Method: PasswordPolicy.Validate.
- Objective: Chấp nhận canonical composition và đúng biên 10–128 ký tự; không trim password.
- Test Level: Unit.
- Test Type: Normal / Boundary.
- Preconditions: PasswordPolicy với options mặc định; không dependency ngoài.
- Input Data: ` StrongPass42! `; `Abcdefg12!` (10); `Aa1!` + 124 chữ x (128); `Abcdef12!` (9); `Aa1!` + 125 chữ x (129); ` Abcde12! ` (10, trim còn8).
- Execution Description: Validate nguyên chuỗi hợp lệ; validate các biên; so error code cho9/129; chứng minh chuỗi có spaces được nhận nhưng bản trim bị quá ngắn.
- Expected Result: Valid/10/128 accepted;9 PASSWORD_TOO_SHORT;129 PASSWORD_TOO_LONG; whitespace không bị cắt.
- Actual Result: Các assertions khớp Expected Result; automated Passed.
- Status: PASSED.
- Related Automated Test: U1 — SecurityPolicyTests.Password_policy_accepts_valid_input_and_exact_length_boundaries.
- Notes: Không dùng mật khẩu thật; date/tester chính thức <TBD>. Hash preservation được kiểm tra thêm ở D9, không quy là Unit case này.

### UT-IAM-002 — Password invalid composition

- Test Case ID: UT-IAM-002.
- Component / Class: PasswordPolicy; SecurityPolicyTests.
- Function / Method: PasswordPolicy.Validate.
- Objective: Từ chối thiếu ASCII uppercase/lowercase/digit hoặc non-whitespace special.
- Test Level: Unit.
- Test Type: Abnormal / Security validation.
- Preconditions: Canonical password policy mặc định.
- Input Data: `Short1!`, `lowercase42!`, `UPPERCASE42!`, `NoDigitsHere!`, `NoSpecial42 `, `Àbcdefghi42!`, `ABCDEFĞHI42!`, `Abcdefghi١!`.
- Execution Description: Gọi Validate cho từng chuỗi và assert IamException; Unicode-only ký tự nhóm không thay thế yêu cầu ASCII, space không thay special.
- Expected Result: Tất cả rejected; không có input invalid được accepted.
- Actual Result: Tất cả assertions IamException pass.
- Status: PASSED.
- Related Automated Test: U2 — SecurityPolicyTests.Invalid_password_composition_is_rejected.
- Notes: Representative equivalence classes, không exhaustive Unicode combinations; date/tester <TBD>.

### UT-IAM-003 — Email validation and normalization

- Test Case ID: UT-IAM-003.
- Component / Class: AccountValidation; SecurityPolicyTests.
- Function / Method: AccountValidation.Email.
- Objective: Canonical trim/lowercase và chặn unsafe mailbox syntax.
- Test Level: Unit.
- Test Type: Normal / Abnormal / Boundary.
- Preconditions: Pure account validator.
- Input Data: ` Person@Example.Test `; blank; `invalid`; `Name <a@example.test>`; `a\r\n@example.test`; chuỗi321 chữ x.
- Execution Description: So canonical output với person@example.test; gọi Email và assert exception cho từng invalid input.
- Expected Result: Valid email canonical nhất quán; blank/malformed/display-name/CRLF/overlong đều rejected.
- Actual Result: Canonical output đúng và tất cả negative assertions pass.
- Status: PASSED.
- Related Automated Test: U3 — SecurityPolicyTests.Email_validation_normalizes_canonical_input_and_rejects_unsafe_formats.
- Notes: Uniqueness case-insensitive trong PostgreSQL thuộc D2, không phải pure validator; date/tester <TBD>.

### UT-IAM-004 — SYSTEM role scope compatibility

- Test Case ID: UT-IAM-004.
- Component / Class: ScopeRules; SecurityPolicyTests.
- Function / Method: ScopeRules.SystemCompatible.
- Objective: SYSTEM role chỉ được gán scope canonical.
- Test Level: Unit.
- Test Type: Normal / Abnormal / Authorization.
- Preconditions: Enum ScopeType và catalog role canonical.
- Input Data: SUPER_ADMIN, ASSOCIATION_ADMIN, BUSINESS_OWNER × mọi ScopeType; PLATFORM ID null, scope khác UUID ngẫu nhiên.
- Execution Description: Duyệt role/scope và assert bool chỉ true ở loại được phép.
- Expected Result: SA → PLATFORM; AA → TENANT; BO → COMPANY; các loại còn lại false.
- Actual Result: Toàn matrix representative pass.
- Status: PASSED.
- Related Automated Test: U4 — SecurityPolicyTests.System_roles_accept_only_their_scope.
- Notes: Không giả định UUID là quan hệ business; date/tester <TBD>.

### UT-IAM-005 — Cross-scope / delegation protection

- Test Case ID: UT-IAM-005.
- Component / Class: ScopeRules, RoleManagementService; SecurityPolicyTests; delegation test doubles.
- Function / Method: RoleCode, CompatibleAsync, ReplacePermissionsAsync.
- Objective: CUSTOM role không giả SYSTEM/cross-scope; delegation không vượt quyền actor hoặc cấp PLATFORM-only permission.
- Test Level: Unit (real application service, fake dependency ports).
- Test Type: Negative authorization / Security.
- Preconditions: NoRelationship luôn false; CUSTOM STAFF role đúng TENANT/COMPANY owner. Fake actor authenticated, sở hữu iam.roles.read, iam.role_permissions.manage và iam.accounts.manage nhưng không iam.roles.manage; store đếm writes/events.
- Input Data: ` finance_01 `; reserved SYSTEM codes, blank, a-b; correct vs foreign owner UUID; unknown UNIT; requested iam.roles.manage và non-custom-assignable iam.accounts.manage.
- Execution Description: Normalize code → FINANCE_01; reject invalid/reserved codes; check own scope true/foreign và UNIT false; gọi ReplacePermissionsAsync hai negative branches với version0.
- Expected Result: Unowned → FORBIDDEN; PLATFORM-only → PERMISSION_NOT_ASSIGNABLE dù actor sở hữu; PermissionWrites=0, Events=0.
- Actual Result: Scope/code/delegation outcomes và zero-write assertions pass.
- Status: PASSED.
- Related Automated Test: U5 — SecurityPolicyTests.Custom_roles_reject_reserved_codes_cross_scope_and_unverified_inheritance; U6 — SecurityPolicyTests.Permission_delegation_rejects_unowned_and_platform_only_authority_before_writes.
- Notes: Một report case mapped hai automated tests. Runtime HTTP/DB isolation và stronger-role assignment thuộc A6/A7; date/tester <TBD>.

### UT-IAM-006 — Account security state / lockout / admin policy

- Test Case ID: UT-IAM-006.
- Component / Class: AccountAdministrationRules, LoginSecurityPolicy; SecurityPolicyTests.
- Function / Method: Transition, Reason, Fail, IsLocked, Succeed.
- Objective: Chặn state transition sai và reason không an toàn; lockout đạt threshold, hết đúng hạn và reset khi login thành công.
- Test Level: Unit.
- Test Type: Normal / Abnormal / Boundary / Security.
- Preconditions: Fixed TimeProvider tại 2026-10-01T00:00:00Z; MaxFailedAttempts=2; security state mới; account statuses xác định.
- Input Data: ACTIVE suspend; SUSPENDED reactivate; DEACTIVATED reactivate; LOCKED unlock với email chưa verified; reason blank/space/newline/501 chars; hai failed attempts và thời điểm now+LockoutDuration.
- Execution Description: Assert valid transitions; reject invalid transitions/reasons; fail lần1 chưa lock, lần2 locked; ở expiry không locked; sau expiry một fail chưa lock; Succeed clears count/LockedUntil.
- Expected Result: State/verified-email/reason rules đúng; threshold/expiry/reset đúng.
- Actual Result: Hai method assertions pass.
- Status: PASSED.
- Related Automated Test: U7 — SecurityPolicyTests.Account_transitions_require_valid_state_verified_email_and_reason; U8 — SecurityPolicyTests.Failed_login_lockout_expires_and_success_clears_failures.
- Notes: Last usable SUPER_ADMIN là database concurrency invariant, được chứng minh ở D8/AT-IAM-006; không tuyên bố Unit này kiểm tra last-admin. Date/tester <TBD>.

## 14. Representative Integration/System/Acceptance cases (8)

**8 report cases đại diện, không phải tổng automated tests.** Fixture chung ở section7: real PostgreSQL, ephemeral keys, deterministic clock; confidential sender/publisher doubles. AT = automated business acceptance/system evidence, chưa có human sign-off. Mọi shorthand Related Automated Test được giải nghĩa đầy đủ tại section12. Round1 là một formal result record tổng hợp CLI, không nhân số rounds theo số lần chạy kỹ thuật.

### AT-IAM-001 — Account lifecycle

- Feature: Account/Auth.
- Test Case ID: AT-IAM-001.
- Test Level: System / automated Acceptance; mapped persistence evidence Integration.
- Test Type: Functional / Security / Concurrency / Negative.
- Objective: Register → verify → login → reset/change password an toàn, single-use và invalidation đúng.
- Description: Luồng HTTP public lifecycle, bổ sung transaction/hash assertions và authenticated profile/password workflow.
- Preconditions: Fixture chung; email UUID@example.test chưa tồn tại; capturing action sender; no role granted by self-registration.
- Test Data: OriginalPass42! → NewExamplePass43! (A1/D2-D4); ExamplePass42! → ReplacementPass43! (A2); raw action tokens từ sender fake; profile name150/151, phone30/31, blank phone.
- Detailed Procedure:
  1. Register qua POST; assert201, response chỉ accountId/displayName/email/status. D2 kiểm tra PENDING account, security state, hashed credential/token, không role/session/device và concurrent email chỉ một winner.
  2. Verify token →204; D3 cho hai consumers và replay, một204 còn lại400, account ACTIVE/verified và một event.
  3. Login →200; forgot-password →202; reset →204; login password mới200, cũ401. D4 concurrent reset chỉ một success, credential version tăng, stamp đổi, other reset token invalidated, sessions/refresh revoked, replay400.
  4. A2 GET/PATCH own profile; biên150/30 accepted,151/31/blank name400, invalid requests không đổi profile; trim name, blank phone=null.
  5. Change-password →204 và empty body; old JWT401/refresh rejected; login mới, refresh200, logout204, old access/refresh invalid.
  6. Registration role injection400; invalid verification có safe ProblemDetails. A1 kiểm tra OpenAPI không expose hash/stamp/raw action secrets và login200 có hai response branches.
- Expected Result: Toàn lifecycle đúng; password/action secrets chỉ hash trong DB, không leak response/event/log; action single-use; change/reset invalidate authentication; profile bounds đúng.
- Actual Result: A1/A2/D2/D3/D4 assertions matched expected; Passed.
- Status: PASSED.
- Related Automated Test: A1, A2, D2, D3, D4, D9 (section12 method inventory).
- Related Endpoint(s): POST /api/auth/register, /verify-email, /login, /forgot-password, /reset-password, /refresh, /logout; GET/PATCH /api/accounts/me; POST /api/accounts/me/change-password.
- Required Role: None for public lifecycle; authenticated own account for profile/change/logout.
- Required Permission: None beyond valid own account/session.
- Scope: Own account, no tenant/company default grant.
- MFA requirement: Test account không mandatory role và chưa bật MFA; password login TokenPair.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### IT-IAM-001 — Authentication / refresh security

- Feature: Account/Auth.
- Test Case ID: IT-IAM-001.
- Test Level: Integration; supporting System HTTP assertions.
- Test Type: Security / Concurrency / Negative / Functional.
- Objective: Session/device/hash-only persistence, live invalidation, refresh rotation/reuse và ownership an toàn.
- Description: Real AuthenticationService/PostgreSQL với JWT kiểm chứng qua HTTP, cùng session/device management.
- Preconditions: Fixture chung; verified ACTIVE accounts; ephemeral RSA test-key; unique logical devices; controlled time.
- Test Data: ExamplePass42!; first/second/foreign devices; refresh strings tự sinh; PENDING_VERIFICATION/LOCKED/SUSPENDED/DEACTIVATED accounts; pageSize1/101 và page0.
- Detailed Procedure:
  1. D5 login; kiểm tra RS256/kid/sub/sid/sst/amr/iss/aud/expiry; session IP/idle/absolute; device identifier và refresh chỉ32-byte hash; không raw JWT/refresh trong serialized persisted entities/events/logs.
  2. Login sai năm lần; tạm khóa, không session; advance15 phút và đúng password clears failures. Non-active correct password trả state error, wrong password vẫn INVALID_CREDENTIALS. Helper revoke session/đổi stamp làm old JWT401.
  3. D6 refresh bình thường: cùng session, khác raw; parent consumed; successor.ParentTokenId đúng.
  4. Hai consumers cùng successor token: một winner/một INVALID_REFRESH_TOKEN; reuse marker, ba chain rows đều revoked, session revoked, winner token bị reject.
  5. A3 list own sessions/devices/pagination; không foreign rows; delete foreign404; revoke first device vô hiệu hai sibling sessions, device re-login DEVICE_REVOKED, second device vẫn dùng được.
  6. Logout-all invalidates mọi own session/refresh, foreign account vẫn200. A10 hỗ trợ safe401/400/404/429, correlation/trace/no secret echo và readiness503 khi thiếu dependency/schema trong test schema; live200.
- Expected Result: Hash-only storage; auth gắn current session/stamp/account state; strict refresh reuse revokes family; IDOR rejected; logout-all không ảnh hưởng account khác; errors/readiness an toàn.
- Actual Result: D5/D6/A3/A10 assertions matched expected; Passed.
- Status: PASSED.
- Related Automated Test: D5, D6, A3, A10 (section12).
- Related Endpoint(s): POST /api/auth/login, /refresh, /logout-all; GET /api/accounts/me, /sessions, /devices; DELETE /api/accounts/me/sessions/{id}, /devices/{id}; /health/ready, /health/live.
- Required Role: None; authenticated owner account for protected routes.
- Required Permission: Valid own account/session, no scope-management permission.
- Scope: Account/session/device ownership.
- MFA requirement: Normal non-MFA account; mandatory MFA covered AT-IAM-002.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### AT-IAM-002 — MFA

- Feature: MFA.
- Test Case ID: AT-IAM-002.
- Test Level: System / automated Acceptance with persistence/security Integration assertions.
- Test Type: Functional / Security / Concurrency / Negative.
- Objective: Optional và mandatory enrollment, encrypted TOTP/hash recovery, restricted challenge, replay/recovery single-use.
- Description: HTTP enrollment/login và hai mandatory role branches; OTP/recovery race nằm cùng A4 workflow.
- Preconditions: Fixture chung; ACTIVE verified accounts; test clock tăng30s khi cần; AES keys ephemeral; SA/AA role assignments cho mandatory branches.
- Test Data: MfaExamplePass42!; setup.ManualKey/OtpauthUri transient; generated six-digit TOTP;10 raw recovery codes transient; SUPER_ADMIN và ASSOCIATION_ADMIN.
- Detailed Procedure:
  1. Normal login có pwd TokenPair; optional setup tạo PENDING factor ciphertext khác seed. Confirm TOTP activates factor, đổi stamp, revoke old session/JWT, trả10 recovery codes có hashes trong DB; không raw code trong rows/events/logs.
  2. Login lại trả MFA_REQUIRED challenge, không full tokens/refresh row; challenge token không gọi được own profile401.
  3. Same-step TOTP bị MFA_CODE_REPLAYED; tăng30s rồi verify200 trả TokenPair cùng sid, mfa=true, amr pwd+otp, profile200.
  4. Helper concurrent same challenge+OTP chỉ một200; separate challenges dùng cùng recovery chỉ một200; replays401 và UsedAt chỉ một recovery row.
  5. A5 lần lượt SA/AA chưa có factor bắt buộc enroll qua challenge; confirm giữ sid, đổi stamp, revoke old session, cấp full tokens/10 recovery codes. Profile200; DELETE factor bị MFA_REQUIRED_BY_POLICY; challenge confirmation replay401.
  6. D10 AES-GCM roundtrip/tampered tag/wrong-account/wrong-key rejection; TOTP window checks và recovery generation/hash normalization.
- Expected Result: Seed encrypted, recovery hash-only; chưa hoàn thành MFA không authenticated access; TOTP/challenge/recovery atomic single-use; cả SA và AA không bypass/disable mandatory MFA.
- Actual Result: A4/A5/D10 assertions matched expected; Passed.
- Status: PASSED.
- Related Automated Test: A4, A5, D10 (section12; A4 gọi AssertConcurrentOtpAndRecoveryConsumption).
- Related Endpoint(s): POST /api/auth/login, /mfa/verify, /mfa/recovery, /mfa/enroll/totp/setup, /mfa/enroll/totp/confirm; POST /api/accounts/me/mfa/totp/setup, /confirm; DELETE /api/accounts/me/mfa/totp; GET /api/accounts/me.
- Required Role: Own normal account; SYSTEM SUPER_ADMIN/ASSOCIATION_ADMIN for mandatory branches.
- Required Permission: Own MFA management; admin policy enforced by effective SYSTEM role.
- Scope: Own account/factor/challenge; SA/AA mandatory policy context, không kiểm tra business profile.
- MFA requirement: Optional khi không có mandatory role; SA/AA bắt buộc challenge/enrollment trước full auth.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### AT-IAM-003 — Tenant scoped authorization

- Feature: Tenant Authorization.
- Test Case ID: AT-IAM-003.
- Test Level: System / automated Acceptance with PostgreSQL.
- Test Type: Authorization / Functional / Negative / Boundary.
- Objective: AA quản lý CUSTOM role/staff đúng tenant; foreign tenant và escalation bị chặn; revoke hiệu lực ngay.
- Description: Real registration/login/MFA/role workflow; limited manager negative checks trước main HTTP sequence.
- Preconditions: AA effective tại Tenant A, MFA completed; verified staff; Tenant B distinct UUID; canonical authorization catalog seeded.
- Test Data: AuthorizationPass42!; STAFF custom TENANT role, iam.roles.read; LIMITED manager thiếu iam.permissions.read, STRONG role chứa quyền đó; versions, pagination bounds.
- Detailed Procedure:
  1. Limited manager thử replace quyền không sở hữu và grant STRONG role: FORBIDDEN. Anonymous catalog401.
  2. Register/verify owner và staff; trusted grant AA tại A; owner real login enroll/confirm MFA, staff pwd login.
  3. Catalog đúng A chỉ custom-assignable entries; create STAFF201, GET/PATCH/permissions200; missing version400/stale409 không đổi role; valid pagination200, invalid bounds400.
  4. Create foreign tenant403; grant staff đúng A201; effective iam.roles.read ở A, foreign scope empty; foreign role/assignment404; public SYSTEM role assignment forbidden/not-found.
  5. Revoke assignment200 → quyền mất ngay; grant lại rồi deactivate role → mất quyền; activate và deactivate permission catalog → quyền mất ngay.
- Expected Result: Exact Tenant isolation, actor delegation bounds, resource hiding, immediate revocation và version/pagination guards.
- Actual Result: A6 Tenant theory case và prepended helper pass.
- Status: PASSED.
- Related Automated Test: A6 — AuthorizationWorkflowTests.Scoped_role_workflow_enforces_delegation_live_revocation_and_idor("ASSOCIATION_ADMIN"); U5/U6 supporting policy evidence.
- Related Endpoint(s): /api/auth/register, /verify-email, /login, /mfa/enroll/totp/setup, /confirm; GET /api/permissions; POST/GET/PATCH /api/roles; PUT /api/roles/{id}/permissions; POST role activate/deactivate; POST /api/role-assignments và /{id}/revoke; GET /api/accounts/me/permissions.
- Required Role: SYSTEM ASSOCIATION_ADMIN tại A; CUSTOM staff/limited manager branches.
- Required Permission: iam.permissions.read, iam.roles.read/manage, iam.role_permissions.manage, iam.role_assignments.read/manage; quyền được delegate phải actor sở hữu.
- Scope: TENANT A owner/target; TENANT B foreign.
- MFA requirement: AA mandatory, completed before management; staff không có mandatory role.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### AT-IAM-004 — Company scoped authorization

- Feature: Company Authorization.
- Test Case ID: AT-IAM-004.
- Test Level: System / automated Acceptance with PostgreSQL.
- Test Type: Authorization / Functional / Negative / Boundary.
- Objective: BO quản lý CUSTOM company role đúng Company A, không truy cập Company B, revoke có hiệu lực ngay.
- Description: Company branch của cùng coherent role workflow, được discover độc lập với Tenant branch.
- Preconditions: Verified BO effective tại Company A; verified staff; Company B distinct UUID; catalog seeded; role versions captured từ responses.
- Test Data: AuthorizationPass42!; STAFF CUSTOM ownerScope COMPANY A; iam.roles.read; foreign company IDs; missing/stale versions; page/size bounds.
- Detailed Procedure:
  1. Anonymous permissions401; owner/staff register/verify; trusted grant BUSINESS_OWNER A; real password login.
  2. Query catalog, create STAFF201, GET/PATCH/replace permission200; missing version400/stale409/no mutation; valid/invalid pagination.
  3. Create foreign company403; assign staff A201; own effective permission present, foreign empty; foreign role/assignment404; public SYSTEM assignment forbidden/not-found.
  4. Revoke assignment làm quyền mất ngay; regrant/deactivate role làm quyền mất; activate rồi deactivate catalog permission vẫn làm quyền mất.
- Expected Result: Exact Company isolation, safe IDOR/version guards và live revoke; không tự nhận Tenant authority.
- Actual Result: A7 Company theory case pass.
- Status: PASSED.
- Related Automated Test: A7 — AuthorizationWorkflowTests.Scoped_role_workflow_enforces_delegation_live_revocation_and_idor("BUSINESS_OWNER"); U4/U5 supporting scope rules.
- Related Endpoint(s): /api/auth/register, /verify-email, /login; GET /api/permissions; POST/GET/PATCH /api/roles; PUT /api/roles/{id}/permissions; POST role activate/deactivate; POST /api/role-assignments và /{id}/revoke; GET /api/accounts/me/permissions.
- Required Role: SYSTEM BUSINESS_OWNER tại A; assigned CUSTOM staff.
- Required Permission: iam.permissions.read, iam.roles.read/manage, iam.role_permissions.manage, iam.role_assignments.read/manage; delegated iam.roles.read.
- Scope: COMPANY A owner/target; COMPANY B foreign.
- MFA requirement: BUSINESS_OWNER không mặc định mandatory; password login khi chưa bật voluntary MFA.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### AT-IAM-005 — Staff invitation

- Feature: Invitation.
- Test Case ID: AT-IAM-005.
- Test Level: System / automated Acceptance; concurrency/atomicity Integration.
- Test Type: Functional / Authorization / Concurrency / Negative.
- Objective: Invitation chỉ cấp CUSTOM role đúng recipient/scope; new/existing acceptance atomic và inviter authority còn hợp lệ.
- Description: AA HTTP onboarding hai branches; BO resend/stale-authority branch; PostgreSQL existing accept/race/rollback.
- Preconditions: Fixture chung; AA với MFA tại tenant và BO tại company; CUSTOM STAFF với iam.roles.read; unique recipient emails; sender fake giữ raw token transient.
- Test Data: InvitationTestPass42!; new email, existing ACTIVE verified account, wrong actor/email override; regenerated token sau5 phút; injected consume exception.
- Detailed Procedure:
  1. AA login qua mandatory enrollment, create custom role/permission rồi invitation; inspect anonymous200 phản ánh AccountExists. Anonymous management401.
  2. New recipient accept/register201; override email400; account email đúng invitation. Existing recipient real login accept200 và repeat200 cùng assignment ID.
  3. Invited staff real login có quyền ở đúng tenant, foreign scope empty; staff/AA không đọc platform admin403; own invitation detail/list200.
  4. D7 wrong actor INVITATION_EMAIL_MISMATCH; hash32 bytes match raw, raw không DB row/event; existing credential/hash/version unchanged, một INVITATION-source assignment đúng scope, accepted timestamp/version.
  5. D7 helper hai concurrent registrations chỉ một winner/một account/grant; injected consumption failure rollback account+grant và invitation vẫn PENDING.
  6. BO resend làm old token inspect400/new200; revoke inviter assignment; acceptance403 INVITATION_NO_LONGER_AUTHORIZED, không tạo recipient account.
- Expected Result: Recipient binding, exact scope, single grant/idempotent authenticated retry, hash-only token, atomic acceptance/rollback, stale token/inviter rejected.
- Actual Result: A8/D7 và called helpers pass.
- Status: PASSED.
- Related Automated Test: A8 — AdministrationWorkflowTests.Staff_invitation_http_onboarding_existing_accept_and_authority_revalidation; D7 — AdministrationWorkflowTests.Invitation_recipient_binding_single_grant_and_atomic_concurrency.
- Related Endpoint(s): POST /api/access-invitations, /inspect, /accept/register, /accept, /{id}/resend; GET /api/access-invitations và /{id}; role management, /api/auth/login/MFA enroll; GET /api/accounts/me/permissions.
- Required Role: AA or BO inviter đúng scope; authenticated intended recipient for existing accept; new onboarding anonymous token-bound.
- Required Permission: iam.access_invitations.manage, iam.access_invitations.read, role management và delegated iam.roles.read theo workflow.
- Scope: TENANT A onboarding; COMPANY exact scope ở resend branch; foreign scope denied.
- MFA requirement: AA mandatory completed; BO/staff normal unless their effective policy requires MFA.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### AT-IAM-006 — Account administration

- Feature: Account Administration.
- Test Case ID: AT-IAM-006.
- Test Level: System / automated Acceptance; last-admin protection Integration.
- Test Type: Authorization / Security / Functional / Concurrency.
- Objective: MFA SA quản lý suspend/reactivate và invalidate auth; không thể loại bỏ last usable SA.
- Description: Representative HTTP admin flow và concurrent disable/trusted revoke protection; không exhaustive state matrix.
- Preconditions: Verified SA với mandatory MFA completed; ACTIVE BO target/password/session; separate D8 fixture có hai usable SA.
- Test Data: InvitationTestPass42!; reason Security investigation/Review complete; response account versions; concurrent opposite SA suspend calls.
- Detailed Procedure:
  1. Real SA MFA login và BO login; GET target detail capture version.
  2. POST suspend đúng version/reason200; old target JWT GET profile401, refresh401, correct-password login denied. DB sessions và refresh revoked, role/credential vẫn tồn tại.
  3. POST reactivate với new version200; target real login lại được; paged admin list pageSize1 có một item.
  4. D8 cho hai admins đồng thời suspend lẫn nhau: chỉ một success, còn một ACTIVE account.
  5. Trusted DOMAIN_EVENT revoke assignment của last remaining SA bị LAST_SUPER_ADMIN_PROTECTED; không xóa last usable authority.
- Expected Result: Admin permissions/MFA đúng; suspension invalidates current auth; reactivation permits new login; last-admin race/revoke denied.
- Actual Result: A9/D8 assertions matched expected; Passed.
- Status: PASSED.
- Related Automated Test: A9 — AdministrationWorkflowTests.Api_admin_state_change_revokes_old_jwt_refresh_and_enforces_login_status("suspend", "reactivate"); D8 — AdministrationWorkflowTests.Concurrent_admin_disables_and_trusted_revoke_cannot_remove_final_usable_super_admin; U7/U8 policy evidence.
- Related Endpoint(s): GET /api/admin/accounts và /{id}; POST /api/admin/accounts/{id}/suspend, /reactivate; /api/auth/login, /refresh, /mfa/enroll/totp/setup, /confirm; GET /api/accounts/me. Trusted revoke là internal ISystemRoleAssignmentService, không frontend endpoint.
- Required Role: SYSTEM SUPER_ADMIN; target BUSINESS_OWNER không có platform administration authority.
- Required Permission: iam.accounts.read và iam.accounts.manage trên PLATFORM.
- Scope: PLATFORM management; target account ownership vẫn được bảo toàn.
- MFA requirement: SUPER_ADMIN mandatory completed; MFA context/session required for platform administration.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

### IT-IAM-002 — Inbox / Outbox integration reliability

- Feature: Integration Reliability.
- Test Case ID: IT-IAM-002.
- Test Level: Integration.
- Test Type: Security / Reliability / Concurrency / Idempotency.
- Objective: Trusted role events đúng producer/payload/scope và atomic; Outbox không false publish, retry ổn định identity.
- Description: Bốn messaging workflows dùng real PostgreSQL với publisher/transport boundary double; không gọi broker production.
- Preconditions: Canonical SYSTEM catalog; verified account/security/session; MessagingOptions batch2/maxRetries2; controlled clock; Pending Outbox rows.
- Test Data: AssociationAdminAccessGrantedV1 producer platform-tenant-service/tenantId; BusinessOwnerAccessGrantedV1/RevokedV1 producer company-membership-service/companyId; repeated/altered eventId/payload/version/type/producer; fake publish exception/commit abort.
- Detailed Procedure:
  1. M3 receive trusted AA event → Processed; repeat same ID → Duplicate; assert một DOMAIN_EVENT exact tenant assignment và processed Inbox, causation/correlation Outbox, session invalidation.
  2. Same ID altered payload/version/producer/type và authenticated producer untrusted → IamException; không thêm privileged grant. Concurrent BO grant Processed+Duplicate; exact company revoke, tenant grant vẫn ACTIVE; chỉ hai legitimate scoped assignments.
  3. M4 injected failure sau flushed business writes rollback role/session/stamp/Outbox; Inbox safe EVENT_PROCESSING_FAILED; retry succeeds.
  4. M1 disabled/unconfigured publisher không send/PublishedAt; failure → FAILED/retry1/safe PUBLISH_FAILED; immediate backoff no send; advance clock/recover → PUBLISHED + timestamp; occurredAt/eventId unchanged; next dispatch không republish. Exhaust retries2 không PublishedAt.
  5. Publisher accepted nhưng SQL transaction abort → row vẫn PENDING; resend nhận cùng eventId hai lần (at-least-once).
  6. M2 hai dispatchers SKIP LOCKED, batch2 xử lý năm rows theo2+2+1 và năm unique IDs.
- Expected Result: Inbox idempotent/integrity/trusted producer fail-closed; atomic side effects/retry; Outbox publish chỉ sau success, sanitized failures/backoff/bounded retries và stable identity khi commit failure.
- Actual Result: M1/M2/M3/M4 assertions matched expected; Passed.
- Status: PASSED.
- Related Automated Test: M1, M2, M3, M4 (section12; M1 calls AssertCommitAbortRedeliversStableEventId).
- Related Endpoint(s): N/A — internal IIntegrationEventReceiver.ReceiveAsync / InboxReceiver và OutboxDispatcher.DispatchAsync, không frontend HTTP API.
- Required Role: Trusted authenticated service producer; internal dispatcher worker, không role frontend.
- Required Permission: Trusted event type/producer allowlist contract; không nhận tùy ý role/permission từ client.
- Scope: TENANT/COMPANY IDs exact theo fixed contract; local Inbox/Outbox.
- MFA requirement: N/A cho service transport; AA grant đổi auth state và bắt buộc MFA ở login sau đó.
- Round 1 Result: PASSED (automated evidence).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2: N/A (no separate formal retest record).
- Round 3: N/A (no separate formal retest record).

## 15. Feature summary for representative report

Feature table tính **8 non-Unit representative cases**, không tính automated method assertions/discoveries. Unit spreadsheet có **6 representative cases**, tổng nguồn report **14 cases**. Automated suite vẫn **32 tests**: nhiều assertions kỹ thuật được gộp trong coherent workflows; một report case có thể mapped nhiều tests. Dự án có chín microservices nên formal report ưu tiên business/security scenarios đại diện. Omitted spreadsheet rows không có nghĩa bỏ automated verification.

| Feature Number | Feature Name | Description / Cases | Precondition | Cases | Passed | Failed | Pending | N/A |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| 1 | Account/Auth | AT-IAM-001 lifecycle; IT-IAM-001 authentication/refresh | Section7 + account fixtures | 2 | 2 | 0 | 0 | 0 |
| 2 | MFA | AT-IAM-002 enrollment/replay/admin policy | Ephemeral keys, TOTP clock, effective roles | 1 | 1 | 0 | 0 | 0 |
| 3 | Tenant Authorization | AT-IAM-003 exact tenant/delegation/live revoke | AA MFA + staff + seeded catalog | 1 | 1 | 0 | 0 | 0 |
| 4 | Company Authorization | AT-IAM-004 exact company/live revoke | BO + staff + seeded catalog | 1 | 1 | 0 | 0 | 0 |
| 5 | Invitation | AT-IAM-005 recipient/concurrency/authority | Authorized custom-role inviter + sender fake | 1 | 1 | 0 | 0 | 0 |
| 6 | Account Administration | AT-IAM-006 suspend/reactivate/last admin | SA MFA + target + two-admin race fixture | 1 | 1 | 0 | 0 | 0 |
| 7 | Integration Reliability | IT-IAM-002 Inbox/Outbox integrity/retry | Trusted envelopes + publisher double | 1 | 1 | 0 | 0 | 0 |
| Total | Non-Unit representative | Section14 only | Entry criteria | 8 | 8 | 0 | 0 | 0 |

| Report source | Before cases | Final cases | Passed | Failed | Pending |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unit spreadsheet representative | 12 | 6 | 6 | 0 | 0 |
| Integration/System/Acceptance representative | 18 | 8 | 8 | 0 | 0 |
| Total representative | 30 | 14 | 14 | 0 | 0 |

## 16. Analysis and release/testing conclusion

Baseline48/48 và final32/32 đều được chạy trên local PostgreSQL bằng iam_user. Không có test fail/skip; không sửa production/API/migration. Bảng section12 trace đủ25 invariants và ghi rõ2 pure infrastructure adapter tests; MFA/RBAC vẫn có PostgreSQL assertions trong HTTP workflows. Build clean; public schema17 business tables, no pending model changes. SHA-256 comparison xác nhận toàn bộ src source/config/migrations và Swagger/FE guides không đổi so với đầu task này.

Nguồn Markdown giữ đủ16 general sections,6 Unit cases và8 non-Unit cases, có metadata/data/procedure/expected/actual/status/method mapping/role/permission/scope/MFA/round fields. Có thể dùng cùng ba official templates để điền Software Test Documentation, Unit Test spreadsheet và Test Report spreadsheet mà không đọc IAM source. Đây là automated local evidence, chưa ký human UAT. Official dates/tester/name vẫn <TBD>; Rounds2/3 N/A. Confidential delivery, authenticated production broker và authoritative external scope relationship adapter vẫn là dependencies nằm ngoài phạm vi đã kiểm chứng, không ghi thành production Passed.

Reproduce từ services/iam-service, đặt IAM_TEST_DB_CONNECTION và ConnectionStrings__DefaultConnection bằng connection được quản lý cục bộ (iam_user, không ghi password vào file):

```powershell
dotnet restore BizConnect.IAM.sln
dotnet build BizConnect.IAM.sln --no-restore
dotnet test BizConnect.IAM.sln --no-build
dotnet ef migrations has-pending-model-changes --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure --no-build
```

Evidence kỹ thuật ngày01-10-2026: ignored .artifacts/test-results/lean-before (48/48); .artifacts/test-results/lean-complete (32/32 trước cleanup); .artifacts/test-results/cleanup-final (32/32 sau đổi tên file/class, authoritative final suite); .artifacts/iam-cleanup/db.log (17 tables, iam_user/non-superuser/no drift); .artifacts/iam-cleanup/protected-manifest.json (production/config/migrations và FE/Swagger snapshot khi cleanup). Cleanup chỉ đổi tên test, cập nhật reference và dọn artifacts/reports, không đổi assertions hay production behavior. Artifacts hỗ trợ audit cục bộ, không phải nguồn cần thêm để điền templates: nội dung case/results cần thiết đã ở Markdown này. Report counts được đối chiếu với headings và feature table; automated methods đối chiếu TRX/inventory.
