# IAM Report 5 Master Source

## 0. Source status

Đây là **nguồn chính duy nhất** cho dữ liệu kiểm thử IAM của Report 5. Dùng file này cùng ba mẫu chính thức để tạo bản Word/Excel đã điền; không cần đọc lại source code. Phạm vi là IAM Service, không phải kết quả kiểm thử toàn bộ BizConnect.

Ngày kiểm chứng kỹ thuật: **02-10-2026, Asia/Saigon**. Kết quả có thẩm quyền nằm duy nhất tại §6; lịch sử ở §7. Build/test và EF pending-model check đã chạy lại sau final role-definition authorization alignment; migration one-active-role giữ nguyên. Dữ liệu kỹ thuật có thể dùng để điền báo cáo; người lập, ngày phát hành/kiểm thử chính thức, lịch và phê duyệt chưa có: `<TBD>`.

Evidence hiện tại (02-10-2026): `.artifacts/iam-final-authorization-audit/verified-tests/luuan_LUTANH_2026-10-02_21_44_12_net8.0.trx` (Unit) và `luuan_LUTANH_2026-10-02_21_44_20_net8.0.trx` (IntegrationTests). `.artifacts/iam-development-seed/` giữ probe/startup logs, baseline và manifest trước thay đổi; `.artifacts/iam-report5-master/` giữ inventory/cấu trúc/công thức mẫu của lượt hợp nhất trước. Evidence ignored được giữ; kết quả và dữ liệu case để điền templates được chép có cấu trúc dưới đây.

**Automated evidence:** assertions của tests thật + PostgreSQL, HTTP qua WebApplicationFactory, external doubles có ghi rõ. `Passed` trong 14 case đại diện là kết quả tổng hợp từ các test liên quan, không phải 14 lượt thao tác manual mới. **Manual/UAT:** chưa có biên bản human UAT hay sign-off; không đổi technical reruns thành Round 2/3. Public local HTTPS login/restart trong audit Development trước đó là evidence lịch sử riêng, không phải lượt Swagger mới của task này.

Ba mẫu đã đọc từ `C:/Users/luuan/Downloads/SEP490/Report/`; bộ `drive-download-20261001T011727Z-1-001` có cùng SHA-256. Chúng không nằm trong Git checkout và không bị chỉnh sửa. Word nhắc tên `Report5_Test Report.xls`, nhưng mẫu thực có tên `Report5_Test Report.xlsx`: dùng bản XLSX thực đã kiểm tra.

## 1. Project / report metadata

| Field | Source value |
| --- | --- |
| Project Name | BizConnect |
| Service / report scope | IAM Service |
| Project Code | <TBD> (mã chính thức của nhóm; không lấy tên folder làm mã) |
| Document title (Word) | Capstone Project Report / Report 5 Software Test Documentation |
| Document title (Unit Cover) | UNIT TEST DOCUMENT |
| Document title (Other Cover) | TEST REPORT DOCUMENT |
| Document Code (Word / Unit / Other) | <TBD> |
| Version | <TBD> (version báo cáo chính thức) |
| Creator / Created By | <TBD> |
| Reviewer/Approver / sign-off | <TBD> |
| Issue Date / cover date | <TBD> |
| Cover location | <TBD> (không dùng Hanoi/August 2019 có sẵn trong mẫu) |
| Official Tester / Executed By | <TBD> |
| Official Test date / Executed Date | <TBD> |
| Technical verification date | 02-10-2026, Asia/Saigon |
| Notes / release modules | Chỉ IAM: Account/Auth, MFA, Tenant/Company Authorization, Invitation, Account Administration, Integration Reliability |
| Reference | IAM Report 5 Master Source; ba official Report 5 templates; TRX technical verification tại §0 |
| Test Environment Setup Description | Windows x64, .NET target net8.0, real PostgreSQL iam_db/iam_user; fixtures isolated schema; HTTP test host, ephemeral keys/clock/senders/publisher. Chi tiết §5.2. |

Document Code trong mẫu là placeholder formula với `XXX`/`vx.x`, không phải mã báo cáo đã được duyệt. Khi tạo bản đã điền, dùng metadata chính thức hoặc `<TBD>`, không tự gán mã/người/ngày. Technical date bên trên không thay thế official Test date.

## 2. Record of Changes source data

Word dùng đúng cột `Date`, `A* / M, D`, `In charge`, `Change Description`. A = Added, M = Modified, D = Deleted. Dữ liệu sau dùng cho Word:

| Date | A* / M, D | In charge | Change Description |
| --- | --- | --- | --- |
| <TBD> | M | <TBD> | Hợp nhất nguồn Report 5, đối chiếu 3 mẫu; technical verification 01-10-2026; giữ 6 Unit + 8 Other case và inventory toàn bộ test. |
| <TBD> | D | <TBD> | Gộp các dữ kiện Development admin/reset email vào master và loại bỏ Markdown audit trùng; giữ evidence ignored. |

Cover của cả hai workbook dùng các cột sau; đây là source cho từng workbook, không gộp mất trường Reference:

| Effective Date | Version | Change Item | *A,D,M | Change description | Reference |
| --- | --- | --- | --- | --- | --- |
| <TBD> | <TBD> | IAM Report 5 source | M | Chuẩn hóa số liệu hiện tại, cấu trúc case, template coverage và ngoại lệ chưa kiểm chứng. | Master source này + ba templates + technical TRX §0. |

## 3. Scope of Testing

IAM sở hữu identity, account lifecycle, authentication, JWT/session/device, refresh rotation/reuse, TOTP/recovery MFA, SYSTEM/CUSTOM RBAC, scope authorization, staff invitations, platform account administration, Inbox/Outbox. IAM là một trong chín service của BizConnect; không sở hữu Company/Association business profile.

**In scope:** registration/verification/forgot/reset/change password, canonical input validation, adaptive password hashing, server-state JWT/session validation, refresh rotation/reuse, encrypted TOTP/hash recovery, role delegation và live revoke, tenant/company isolation, invitation binding/atomicity, admin state/last-admin guard, secure bootstrap và Development seeder, real PostgreSQL constraints/transactions, event idempotency/publish failures, safe errors/rate limit/readiness. NFR/security assertions và traceability ở §9.

**Out of scope:** browser/mobile rendering, production-scale load/performance, penetration-test certification, disaster recovery, full E2E của tám service còn lại, real confidential email provider, production broker và authoritative external UNIT relationship. Không claim chúng Passed.

**Constraints / assumptions:** authorized PostgreSQL reachable; iam_user được tạo/drop schema fixture của chính run. Integration classes serial, explicit races trong từng workflow. Controlled clock và external doubles không chứng minh delivery thật. UNIT→TENANT validator hiện unverified/fail closed. Delivery-dependent Swagger flows blocked khi chưa có legitimate adapter; không đọc hash để tạo raw reset token hay bypass email/MFA. IDE cần restart nếu vừa đổi User environment.

**Entry:** restore/build thành công, DB/secret test configuration sẵn, fixtures migrate được. **Completion:** tất cả discovered tests pass, không failed/skipped, build sạch; high-risk invariants được map; schema/model không drift; source đủ dữ liệu ba mẫu. Acceptance tự động là business criteria evidence; human acceptance còn chờ sign-off.

Scope theo level, đúng yêu cầu Word về in-charge/input/time/focus/acceptance:

| Level | In charge | Inputs / time | Focus | Acceptance criteria |
| --- | --- | --- | --- | --- |
| Unit | <TBD> | Pure validators/policies + fake ports; official schedule <TBD> | Composition/boundaries/scope/delegation/state | Unit assertions pass, không DB/network |
| Integration | <TBD> | Real PostgreSQL, generated data, migrations; official schedule <TBD> | Physical constraints, crypto adapters, transactions/races, Inbox/Outbox | Atomicity/secret storage/idempotency assertions pass |
| System | <TBD> | WebApplicationFactory real IAM HTTP/DB; official schedule <TBD> | Status/contracts/middleware/auth workflows | HTTP/security assertions pass |
| Acceptance | <TBD> | Representative scenarios §11; human dates <TBD> | Business criteria, role/scope/MFA semantics | Automated mapped scenarios pass; human UAT approval <TBD> |

## 4. Test Strategy

Grouped workflows kiểm tra những invariant có rủi ro cao. Dùng PostgreSQL thật, không EF InMemory. Không Skip/Ignore để giảm count. Số test discover và formal report cases là hai population riêng.

### 4.1 Testing Types

| Type | Objective | Technique | Completion criteria |
| --- | --- | --- | --- |
| Functional | Luồng account/auth/invitation hoàn tất đúng | Arrange action sequence, assert DTO/state | Expected outcomes pass |
| Validation/Negative | Chặn malformed/boundary input | Representative equivalence/boundary cases | Safe4xx, no partial effects |
| Security/Authorization | Secret safety, MFA, scope, delegation | Negative actor/scope/replay tests | Forbidden access rejected, hash/cipher storage |
| Database integration | Mapping/constraint/transaction đúng | Real migration, SQL introspection, EF assertions | 17 tables, indexes/FKs, atomic effects |
| Concurrency/Idempotency | Không double consume/grant | Task.WhenAll inside isolated test | Exactly one winner or duplicate-safe result |
| API/System | Contract qua HTTP middleware/controller | WebApplicationFactory with real application/DB | Status/body/auth invariants pass |

### 4.2 Test Levels

X = executed automated coverage. AT = automated business criteria mapped to §11; chưa phải human UAT. Dấu — = N/A tại level này. Hai pure crypto adapter tests phân loại Infrastructure trong IntegrationTests để UnitTests chỉ reference Domain/Application.

| Type of Tests | Unit | Integration | System | Acceptance |
| --- | --- | --- | --- | --- |
| Functional | X | X | X | AT |
| Validation / Negative / Boundary | X | X | X | AT |
| Security / Authorization | X | X | X | AT |
| Database integration | — | X | X (DB behind HTTP) | AT (supporting) |
| Concurrency / Idempotency / Reliability | — | X | X | AT (supporting) |
| API contract / safe errors / readiness | — | — | X | AT (supporting) |
| Human UAT | — | — | — | <TBD> (not executed/signed) |

### 4.3 Supporting Tools

| Purpose | Tool | Vendor/In-house | Version |
| --- | --- | --- | --- |
| Compile/runtime target | .NET / ASP.NET Core | Microsoft | Target8;SDK10.0.401 used |
| Tests | xUnit / test SDK / runner | xUnit.net / Microsoft | 2.9.2 /17.11.1 /2.8.2 |
| Database | PostgreSQL | PostgreSQL community | 18.4 |
| Persistence | EF Core / Npgsql provider | Microsoft / Npgsql | 8.0.11 /8.0.8 |
| HTTP test host | WebApplicationFactory | Microsoft | Mvc.Testing8.0.11 |
| Manual API | Swagger/OpenAPI | Swashbuckle / OpenAPI Initiative | 6.6.2 /3.0.1 |
| TOTP | Otp.NET | Otp.NET maintainers | 1.4.1 |
| Fixtures/fakes | PostgresFixture,TestClock,CapturingSender,Publisher | In-house | Repository version |

## 5. Test Plan

### 5.1 Human Resources

| Worker/Doer | Role | Specific Responsibilities/Comments |
| --- | --- | --- |
| <TBD> | Backend developer | Fix validators/contracts, maintain test fixtures |
| <TBD> | Tester | Run cases, record evidence and defects |
| <TBD> | Security reviewer | Review auth/MFA/RBAC/secret invariants |
| <TBD> | Test lead/reviewer | Review coverage/results, sign release decision |
| <TBD> | DevOps/integration owner | Configure DB, keys, confidential delivery and broker |

### 5.2 Test Environment

Test connection được lấy từ User environment `IAM_TEST_DB_CONNECTION` (hoặc `ConnectionStrings__DefaultConnection`), luôn `iam_db` / `iam_user` tại `127.0.0.1:5432`. Password, RSA private key và AES key nằm ngoài Git. Không dùng postgres admin làm application user.

Mỗi fixture sở hữu schema `iam_test_<GUID>`, migrate schema đó và drop chỉ schema của chính fixture sau run; public/unrelated DB không bị drop/recreate. Host keys RSA2048/AES32 bytes được sinh transient; TestClock deterministic; integration classes serial nhưng Task.WhenAll races vẫn chạy. Normal fixtures opt out cả DevelopmentSuperAdmin và DevelopmentSeed; DEV1/DEV-SEED-1/DEV-SEED-2 opt in theo kịch bản, secure bootstrap disabled trừ focused flow. Fake senders giữ raw token trong memory test, không phải endpoint debug/Swagger.

| Purpose | Tool | Provider | Version | Configuration notes |
| --- | --- | --- | --- | --- |
| OS / CLI | Windows x64 / PowerShell | Microsoft | Windows 10.0.26200.0; PowerShell 5.1.26100.9444 | Local developer machine |
| Compile / execute | .NET SDK / ASP.NET Core | Microsoft | SDK 10.0.401; target/runtime family 8 | Six projects in independent BizConnect.IAM.sln |
| Database | PostgreSQL | PostgreSQL community / existing postgres-pgvector container | 18.4 | 127.0.0.1:5432; iam_db / iam_user; non-superuser; 17 tables |
| Persistence | EF Core / Npgsql | Microsoft / Npgsql | 8.0.11 / 8.0.8 | Real migration, isolated SearchPath |
| HTTP fixture | WebApplicationFactory | Microsoft | 8.0.11 | Real middleware/controllers/services; test JWT issuer https://iam.test, audience bizconnect.test |
| Test runtime | xUnit / test SDK / runner | xUnit.net / Microsoft | 2.9.2 / 17.11.1 / 2.8.2 | Unit can parallelize; Integration serial across classes |
| Swagger / manual browser | Swashbuckle/OpenAPI; browser | Swashbuckle / OpenAPI Initiative / <TBD> | 6.6.2 / 3.0.1; browser <TBD> | Local HTTPS https://localhost:5100/swagger/index.html; no new manual run |
| Local keys | RSA signing + AES-GCM keyring | Microsoft crypto / in-house adapters | RSA local 3072; test 2048; AES32-byte key | User secrets outside repo; only validity verified, values withheld |
| Local / Docker / Gateway URLs | Kestrel / Docker / Ocelot | Microsoft / Docker / ThreeMammals | Target ASP.NET8; Docker/Ocelot exact installed <TBD> | Local IAM HTTPS5100; Docker host HTTP5100→container8080; Gateway host HTTP5000, local IAM downstream HTTPS5100; Compose downstream HTTP iam-service:8080 |
| Action/invitation delivery | Unconfigured senders; CapturingSender test double | In-house | Current repository | Runtime sends no email; tests capture transient only |
| Email provider / frontend reset URL | Notification scaffold | In-house | Not implemented/configured | SMTP/Gmail NOT CONFIGURED; no IAM delivery adapter or FE reset URL config |
| Messaging transport | Controlled publisher / authenticated producer input | In-house doubles | Current repository | Local reliability verified; production broker not verified |
| External UNIT relationship | UnverifiedScopeRelationshipValidator | In-house | Current repository | Fail closed; real authoritative adapter unavailable |

### 5.3 Test Milestones

Mẫu Word có một cột gộp **Milestone Task**, không có ID/task/date kép như bản source cũ. Technical snapshots §7 không phải official milestone dates.

| Milestone Task | Start Date | End Date |
| --- | --- | --- |
| M1 — Restore/build và xác nhận environment | <TBD> | <TBD> |
| M2 — Chạy Unit/Integration/System/security workflows | <TBD> | <TBD> |
| M3 — Đối chiếu template và formal case mapping | <TBD> | <TBD> |
| M4 — Review kết quả, limitations và generation readiness | <TBD> | <TBD> |
| M5 — Human UAT / approval | <TBD> | <TBD> |

## 6. CURRENT AUTHORITATIVE RESULT

Kết quả chạy lại ngày 02-10-2026; lấy từ hai TRX §0, phân nhóm theo assembly và `[Trait("Suite", ...)]` của method thực, không lấy số từ Markdown cũ.

| Category / assembly | Discovered | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Unit / BizConnect.IAM.UnitTests | 8 | 8 | 0 | 0 |
| Infrastructure / BizConnect.IAM.IntegrationTests | 15 | 15 | 0 | 0 |
| API/System / BizConnect.IAM.IntegrationTests (Suite=API) | 13 | 13 | 0 | 0 |
| Messaging / BizConnect.IAM.IntegrationTests | 4 | 4 | 0 | 0 |
| TOTAL (không cộng subtotal lần nữa) | 40 | 40 | 0 | 0 |

IntegrationTests subtotal = **15 + 13 + 4 = 32**. Grand total = **8 + 32 = 40**. Infrastructure gồm 13 database workflows và 2 pure adapters D9/D10; không phải cả 15 đều dùng database. Inventory §8 gồm 40 discovered rows.

| Verification | Actual result |
| --- | --- |
| dotnet restore BizConnect.IAM.sln | Succeeded; all projects up-to-date |
| dotnet build BizConnect.IAM.sln --no-restore | Succeeded; 0 errors / 0 warnings |
| dotnet test BizConnect.IAM.sln --no-build --logger trx | 40 passed / 0 failed / 0 skipped |
| Database application identity | current_user=iam_user; current_database=iam_db; rolsuper=false |
| Public business tables | 17; excludes __EFMigrationsHistory |
| Fixture schema constraints D1 | 17 PKs; 23 restrictive FKs; 27 CHECK constraints; indexes for email/scope/active grants |
| EF has-pending-model-changes | No changes have been made to the model since the last migration. |
| Migration / schema modification | Added 20261002093627_OneActiveRoleAssociationRbac: unique active-account index, Tenant-only custom owner and Tenant/Unit invitation checks, canonical Company management permission removal. Initial migration unchanged; public upgrade succeeded, two migrations applied; fixture tests cover rollback/upgrade and conflict guard |
| Real local key configuration | JWT issuer https://localhost:5100; RSA3072 valid; MFA encryption options valid; secret values withheld |
| Public local state | 7 accounts: unchanged verified ACTIVE admin + six demo accounts; 6 verified accounts, 0 active MFA factors; three canonical SYSTEM roles, no duplicate active grant |
| Historical actual Development process audit (01-10-2026) | Two public starts preserve exact graph/credential/stamp/counts; isolated HTTPS login/profile200, admin403, profile change200/password change204; restart keeps changes, new password200, initial password401; owned test schema removed |

Public business tables: `account`, `account_security_state`, `password_credential`, `account_action_token`, `device`, `session`, `refresh_token`, `mfa_factor`, `mfa_recovery_code`, `role`, `permission`, `permission_scope`, `role_permission`, `account_role_assignment`, `access_invitation`, `inbox_message`, `outbox_message`.

Reproduce from `services/iam-service` with locally managed connection environment (no password in this source):

```powershell
dotnet restore BizConnect.IAM.sln
dotnet build BizConnect.IAM.sln --no-restore
dotnet test BizConnect.IAM.sln --no-build --logger trx --results-directory ../../.artifacts/iam-final-authorization-audit/verified-tests
dotnet ef migrations has-pending-model-changes --project src/BizConnect.IAM.Infrastructure --startup-project src/BizConnect.IAM.Infrastructure --no-build
```

EF uses `ConnectionStrings__DefaultConnection`; tests use `IAM_TEST_DB_CONNECTION`. Restore/build/full test and model check succeeded. This update enforces one ACTIVE assignment globally, TENANT-owned Association CUSTOM roles and Association Staff invitations. COMPANY remains SYSTEM BUSINESS_OWNER scope without staff management; shared assignment policy normalizes expiry, preserves trusted replay and rejects conflicts. One focused migration updates index/checks/catalog. Authentication/password/MFA/session/DTO/controller routes/ports and both Development seeders remain unchanged.

### RBAC migration and stale-claim audit (02-10-2026)

Preflight on PostgreSQL18.4 found zero accounts with multiple ACTIVE rows, zero CUSTOM non-TENANT roles and zero COMPANY invitations. Applied OneActiveRoleAssociationRbac as iam_user (rolsuper=false), without account/assignment cleanup. Public still has7 accounts and17 business tables,3 SYSTEM definitions; role-permission counts SA11/AA8/BO3. Catalog index is UNIQUE(account_id) WHERE status='ACTIVE'; no clock predicate. Both narrowed CHECK constraints match the current model. Actual Development startup after migration served HTTPS5100 readiness200 and Swagger; task-owned process was stopped afterwards.

D1's owned isolated schema verifies old→new migration with existing canonical catalog: two conflicting active rows block upgrade and remain intact; explicit fixture-only revocation permits upgrade, preserving history. Down/up and startup catalog verification pass. No initial migration rewrite or other-service DB changes.

Stale-claim classification: current IAM code/tests and five canonical docs have been aligned. Initial migration/Designer retains the historical COMPANY-capable schema; new migration Down intentionally describes rollback, not current product permission. Legacy enum members stay decode-compatible but API/model constraints reject invalid custom/invitation usage. Generated bin/obj/cache are ignored. Repository-wide search found no positive Business Staff/Company-custom-RBAC claim in another service source/contract requiring an owner change. COMPANY system-scope/event references remain valid. No stage/commit/push; existing external pending changes preserved. Runtime UNIT relationship and delivery adapters remain unconfigured; tests use explicit doubles, not claimed production integrations.

## 7. HISTORICAL TEST EVOLUTION

Các snapshot này chỉ là **HISTORY**, không phải kết quả hiện tại. Không cộng số test của nhiều lượt chạy với nhau.

| Historical stage | Discovered / Passed | Evidence | Meaning |
| --- | --- | --- | --- |
| Restored baseline | 523 / 523 (110 + 413) | .artifacts/test-results/final-audit-restored/*.trx | Restored earlier suite |
| Pre-lean baseline | 48 / 48 (12 + 36) | .artifacts/test-results/lean-before/*.trx | Grouped pre-consolidation snapshot |
| Lean / cleanup | 32 / 32 (8 + 24) | .artifacts/test-results/cleanup-final/*.trx | Renamed/consolidated workflows |
| Secure bootstrap | 35 / 35 (8 + 27) | .artifacts/iam-bootstrap/final-tests/*.trx | Added B1–B3 |
| Development admin | 37 / 37 (8 + 29) | .artifacts/iam-development-admin/verified-tests/*.trx | Added DEV1/DEV2 |
| Master-source verification (history) | 37 / 37 (8 + 29) | .artifacts/iam-report5-master/tests/*.trx | Previous consolidation run |
| Development demo data (history) | 39 / 39 (8 + 31) | .artifacts/iam-development-seed/tests/*.trx | Added DEV-SEED-1/DEV-SEED-2 |
| One-active-role RBAC | See §6 only | .artifacts/iam-rbac-alignment/verified-tests/*.trx | Replaced A6/A7 scopes; added D11 and expanded existing grouped workflows |

Historical consolidation accounting:  **0 standalone entry bị xóa mà không chuyển kiểm tra hành vi cần thiết; 17 entry được gộp/thay thế; 1 Unit delegation test mới**; net giảm 16 (48 → 32). Unit: valid/boundary, email valid/invalid, custom-role code/scope gộp ba entry; profile và pagination/version chuyển hai entry vào HTTP; thêm một pure delegation test (12 − 5 + 1 = 8). Integration: 12 donor entries gộp vào 10 workflow (36 − 12 = 24). Assertion helpers là private, được gọi và await trong retained Facts/Theories; không Skip/Ignore, không đổi sang EF InMemory.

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

Profile bounds (150/151, phone 30/31, trim/null) chạy trong A2; pagination (page 0/100001, size 0/101 và hợp lệ 1/100), missing/stale version chạy trong A6. Các donor không còn được discover độc lập; assertions vẫn thực thi và làm workflow fail khi sai. Schema test giữ exact tables/migration, restrictive FKs và security-critical indexes/checks, bỏ mirror mọi column thường và helper không được gọi.

## 8. Complete automated-test inventory

Mỗi dòng là **một discovered test**. Assembly U = `BizConnect.IAM.UnitTests`; I = `BizConnect.IAM.IntegrationTests` (đều target net8.0). Cột Class ghi full namespace. Suite Unit do assembly; Infrastructure/API/Messaging là method Suite trait. Các class persistence còn có Category=Persistence; trait này không dùng thay Suite hay cộng thêm count.

A6/A7 hiện là hai Facts riêng: Association positive workflow và Company SYSTEM boundary. D11 là một grouped Fact cho one-active-role/concurrency. A9 là Theory một InlineData (`suspend`,`reactivate`), discover 1. M3 là Theory một InlineData `true`, discover 1. Branches/loops trong Facts và helper không tạo thêm discovered cases.

| Ref | Assembly | Class (full name) | Method / discovered arguments | Category | Primary behavior verified | Report case mapping |
| --- | --- | --- | --- | --- | --- | --- |
| U1 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Password_policy_accepts_valid_input_and_exact_length_boundaries | Unit | Composition + 10/128 vs 9/129; giữ whitespace | UT-IAM-001 |
| U2 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Invalid_password_composition_is_rejected | Unit | ASCII groups, special không phải whitespace | UT-IAM-002 |
| U3 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Email_validation_normalizes_canonical_input_and_rejects_unsafe_formats | Unit | Canonical email + unsafe syntax | UT-IAM-003 |
| U4 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | System_roles_accept_only_their_scope | Unit | SA PLATFORM, AA TENANT, BO COMPANY | UT-IAM-004 |
| U5 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Custom_roles_reject_reserved_codes_cross_scope_and_unverified_inheritance | Unit | Reserved code, exact owner scope, fail-closed UNIT relationship | UT-IAM-005 |
| U6 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Permission_delegation_rejects_unowned_and_platform_only_authority_before_writes | Unit | Real service rejects unowned, reserved-definition and PLATFORM-only delegation; no writes/events | UT-IAM-005 |
| U7 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Account_transitions_require_valid_state_verified_email_and_reason | Unit | State/verified-email/reason rules | UT-IAM-006 |
| U8 | U | BizConnect.IAM.UnitTests.SecurityPolicyTests | Failed_login_lockout_expires_and_success_clears_failures | Unit | Controlled clock, lockout boundary/reset | UT-IAM-006 |
| D1 | I | BizConnect.IAM.IntegrationTests.Persistence.PersistenceTests | Migration_creates_exact_schema_and_physical_constraints | Infrastructure | 17 tables, 2 migrations, no model drift, FK/index/check; upgrade/down, conflict guard and canonical catalog conversion | IT-IAM-001 (schema environment evidence); IT-IAM-002 |
| D2 | I | BizConnect.IAM.IntegrationTests.Accounts.AccountWorkflowTests | Registration_security_transaction_and_case_insensitive_concurrency | Infrastructure | Hash-only registration + one email winner | AT-IAM-001 |
| D3 | I | BizConnect.IAM.IntegrationTests.Accounts.AccountWorkflowTests | Verification_is_atomic_single_use_and_updates_account_and_outbox | Infrastructure | Concurrent verification + replay | AT-IAM-001 |
| D4 | I | BizConnect.IAM.IntegrationTests.Accounts.AccountWorkflowTests | Reset_rotates_credentials_stamp_invalidates_tokens_and_revokes_sessions_atomically | Infrastructure | Concurrent reset, hashes, credentials/stamp/session | AT-IAM-001 |
| D5 | I | BizConnect.IAM.IntegrationTests.Authentication.AuthenticationWorkflowTests | Login_secret_storage_account_state_and_live_session_validation | Infrastructure | RS256 claims, hash-only session/device token, account statuses, live stamp/session | IT-IAM-001 |
| D6 | I | BizConnect.IAM.IntegrationTests.Authentication.AuthenticationWorkflowTests | Concurrent_refresh_exactly_one_consumes_then_strict_reuse_revokes_winner | Infrastructure | Normal rotation, parent/successor, race/reuse, family revoke | IT-IAM-001 |
| D7 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Invitation_recipient_binding_single_grant_and_atomic_concurrency | Infrastructure | Hash-only token, email binding, existing credential unchanged, accept/race/rollback | AT-IAM-005 |
| D8 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Concurrent_admin_disables_and_trusted_revoke_cannot_remove_final_usable_super_admin | Infrastructure | Concurrent disables + trusted final-admin revoke denied | AT-IAM-006 |
| D9 | I | BizConnect.IAM.IntegrationTests.Accounts.SecurityAdapterTests | Password_and_opaque_token_representations_preserve_secret_security | Infrastructure | PBKDF2V3 salt/algorithm, whitespace, opaque token/hash | AT-IAM-001; IT-IAM-001 |
| D10 | I | BizConnect.IAM.IntegrationTests.Mfa.MfaAdapterTests | Mfa_cryptography_binds_encrypted_secrets_and_validates_totp_window | Infrastructure | AES-GCM binding/tamper; TOTP window/recovery hashes | AT-IAM-002 |
| A1 | I | BizConnect.IAM.IntegrationTests.Accounts.AccountWorkflowTests | Public_api_full_flow_and_openapi_never_expose_secret_response_fields | API/System (Suite=API) | Public lifecycle + safe contracts | AT-IAM-001 |
| A2 | I | BizConnect.IAM.IntegrationTests.Authentication.AuthenticationWorkflowTests | Profile_change_password_and_logout_http_flow | API/System (Suite=API) | Profile bounds; change password, refresh/logout | AT-IAM-001 |
| A3 | I | BizConnect.IAM.IntegrationTests.Authentication.AuthenticationWorkflowTests | Session_device_lists_ownership_device_scope_and_logout_all | API/System (Suite=API) | Ownership, device scope, pagination, logout-all | IT-IAM-001 |
| A4 | I | BizConnect.IAM.IntegrationTests.Mfa.MfaWorkflowTests | Optional_mfa_enrollment_secret_storage_and_atomic_code_consumption | API/System (Suite=API) | Optional enrollment, encrypted seed/hash recovery, challenge/replay/concurrency | AT-IAM-002 |
| A5 | I | BizConnect.IAM.IntegrationTests.Mfa.MfaWorkflowTests | Mandatory_enrollment_promotes_same_session_with_new_stamp_and_cannot_disable | API/System (Suite=API) | SA và AA branches, same-session promotion, disable denied | AT-IAM-002 |
| A6 | I | BizConnect.IAM.IntegrationTests.Authorization.AuthorizationWorkflowTests | Association_role_workflow_enforces_delegation_live_revocation_and_idor | API/System (Suite=API) | Tenant HTTP + real delegation DB checks; legacy CUSTOM definition writes denied, delegated staff management retained | AT-IAM-003 |
| A7 | I | BizConnect.IAM.IntegrationTests.Authorization.AuthorizationWorkflowTests | Business_owner_is_company_system_only_and_cannot_manage_association_staff | API/System (Suite=API) | Company SYSTEM isolation, custom-RBAC/invitation denial, no partial effects, trusted revoke | AT-IAM-004 |
| A8 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Staff_invitation_http_onboarding_existing_accept_and_authority_revalidation | API/System (Suite=API) | New/existing recipient, exact scope, resend/stale inviter | AT-IAM-005 |
| A9 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Api_admin_state_change_revokes_old_jwt_refresh_and_enforces_login_status(action: "suspend", restore: "reactivate") | API/System (Suite=API) | MFA SA management, JWT/refresh invalidation | AT-IAM-006 |
| A10 | I | BizConnect.IAM.IntegrationTests.Integration.OperationalSecurityTests | Safe_api_validation_rate_limit_and_dependency_readiness | API/System (Suite=API) | Safe 400/401/404/429, readiness/live | IT-IAM-001 |
| M1 | I | BizConnect.IAM.IntegrationTests.Integration.MessagingIntegrationTests | Outbox_publish_retry_and_commit_failure_preserve_delivery_identity | Messaging | Publish/retry/backoff/exhaustion/commit failure | IT-IAM-002 |
| M2 | I | BizConnect.IAM.IntegrationTests.Integration.MessagingIntegrationTests | Concurrent_dispatchers_skip_locked_rows_and_bound_batches | Messaging | SKIP LOCKED, two workers, bounded batches | IT-IAM-002 |
| M3 | I | BizConnect.IAM.IntegrationTests.Integration.MessagingIntegrationTests | Trusted_role_event_atomic_idempotent_exact_scope_and_causation(association: True) | Messaging | Idempotency, integrity/producer, exact grant/revoke, causation | IT-IAM-002 |
| M4 | I | BizConnect.IAM.IntegrationTests.Integration.MessagingIntegrationTests | Handler_failure_after_flushed_side_effects_rolls_back_role_session_stamp_and_outbox | Messaging | Flushed side effects rollback, sanitized error, retry | IT-IAM-002 |
| B1 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | First_run_bootstrap_is_hash_only_restart_safe_and_requires_mfa_over_http | API/System (Suite=API) | First startup; adaptive hash; PLATFORM/NULL/BOOTSTRAP; changed inputs no-op; mandatory MFA before privileged HTTP access | AT-IAM-006 |
| B2 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Bootstrap_disabled_invalid_collision_and_failed_grant_leave_no_privilege_or_partial_account | Infrastructure | Disabled/invalid config; existing ordinary email refused unchanged; failed grant after flush rolls back all state/events | AT-IAM-006 |
| B3 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Concurrent_bootstrap_instances_with_different_emails_create_one_admin_without_mfa_dependency | Infrastructure | Exactly one admin across concurrent instances; MFA-less admin counts; expired/revoked grants do not | AT-IAM-006 |
| DEV1 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Development_host_seeds_once_keeps_hash_only_requires_mfa_and_preserves_changed_password_on_restart | API/System (Suite=API) | Hosted Development startup, hash-only, canonical policy unchanged, MFA HTTP, restart preserves changed password | AT-IAM-006 |
| DEV2 | I | BizConnect.IAM.IntegrationTests.Administration.AdministrationWorkflowTests | Development_seed_rejects_email_adoption_and_never_runs_in_other_environments | Infrastructure | Production/Staging/Testing even enabled and disabled Development no-op; ordinary/real BOOTSTRAP collision never adopted | AT-IAM-006 |
| DEV-SEED-1 | I | BizConnect.IAM.IntegrationTests.Administration.DevelopmentDataSeedTests | Development_data_startup_creates_six_hash_only_accounts_and_enforces_login_status_and_no_authority | API/System (Suite=API) | Actual test-host startup, six deterministic hash-only graphs, status403 codes, wrong401, profile200/admin403, foreign session404; no seed grants/transient artifacts | IT-IAM-001; AT-IAM-006 |
| DEV-SEED-2 | I | BizConnect.IAM.IntegrationTests.Administration.DevelopmentDataSeedTests | Development_data_seed_is_atomic_concurrent_restart_safe_environment_guarded_and_never_adopts_collisions | Infrastructure | Concurrent0+6, environment/flag guards, failed hash/collision rollback, changed password/profile/status/MFA/session/device/refresh preserved, admin unchanged | AT-IAM-006 |
| D11 | I | BizConnect.IAM.IntegrationTests.Authorization.AuthorizationWorkflowTests | One_active_role_is_global_idempotent_expiry_aware_and_database_enforced_under_races | Infrastructure | SYSTEM/CUSTOM/global conflict, exact trusted retry, revoke/expiry replacement, concurrent grants, direct DB uniqueness and safe conflict translation | AT-IAM-003; AT-IAM-004; IT-IAM-002 |

## 9. Security / invariant coverage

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
| 18 | Company SYSTEM authority does not cover another Company or Tenant RBAC | U4/A7 foreign Company roles/permissions empty; Tenant custom mutations404/create403 |
| 19 | Delegation không vượt authority | U6 unowned/platform-only rejected, zero writes/events; A6 stronger role grant bị FORBIDDEN |
| 20 | Invitation recipient bound | D7 wrong actor INVITATION_EMAIL_MISMATCH; A8 email override400 |
| 21 | Invitation concurrency-safe | D7 same-token registration race and two distinct invitations for one account: one winner; loser stays PENDING; injected consumption failure rolls back account/grant/acceptance |
| 22 | Last usable SUPER_ADMIN protected | D8 concurrent disables một success; cuối cùng trusted revoke LAST_SUPER_ADMIN_PROTECTED |
| 23 | Inbox idempotent | M3 repeated ID Duplicate và concurrent grant Processed+Duplicate |
| 24 | Altered/wrong producer event rejected | M3 altered payload/version/type/producer và untrusted identity ném IamException; chỉ hai legitimate scoped assignments |
| 25 | Outbox không false PUBLISHED | M1 disabled/unconfigured/failed không PublishedAt, failure FAILED, success mới PUBLISHED; commit abort PENDING và resend same ID |

| # | Additional invariant | Retained test evidence |
| --- | --- | --- |
| 26 | Secure bootstrap atomic, no adoption/reset; concurrent first run creates one usable admin | B1/B2/B3; trusted SYSTEM SUPER_ADMIN PLATFORM/NULL/BOOTSTRAP; MFA-less usable admin prevents duplicate bootstrap |
| 27 | Development-only flag and environment guard; no promotion of pre-existing email | DEV2 Production/Staging/Testing enabled=true all no-op; Development disabled no-op; ordinary and real BOOTSTRAP collision both refused |
| 28 | Development restart preserves credential/stamp/MFA/grant and changed password | DEV1 startup no-op; HTTP change-password then restart, changed hash/stamp preserved; new password still requires MFA |
| 29 | Canonical password policy unchanged despite shared demo exception | DEV1 initial demo hash verifies; PasswordPolicy rejects the demo length; U1/U2 validate canonical 10–128 policy |
| 30 | Public registration / role APIs cannot select privileged SYSTEM authority | A1 role injection400; A6 public SYSTEM assignment rejected; M3 trusted producer allowlist |
| 31 | Errors/readiness do not leak request secrets or misreport unhealthy dependencies | A10 correlation/trace/no-store, safe400/401/404/429; schema/transport readiness503, live200 |
| 32 | Demo data creates only six deterministic account graphs with adaptive hashes, no privilege or runtime artifacts | DEV-SEED-1 checks initial Account/Security/Credential, real login/profile/admin/foreign session failures and four account statuses |
| 33 | Demo seed is guarded, atomic, concurrent-safe and create-missing-only | DEV-SEED-2 tests other environments/disabled flag, concurrent runs, hash/collision rollback; HTTP password/profile changes and runtime status/MFA/session/device/refresh survive restart; admin unchanged |
| 34 | One ACTIVE role globally, including scheduled grants | D11 SYSTEM/CUSTOM/second Tenant conflicts, trusted exact replay, revoke/expiry replacement, concurrent trusted and direct EF writes; PostgreSQL partial unique index and safe business error mapping |
| 35 | Association-only CUSTOM owner and invitation target | U5 rejects PLATFORM/COMPANY owner; A6 SUPER_ADMIN manages two Tenants, AA foreign scope denied, valid UNIT succeeds/foreign UNIT denied; D1 PostgreSQL rejects COMPANY role/invitation |
| 36 | Existing-role recipient cannot accept another staff role | D7 real HTTP SA/AA/BO/CUSTOM recipients return409 ROLE_ALREADY_ASSIGNED; invitation stays PENDING, assignment/outbox unchanged |

Development evidence details: local demo email `tienanhhaha@gmail.com`, display name `BizConnect Development Super Admin`. Credential intentionally shared by repository is **Development only, NEVER Production**; this source adds no credential value. Storage is ACTIVE/verified BOOTSTRAP Account + AccountSecurityState + adaptive Identity PBKDF2 V3 credential (210,000 work factor), SYSTEM SUPER_ADMIN ACTIVE assignment PLATFORM/NULL, BOOTSTRAP provenance. Seeder never persists plaintext, action verification token or TOTP seed, and adds no table/migration. Canonical register/change/reset and secure-bootstrap minimum10 policy is unchanged. The initial 9-character Development credential is only a pre-generated hasher representation, not a weaker runtime password policy or a replacement verifier.

Development seed requires both `IsDevelopment()` and `DevelopmentSuperAdmin:Enabled`; checks exist in hosted startup and scoped seeder before DB work. Flag is enabled only in appsettings.Development.json. Fixed AccountId `937e418b-8ec5-45c1-ae30-f7e6de49d3c1` and GrantSourceId `c96abdb2-91a3-4f56-8ef9-f948b5dd2d6b` identify this flow in existing columns. Collision with another account, even genuine BOOTSTRAP at same email, fails closed without promotion/reset. Advisory RBAC lock/transaction protects graph/grant. Valid existing demo graph is a no-op; damaged graph fails closed, no repair/reset of credential. Environment guard prevents creation but does not delete demo credentials already present in a reused DB: do not reuse Development DB in real environments.

Historical real API audit on 01-10-2026: Development startup provisioned local public account; hasher verifier succeeded; HTTPS5100 login returned200 `MFA_ENROLLMENT_REQUIRED`; using challenge as admin bearer returned401. Two successive actual process starts preserved AccountId, credential fingerprint/version/changedAt, stamp, assignment ID, session/factor counts and exactly one account/assignment. DEV1 independently proves enrollment→admin200 and HTTP password-change restart preservation. No public MFA enrollment was performed by the audit; readonly check in §6 still has0 active factors. No hardcoded OTP seed or MFA bypass. Evidence retained under `.artifacts/iam-development-admin/`: `probe/`, `restart-baseline.json`, `hash-generator/`, `verified-tests/`; earlier attempts remain distinct. Earlier migration hash baseline is `.artifacts/iam-bootstrap/migrations-before.json`.

Previous Development task changed only: Infrastructure DevelopmentSuperAdminSeeder/DI, API Development flag, test factory opt-out and DevelopmentAdminTests, IAM README/source/audit, ignored generator/probe/baseline/TRX. Those pre-existing changes are not edits in this consolidation. Prior Docker Desktop/existing PostgreSQL startup was for local verification; prior API process was stopped to release Visual Studio port. No database was dropped/recreated or application role replaced.

## 10. UNIT TEST TEMPLATE DATA

### 10.1 Actual workbook contract and layout

`Report5_Unit Test.xls` is BIFF XLS, not XLSX renamed. Actual sheets: **Guideline, Cover, Functions, Statistics, Function 1, Function 2, Function3, Example**. Guideline/Example are instructions/sample data, not IAM cases. Function sheets use **columns for cases**, not one case per row: IDs row9 (F9 onwards), Condition rows10–30, Confirm rows31–38, Type row39, Passed/Failed row40, Executed Date row41, Defect ID row42. Example uses different shifted result rows and duplicate sample IDs; do not count it.

Formal policy remains **6 Unit cases mapped to 8 automated Unit tests**. In a populated copy, clone Function 1 into six sheets `UT-IAM-001`…`UT-IAM-006`, one formal case column F in each, link six Functions rows and Statistics rows. UT005 and UT006 are explicitly composite function groups under the user's representative-case policy; supporting methods are listed rather than turning assertions into formal columns. Remove sample TC IDs/results from populated areas so they cannot be counted; preserve the originals supplied as templates.

Unit Cover / Statistics metadata comes from §1–2. Functions sheet columns, exactly: `No`, `Requirement Name`, `Class Name`, `Function Name`, `Function Code(Optional)`, `Sheet Name`, `Description`, `Pre-Condition`. Map each case below: sequential No1–6, Requirement Name=Objective, Class Name=Component/Class, Function Name=Function/Method, Function Code=case ID, Sheet Name=case ID, Description=Execution Description, Pre-Condition=Preconditions. `Test Environment Setup Description`: pure Domain/Application, fake ports for delegation, no database/network, .NET/xUnit versions §5.2.

Function header fields: Function Code=C2, Function Name=L2, Created By=C3, Executed By=L3, Lines of code=C4, Lack of test cases=L4, Test requirement=C5. Counts: Passed=A7, Failed=C7, Untested=F7, N/A/B=L7/M7/N7, Total Test Cases=O7. Here `N/A/B` means Normal/Abnormal/Boundary counts, **not** Not Applicable.

`Normal number of Test cases/KLOC` (Functions E6) is a sample default100; no customer-approved density norm/LOC convention exists. Source value **N/A** (not measured/applicable for these composite representative cases). `Lines of code` is **N/A** for this report representation, not fabricated numeric LOC; `Lack of test cases` consequently N/A by template formula. A numeric density audit, if later requested, is a separate requirement needing a defined LOC convention; do not reuse sample100/300 or -5/15.

Each sheet's Condition→Precondition and input rows are supplied in case Preconditions/Input Data/Execution Description below; mark `O` at the one case column for each applicable condition/check. `Confirm→Return`, `Exception`, `Log message` values are explicitly supplied in §10.2. Mixed subchecks stay in the same formal case. Do not copy example date/month/year/return T/F values that are unrelated to IAM.

Created By, Executed By/Tester, Executed Date/Test Date: `<TBD>` for every case. `Passed/Failed` code **P** for all six; `Defect ID` **N/A (no product defect recorded in these passing cases)**. A negative test that correctly raises IamException is P, not F. Actual/Expected/Procedure/Notes below are additional source data for Word/traceability even though XLS has no separate Actual column.

### 10.2 Exact confirmation / result fields

| ID / Function Code / Sheet Name | Description / Test requirement | Type row39 | Confirm: Return | Confirm: Exception | Confirm: Log message | Passed/Failed | Executed Date / Tester | Defect ID | Passed / Failed / Untested / N / A / B / Total |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| UT-IAM-001 | Canonical password valid/length boundary; preserve spaces | B | Validate succeeds for valid10/128 and original spaces | IamException PASSWORD_TOO_SHORT at9/trimmed8; PASSWORD_TOO_LONG at129 | N/A (no log assertion in pure method) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 0 / 0 / 1 / 1 |
| UT-IAM-002 | Reject invalid composition | A | No invalid input accepted | IamException for each listed invalid string | N/A (no log assertion) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 0 / 1 / 0 / 1 |
| UT-IAM-003 | Canonical email + unsafe syntax/length checks | B | person@example.test for normalized valid input | IamException for blank/malformed/display-name/CRLF/overlong | N/A (no log assertion) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 0 / 0 / 1 / 1 |
| UT-IAM-004 | SYSTEM scope compatibility matrix | N | true only SA PLATFORM / AA TENANT / BO COMPANY; false others | N/A (boolean matrix) | N/A (no log assertion) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 1 / 0 / 0 / 1 |
| UT-IAM-005 | CUSTOM role code/scope and delegation composite group | A | FINANCE_01; own scope true, foreign/unverified UNIT false; zero writes/events | IamException invalid/reserved role code; FORBIDDEN; PERMISSION_NOT_ASSIGNABLE | N/A (no log assertion) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 0 / 1 / 0 / 1 |
| UT-IAM-006 | Account transition/reason and lockout composite group | A | Valid transition status; Fail/IsLocked threshold/expiry bools; Succeed clears count/expiry | IamException for invalid transition/unverified unlock/unsafe reason | N/A (no log assertion) | P | <TBD> / <TBD> | N/A | 1 / 0 / 0 / 0 / 1 / 0 / 1 |

### 10.3 Six representative Unit cases

Actual/Status use §6 automated assertions; official human dates/tester remain `<TBD>`.

### UT-IAM-001 — Password policy valid + boundary

- Test Case ID: UT-IAM-001.
- Function Code / Sheet Name: UT-IAM-001.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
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
- Function Code / Sheet Name: UT-IAM-002.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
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
- Function Code / Sheet Name: UT-IAM-003.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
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
- Function Code / Sheet Name: UT-IAM-004.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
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
- Function Code / Sheet Name: UT-IAM-005.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
- Component / Class: ScopeRules, RoleManagementService; SecurityPolicyTests; delegation test doubles.
- Function / Method: RoleCode, CompatibleAsync, ReplacePermissionsAsync.
- Objective: CUSTOM role không giả SYSTEM/cross-scope; delegation không vượt quyền actor, không cấp quyền quản lý định nghĩa role hoặc PLATFORM-only permission.
- Test Level: Unit (real application service, fake dependency ports).
- Test Type: Negative authorization / Security.
- Preconditions: NoRelationship luôn false; CUSTOM STAFF role TENANT owner; PLATFORM/COMPANY owners rejected. Fake actor authenticated, sở hữu iam.roles.read, iam.roles.manage, iam.role_permissions.manage và iam.accounts.manage nhưng không iam.role_assignments.manage; store đếm writes/events.
- Input Data: ` finance_01 `; reserved SYSTEM codes, blank, a-b; correct vs foreign owner UUID; unknown UNIT; requested unowned iam.role_assignments.manage, reserved iam.roles.manage/iam.role_permissions.manage and PLATFORM-only iam.accounts.manage.
- Execution Description: Normalize code → FINANCE_01; reject invalid/reserved codes; check own scope true/foreign và UNIT false; gọi ReplacePermissionsAsync unowned, two reserved definition permissions and PLATFORM-only branches với version0.
- Expected Result: Unowned → FORBIDDEN; reserved definition/PLATFORM-only → PERMISSION_NOT_ASSIGNABLE dù actor sở hữu; PermissionWrites=0, Events=0.
- Actual Result: Scope/code/delegation outcomes và zero-write assertions pass.
- Status: PASSED.
- Related Automated Test: U5 — SecurityPolicyTests.Custom_roles_reject_reserved_codes_cross_scope_and_unverified_inheritance; U6 — SecurityPolicyTests.Permission_delegation_rejects_unowned_and_platform_only_authority_before_writes.
- Notes: Một report case mapped hai automated tests. Runtime HTTP/DB isolation và stronger-role assignment thuộc A6/A7; date/tester <TBD>.

### UT-IAM-006 — Account security state / lockout / admin policy

- Test Case ID: UT-IAM-006.
- Function Code / Sheet Name: UT-IAM-006.
- Created By / Executed By / Tester / Test Date: <TBD>.
- Lines of code / Lack of test cases: N/A (representative grouping; no approved density norm).
- Defect ID: N/A.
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

## 11. OTHER TEST TEMPLATE DATA

### 11.1 Actual workbook contract and layout

`Report5_Test Report.xlsx` actual sheets: **Cover, Test Cases, Test Statistics, Feature 1, Feature 2**. Original Feature sheets are examples to clone/rename in populated copy, not actual IAM features. Cover/Statistics metadata and record changes are §1–2.

Test Cases is a **function index**, with columns at B8:F8: `No`, `Function Name`, `Sheet Name`, `Description`, `Pre-Condition`. It is not the detail case table. Project Name D3 / Project Code D4 currently contain `=#REF!`; populated copy must link Cover B4/B5. Environment description D5 uses §5.2.

Feature header: Feature B2, Test requirement B3, Number of TCs B4. Summary rows6/7/8=Round1/2/3, columns B–E=Passed/Failed/Pending/N/A. Detail headers A10:O10 exactly **Test Case ID, Test Case Description, Test Case Procedure, Expected Results, Pre-conditions, Round 1, Test date, Tester, Round 2, Test date, Tester, Round 3, Test date, Tester, Note**. In populated copy use **seven sheets** at §13, contiguous case rows12+ without function label rows included in ID range. Keep 8 formal non-Unit cases; bootstrap/DEV evidence belongs in AT-IAM-006, no ninth case.

Mapping for every case below: A=Test Case ID; B=Description plus Objective/Feature; C=Detailed Procedure; D=Expected Result; E=Preconditions plus role/permission/scope/MFA; F=Round1 `Passed`; G/H=`<TBD>`; I/J/K=Round2 `N/A`; L/M/N=Round3 `N/A`; O=Note including Actual Result, automated mapping, role/scope/MFA, endpoints, evidence basis and limitations. Data strings such as raw token/OTP are runtime-generated descriptions, never filled with real secret values.

### 11.2 Test Cases function index

| No | Function Name | Sheet Name | Description | Pre-Condition | Case ID |
| --- | --- | --- | --- | --- | --- |
| 1 | Account lifecycle | Account-Auth | Register/verify/reset/change/profile; safe contracts | New unique account; capturing sender; no implicit role | AT-IAM-001 |
| 2 | Authentication / refresh security | Account-Auth | Storage/rotation/reuse/session/device/operational security + D1 schema | Verified accounts; isolated PostgreSQL; controlled clock/keys | IT-IAM-001 |
| 3 | MFA | MFA | Optional/mandatory encryption and atomic replay/recovery | Verified normal/SA/AA accounts; generated TOTP/recovery | AT-IAM-002 |
| 4 | Tenant scoped authorization | Tenant Authorization | Exact tenant/delegation/live revoke | AA at Tenant A, MFA complete; staff; distinct Tenant B | AT-IAM-003 |
| 5 | Company scoped authorization | Company Authorization | Company SYSTEM authority, denied custom RBAC, live revoke | BO at Company A; Association role; distinct Company B | AT-IAM-004 |
| 6 | Staff invitation | Invitation | New/existing recipient, hash/atomic acceptance, resend/authority | SA/AA/authorized Association manager inviter; sender fake; unique recipients | AT-IAM-005 |
| 7 | Account administration | Account Administration | Suspend/reactivate/last-admin + secure bootstrap/DEV seeding | SA MFA; target account; focused clean fixture/seed config | AT-IAM-006 |
| 8 | Inbox / Outbox integration reliability | Integration Reliability | Producer integrity/rollback/idempotency/retry/stable identity | Trusted envelope contracts; controlled publisher; isolated DB | IT-IAM-002 |

### 11.3 Eight representative non-Unit cases

Round1=Passed based on fresh mapped automated evidence. No formal manual execution or human retest is invented.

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
  7. D9 tạo hai adaptive hashes cho cùng synthetic password có spaces: hai salted representations khác nhau, original verifies, trimmed/wrong password fails; algorithm Identity PBKDF2 V3. Generated opaque tokens khác nhau,43 base64url characters/32 random bytes,32-byte hashes đúng, raw không xuất qua ToString.
- Expected Result: Toàn lifecycle đúng; password/action secrets chỉ hash trong DB, không leak response/event/log; action single-use; change/reset invalidate authentication; profile bounds đúng.
- Actual Result: A1/A2/D2/D3/D4/D9 assertions matched expected; Passed.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: A1, A2, D2, D3, D4, D9 (§8 method inventory).
- Related Endpoint(s): POST /api/auth/register, /verify-email, /login, /forgot-password, /reset-password, /refresh, /logout; GET/PATCH /api/accounts/me; POST /api/accounts/me/change-password.
- Required Role: None for public lifecycle; authenticated own account for profile/change/logout.
- Required Permission: None beyond valid own account/session.
- Scope: Own account, no tenant/company default grant.
- MFA requirement: Test account không mandatory role và chưa bật MFA; password login TokenPair.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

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
  1. D1 migrates its isolated schema; exact17 tables, two applied migrations, no pending model change, 23 restrictive FKs/27 CHECK constraints and security indexes. D5 login; kiểm tra RS256/kid/sub/sid/sst/amr/iss/aud/expiry; session IP/idle/absolute; device identifier và refresh chỉ32-byte hash; không raw JWT/refresh trong serialized persisted entities/events/logs.
  2. Login sai năm lần; tạm khóa, không session; advance15 phút và đúng password clears failures. Non-active correct password trả state error, wrong password vẫn INVALID_CREDENTIALS. Helper revoke session/đổi stamp làm old JWT401.
  3. D6 refresh bình thường: cùng session, khác raw; parent consumed; successor.ParentTokenId đúng.
  4. Hai consumers cùng successor token: một winner/một INVALID_REFRESH_TOKEN; reuse marker, ba chain rows đều revoked, session revoked, winner token bị reject.
  5. A3 list own sessions/devices/pagination; không foreign rows; delete foreign404; revoke first device vô hiệu hai sibling sessions, device re-login DEVICE_REVOKED, second device vẫn dùng được.
  6. Logout-all invalidates mọi own session/refresh, foreign account vẫn200. A10 hỗ trợ safe401/400/404/429, correlation/trace/no secret echo và readiness503 khi thiếu dependency/schema trong test schema; live200.
- Expected Result: Schema17 tables/constraints/no drift; hash-only storage; auth gắn current session/stamp/account state; strict refresh reuse revokes family; IDOR rejected; logout-all không ảnh hưởng account khác; errors/readiness an toàn.
- Actual Result: D1/D5/D6/A3/A10 assertions matched expected; Passed.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: D1 (schema/constraints prerequisite), D5, D6, A3, A10 (§8).
- Related Endpoint(s): POST /api/auth/login, /refresh, /logout-all; GET /api/accounts/me, /sessions, /devices; DELETE /api/accounts/me/sessions/{id}, /devices/{id}; /health/ready, /health/live.
- Required Role: None; authenticated owner account for protected routes.
- Required Permission: Valid own account/session, no scope-management permission.
- Scope: Account/session/device ownership.
- MFA requirement: Normal non-MFA account; mandatory MFA covered AT-IAM-002.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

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
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: A4, A5, D10 (§8; A4 gọi AssertConcurrentOtpAndRecoveryConsumption).
- Related Endpoint(s): POST /api/auth/login, /mfa/verify, /mfa/recovery, /mfa/enroll/totp/setup, /mfa/enroll/totp/confirm; POST /api/accounts/me/mfa/totp/setup, /confirm; DELETE /api/accounts/me/mfa/totp; GET /api/accounts/me.
- Required Role: Own normal account; SYSTEM SUPER_ADMIN/ASSOCIATION_ADMIN for mandatory branches.
- Required Permission: Own MFA management; admin policy enforced by effective SYSTEM role.
- Scope: Own account/factor/challenge; SA/AA mandatory policy context, không kiểm tra business profile.
- MFA requirement: Optional khi không có mandatory role; SA/AA bắt buộc challenge/enrollment trước full auth.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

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
  6. SUPER_ADMIN through real scoped application service creates/reads/updates/deactivates/reactivates Tenant A and B roles; never PLATFORM-owned CUSTOM. AA foreign list403/read-edit404. Valid UNIT grant with relationship test adapter succeeds; foreign UNIT denied. D11 enforces one-role globally and PostgreSQL races.
  7. Logged-in CUSTOM manager with legacy iam.roles.manage/iam.role_permissions.manage mappings: create/PATCH/activate/deactivate/PUT permissions all403, effective definition permissions absent; role/version/mapping/Outbox unchanged. AA cannot delegate either permission (403 PERMISSION_NOT_ASSIGNABLE). Manager still grants/revokes/invites a weaker staff role; intended recipient accepts200. Foreign-Tenant invitation403.
- Expected Result: Exact Tenant isolation, actor delegation bounds, resource hiding, immediate revocation và version/pagination guards.
- Actual Result: A6 Association Fact, SUPER_ADMIN cross-Tenant/UNIT helpers and D11 invariant workflow pass.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: A6 — AuthorizationWorkflowTests.Association_role_workflow_enforces_delegation_live_revocation_and_idor; D11 one-active-role workflow; U5/U6 supporting policy evidence.
- Related Endpoint(s): /api/auth/register, /verify-email, /login, /mfa/enroll/totp/setup, /confirm; GET /api/permissions; POST/GET/PATCH /api/roles; PUT /api/roles/{id}/permissions; POST role activate/deactivate; POST /api/role-assignments và /{id}/revoke; GET /api/accounts/me/permissions.
- Required Role: SYSTEM SUPER_ADMIN across Tenants; ASSOCIATION_ADMIN tại A; CUSTOM staff/limited manager branches.
- Required Permission: iam.permissions.read, iam.roles.read/manage, iam.role_permissions.manage, iam.role_assignments.read/manage; quyền được delegate phải actor sở hữu.
- Scope: TENANT A owner/target; TENANT B foreign.
- MFA requirement: AA mandatory, completed before management; staff không có mandatory role.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

### AT-IAM-004 — Company SYSTEM authority boundary

- Feature: Company Authorization.
- Test Case ID: AT-IAM-004.
- Test Level: System / automated Acceptance with PostgreSQL.
- Test Type: Authorization / Security / Negative / Concurrency.
- Objective: BUSINESS_OWNER giữ SYSTEM authority tại COMPANY A nhưng không custom RBAC/staff; một account không có hai active roles.
- Description: A7 replaces the obsolete positive Company custom-role scenario; D11 covers global conflicts and lifecycle.
- Preconditions: Verified BO at Company A from trusted provisioning; distinct Company B; Association CUSTOM role and zero-role target; real DB and seeded catalog.
- Test Data: AuthorizationPass42!; COMPANY A/B, TENANT A; canonical BO/AA roles; CUSTOM Tenant role; source/event IDs, expiry and revoke history.
- Detailed Procedure:
  1. Trusted grant BUSINESS_OWNER @ COMPANY A; real login. me/permissions A includes BO and read permissions; B has no roles/permissions.
  2. BO create TENANT custom role403; COMPANY custom owner400; read-protected edit/deactivate/permission replacement404; staff assignment403; TENANT invitation403; COMPANY invitation400.
  3. Compare roles/mappings/assignments/invitations/outbox counts before/after denial: unchanged. Trusted revoke BO removes effective permission immediately.
  4. D11 BO→AA/different Company, CUSTOM→BO and AA→second Tenant reject ROLE_ALREADY_ASSIGNED; same trusted grant replay returns same ID. Revoke permits replacement; elapsed expiry persists EXPIRED before replacement.
  5. D11 two trusted grants race: one succeeds/one conflict. Two direct SQL-backed EF inserts race: one succeeds/one unique violation. Store maps the unique violation to409 ROLE_ALREADY_ASSIGNED, with no internal details.
- Expected Result: Company SYSTEM authority isolated; all custom-RBAC/staff operations denied with no partial effects; globally at most one ACTIVE row.
- Actual Result: A7/D11 assertions passed in current run §6.
- Final Status: Passed.
- Note: Automated evidence, no human UAT/sign-off. COMPANY remains a valid SYSTEM assignment scope; no Company Staff model/screens exist. Public SYSTEM grant remains unavailable.
- Related Automated Test: A7 — AuthorizationWorkflowTests.Business_owner_is_company_system_only_and_cannot_manage_association_staff; D11 — AuthorizationWorkflowTests.One_active_role_is_global_idempotent_expiry_aware_and_database_enforced_under_races; U4/U5 scope policies.
- Related Endpoint(s): POST /api/auth/login; GET /api/accounts/me/permissions; POST/PATCH /api/roles, role deactivate/permission replacement; POST /api/role-assignments; POST /api/access-invitations. SYSTEM grant/revoke via internal service only.
- Required Role: SYSTEM BUSINESS_OWNER; separate Association Admin owns the target CUSTOM role.
- Required Permission: BO only iam.permissions.read, iam.roles.read, iam.role_assignments.read at COMPANY; no staff-management permission.
- Scope: COMPANY A SYSTEM target; COMPANY B unauthorized; TENANT-owned CUSTOM role denied to BO.
- MFA requirement: BO follows optional policy; no weakening of mandatory SA/AA MFA.
- Round 1 Result: Passed (automated aggregate evidence §6).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

### AT-IAM-005 — Staff invitation

- Feature: Invitation.
- Test Case ID: AT-IAM-005.
- Test Level: System / automated Acceptance; concurrency/atomicity Integration.
- Test Type: Functional / Authorization / Concurrency / Negative.
- Objective: Invitation chỉ cấp CUSTOM role đúng recipient/scope; new/existing acceptance atomic và inviter authority còn hợp lệ.
- Description: AA HTTP onboarding hai branches và resend/stale authority; PostgreSQL existing-role conflict, two-invitation race, UNIT/negative-scope/cancel/expiry/rollback.
- Preconditions: Fixture chung; AA với MFA tại Tenant; CUSTOM STAFF với iam.roles.read; unique recipient emails; sender fake giữ raw token transient.
- Test Data: InvitationTestPass42!; new email, existing ACTIVE verified account, wrong actor/email override; regenerated token sau5 phút; injected consume exception.
- Detailed Procedure:
  1. AA login qua mandatory enrollment, create custom role/permission rồi invitation; inspect anonymous200 phản ánh AccountExists. Anonymous management401.
  2. New recipient accept/register201; override email400; account email đúng invitation. Existing recipient real login accept200 và repeat200 cùng assignment ID.
  3. Invited staff real login có quyền ở đúng tenant, foreign scope empty; staff/AA không đọc platform admin403; own invitation detail/list200.
  4. D7 wrong actor INVITATION_EMAIL_MISMATCH; hash32 bytes match raw, raw không DB row/event; existing credential/hash/version unchanged, một INVITATION-source assignment đúng scope, accepted timestamp/version.
  5. D7 helper hai concurrent registrations chỉ một winner/một account/grant; injected consumption failure rollback account+grant và invitation vẫn PENDING.
  6. AA resend làm old token inspect400/new200; revoke inviter assignment; acceptance403 INVITATION_NO_LONGER_AUTHORIZED, không tạo recipient account.
  7. D7 creates invitations for existing SA/AA/BO/CUSTOM recipients; real HTTP accept409 ROLE_ALREADY_ASSIGNED, no second assignment/event/consumption. Two different invitations for one zero-role account race: one accepted, one409/PENDING.
  8. D7 accepts new recipient at validated UNIT; foreign UNIT/Tenant role, SYSTEM role and COMPANY target rejected. Cancelled/expired token invalid. D1 enforces COMPANY invitation rejection physically.
- Expected Result: Recipient binding, exact scope, single grant/idempotent authenticated retry, hash-only token, atomic acceptance/rollback, stale token/inviter rejected.
- Actual Result: A8/D7 và called helpers pass.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: A8 — AdministrationWorkflowTests.Staff_invitation_http_onboarding_existing_accept_and_authority_revalidation; D7 — AdministrationWorkflowTests.Invitation_recipient_binding_single_grant_and_atomic_concurrency.
- Related Endpoint(s): POST /api/access-invitations, /inspect, /accept/register, /accept, /{id}/resend; GET /api/access-invitations và /{id}; role management, /api/auth/login/MFA enroll; GET /api/accounts/me/permissions.
- Required Role: AA/authorized Association manager/SA inviter đúng permission và scope; authenticated intended recipient for existing accept; new onboarding anonymous token-bound.
- Required Permission: iam.access_invitations.manage, iam.access_invitations.read, role management và delegated iam.roles.read theo workflow.
- Scope: TENANT/validated UNIT onboarding and resend; COMPANY, foreign Tenant/Unit and SYSTEM invitation rejected.
- MFA requirement: AA/SA mandatory completed; normal staff follows its own MFA policy.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

### AT-IAM-006 — Account administration

- Feature: Account Administration.
- Test Case ID: AT-IAM-006.
- Test Level: System / automated Acceptance; last-admin protection Integration.
- Test Type: Authorization / Security / Functional / Concurrency.
- Objective: MFA SA quản lý suspend/reactivate và invalidate auth; không thể loại bỏ last usable SA.
- Description: Representative HTTP admin flow, last-admin concurrency, secure first-run bootstrap and both Development admin/demo seeder isolation/idempotency; no exhaustive state matrix.
- Preconditions: Verified SA with mandatory MFA completed; ACTIVE BO target/password/session; D8 two-admin fixture; B/DEV clean isolated fixtures with catalog; DEV flag explicit opt-in and environment guards. Ordinary fixtures opt out.
- Test Data: InvitationTestPass42!; reason Security investigation/Review complete; response account versions; concurrent opposite SA suspend calls; B1 CSPRNG bootstrap inputs; DEV shared initial credential referenced only as Development demo (NEVER Production), replacement ChangedDevelopment42!, environment/flag matrix. No real secret value included.
- Detailed Procedure:
  1. Real SA MFA login và BO login; GET target detail capture version.
  2. POST suspend đúng version/reason200; old target JWT GET profile401, refresh401, correct-password login denied. DB sessions và refresh revoked, role/credential vẫn tồn tại.
  3. POST reactivate với new version200; target real login lại được; paged admin list pageSize1 có một item.
  4. D8 cho hai admins đồng thời suspend lẫn nhau: chỉ một success, còn một ACTIVE account.
  5. Trusted DOMAIN_EVENT revoke assignment của last remaining SA bị LAST_SUPER_ADMIN_PROTECTED; không xóa last usable authority.
  6. B1 first startup với operator config sinh runtime tạo một ACTIVE/verified BOOTSTRAP Account, state, PBKDF2-V3 hash và SYSTEM SUPER_ADMIN assignment PLATFORM/NULL/BOOTSTRAP. Restart/changed or removed inputs không reset credential/stamp/MFA/grant. Login bắt buộc enroll TOTP trước full token và admin API200.
  7. B2 disabled/invalid config không tạo account; email ordinary Account đã tồn tại fail closed, credential/profile không đổi; grant failure sau flush rollback account/state/credential/events. B3 hai startup với email khác chỉ một Created, một ExistingAdmin; MFA-less admin vẫn ngăn bootstrap mới, expired/revoked grants không tính usable.
  8. DEV1 explicit Development startup opt-in: verified ACTIVE demo account, adaptive hash-only credential, canonical9-char policy still rejects demo, SYSTEM PLATFORM/NULL BOOTSTRAP grant; restart preserves all metadata/events. Login200 MFA_ENROLLMENT_REQUIRED, challenge as admin401; generated TOTP setup/confirm→full token→admin200. Change password to ChangedDevelopment42! over HTTP; restart retains changed hash/stamp; new password login MFA_REQUIRED.
  9. DEV2 enabled=true in Production/Staging/Testing and disabled Development never seeds. Existing ordinary account and existing real BOOTSTRAP of same email never adopted/promoted, no credential change/grant/events.
  10. DEV-SEED-1 opts into DevelopmentData startup: six fixed IDs/emails/statuses, verified flags, real adaptive hashes; zero demo roles/grants or seed sessions/devices/tokens/MFA/events. Active login/profile200, admin403, foreign session404; pending/locked/suspended/deactivated login403 with current codes, wrong password401.
  11. DEV-SEED-2 checks Production/Staging/Testing/disabled no-op, concurrent runs returning0+6, shared admin unchanged, injected credential failure and case-insensitive ordinary/BOOTSTRAP collision rollback. Real HTTP password/profile changes plus runtime status, session/device/refresh/MFA survive restart; old password hash verification fails, changed password succeeds, repeated run0 preserves all snapshots.
- Expected Result: Admin permissions/MFA đúng; suspension invalidates current auth; reactivation permits new login; last-admin race/revoke denied. Demo seed chỉ tạo sáu hash-only account graphs, không privilege/transient artifacts; env/collision/failure fail closed và restart giữ runtime changes.
- Actual Result: A9/D8/B1–B3/DEV1/DEV2/DEV-SEED-1/DEV-SEED-2 assertions matched expected; Passed. Public shared admin remains unchanged; six public demo accounts were provisioned by actual Development startup. Actual-process password/profile change and restart ran only in an owned isolated schema, then that schema was removed; public initial passwords remain available.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: A9 — AdministrationWorkflowTests.Api_admin_state_change_revokes_old_jwt_refresh_and_enforces_login_status("suspend", "reactivate"); D8 — AdministrationWorkflowTests.Concurrent_admin_disables_and_trusted_revoke_cannot_remove_final_usable_super_admin; B1–B3, DEV1/DEV2, DEV-SEED-1/DEV-SEED-2 (§8); U7/U8 policy evidence.
- Related Endpoint(s): GET /api/admin/accounts và /{id}; POST /api/admin/accounts/{id}/suspend, /reactivate; /api/auth/login, /refresh, /mfa/enroll/totp/setup, /confirm; GET /api/accounts/me. Trusted revoke là internal ISystemRoleAssignmentService, không frontend endpoint.
- Required Role: SYSTEM SUPER_ADMIN; target BUSINESS_OWNER không có platform administration authority.
- Required Permission: iam.accounts.read và iam.accounts.manage trên PLATFORM.
- Scope: PLATFORM management; target account ownership vẫn được bảo toàn.
- MFA requirement: SUPER_ADMIN mandatory completed; MFA context/session required for platform administration.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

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
  2. Same ID altered payload/version/producer/type và authenticated producer untrusted → IamException; không thêm privileged grant. BO grant while AA active fails safely with no second assignment; trusted AA revoke frees slot; same failed BO event retries concurrently Processed+Duplicate, then exact Company revoke. Both historical assignments remain REVOKED, never two ACTIVE.
  3. M4 injected failure sau flushed business writes rollback role/session/stamp/Outbox; Inbox safe EVENT_PROCESSING_FAILED; retry succeeds.
  4. M1 disabled/unconfigured publisher không send/PublishedAt; failure → FAILED/retry1/safe PUBLISH_FAILED; immediate backoff no send; advance clock/recover → PUBLISHED + timestamp; occurredAt/eventId unchanged; next dispatch không republish. Exhaust retries2 không PublishedAt.
  5. Publisher accepted nhưng SQL transaction abort → row vẫn PENDING; resend nhận cùng eventId hai lần (at-least-once).
  6. M2 hai dispatchers SKIP LOCKED, batch2 xử lý năm rows theo2+2+1 và năm unique IDs.
- Expected Result: Inbox idempotent/integrity/trusted producer fail-closed; atomic side effects/retry; Outbox publish chỉ sau success, sanitized failures/backoff/bounded retries và stable identity khi commit failure.
- Actual Result: M1/M2/M3/M4 assertions matched expected; Passed.
- Final Status: Passed.
- Note: Automated aggregate result from §6, methods in §8; no human UAT sign-off. Official date/tester <TBD>; Round2/3 not performed. Role/permission/scope/MFA/endpoints and any external limitation are part of this case Note.
- Related Automated Test: M1, M2, M3, M4 (§8; M1 calls AssertCommitAbortRedeliversStableEventId).
- Related Endpoint(s): N/A — internal IIntegrationEventReceiver.ReceiveAsync / InboxReceiver và OutboxDispatcher.DispatchAsync, không frontend HTTP API.
- Required Role: Trusted authenticated service producer; internal dispatcher worker, không role frontend.
- Required Permission: Trusted event type/producer allowlist contract; không nhận tùy ý role/permission từ client.
- Scope: TENANT/COMPANY IDs exact theo fixed contract; local Inbox/Outbox.
- MFA requirement: N/A cho service transport; AA grant đổi auth state và bắt buộc MFA ở login sau đó.
- Round 1 Result: Passed (automated aggregate evidence §6; not a new manual execution).
- Round 1 Date: <TBD>.
- Round 1 Tester: <TBD>.
- Round 2 Result / Date / Tester: N/A / N/A / N/A (not performed).
- Round 3 Result / Date / Tester: N/A / N/A / N/A (not performed).

### 11.4 Forgot / reset delivery boundary for AT-IAM-001

POST `/api/auth/forgot-password` returns generic202. IAM AccountLifecycleService normalizes email, checks eligible ACTIVE/LOCKED verified account and1-minute cooldown, invalidates older reset-purpose tokens, generates32 CSPRNG bytes (base64url raw token), stores only SHA-256 hash in AccountActionToken with purpose PASSWORD_RESET, expiry30 minutes. PasswordResetRequested Outbox contains account/event/time/version metadata, no raw token/reset URL. Commit occurs before `IAccountActionMessageSender.SendAsync(email, displayName, purpose, rawToken, ct)` receives raw token in memory.

Current runtime registration uses `UnconfiguredAccountActionMessageSender` (TryAddSingleton): sanitized warning, no send/capture. CapturingSender is test-only transient memory, not Swagger debug delivery. Post-commit delivery exception is sanitized/swallowed; raw token is not queued/persisted for retry. After a legitimate adapter exists, request again after cooldown instead of recovering raw token from DB.

Reset checks canonical password policy and token hash/purpose/expiry/invalidation/single-use; atomic consume + adaptive credential replacement/version + stamp rotation + invalidate reset tokens/revoke sessions/refresh occur transactionally. Notification never owns credential-reset authority. D4/A1 verify IAM flow with sender double, not real email.

**Current runtime: SMTP / Notification delivery NOT CONFIGURED / NOT VERIFIED.** Notification chưa triển khai delivery/configuration flow. Kiến trúc tương lai: SUPER_ADMIN cấu hình Platform SMTP operational values lúc runtime; Notification lưu mutable email configuration và có thể lưu SMTP credential được mã hóa at rest trong notification_db. Encryption/master key luôn nằm ngoài database và source code. Notification sở hữu email template/provider/delivery. IAM tiếp tục sở hữu action-token purpose/expiry/single-use/invalidation và credential-reset authority; không chuyển quyền reset credential cho Notification. Đây là kiến trúc dự kiến, không phải tính năng đã triển khai/kiểm chứng. Future provider/templates/attempts/retries/delivery state remain Notification-owned. Current scaffold has no implemented SMTP configuration/delivery flow, no IAM delivery adapter and no frontend reset URL configuration. No email/message was sent by this audit.

## 12. TEST STATISTICS TEMPLATE DATA

### 12.1 Populations

| Population | Total | Passed | Failed | Untested / Pending | Skipped / N/A | Meaning |
| --- | --- | --- | --- | --- | --- | --- |
| AUTOMATED SUITE | 40 | 40 | 0 | 0 | 0 | Discovered tests; §6 only |
| Unit formal representative | 6 | 6 | 0 | 0 | 0 | Unit workbook Statistics only |
| Other formal representative | 8 | 8 | 0 | 0 | 0 | Other workbook Test Statistics only |
| Combined formal source | 14 | 14 | 0 | 0 | 0 | Word overview; do not put14 in Other workbook or40 in formal stats |

### 12.2 Unit Statistics exact fields

`No`, `Function code`, `Passed`, `Failed`, `Untested`, `N`, `A`, `B`, `Total Test Cases` (A11:I11). One row per function group; type is a single representative primary type from §10.2, not multiple counts for mixed assertions.

| No | Function code | Passed | Failed | Untested | N | A | B | Total Test Cases |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | UT-IAM-001 | 1 | 0 | 0 | 0 | 0 | 1 | 1 |
| 2 | UT-IAM-002 | 1 | 0 | 0 | 0 | 1 | 0 | 1 |
| 3 | UT-IAM-003 | 1 | 0 | 0 | 0 | 0 | 1 | 1 |
| 4 | UT-IAM-004 | 1 | 0 | 0 | 1 | 0 | 0 | 1 |
| 5 | UT-IAM-005 | 1 | 0 | 0 | 0 | 1 | 0 | 1 |
| 6 | UT-IAM-006 | 1 | 0 | 0 | 0 | 1 | 0 | 1 |
|  | Sub total | 6 | 0 | 0 | 1 | 3 | 2 | 6 |

Unit `Test coverage`=(Passed+Failed)/Total×100=100%; `Test successful coverage`=Passed/Total×100=100%; Normal case=N/Total×100=16.6667%, Abnormal case=50%, Boundary case=33.3333%. These are execution/pass/type percentages of6 formal cases, not line/code coverage or customer KLOC compliance. Creator/Reviewer/Issue Date/Document Code from §1; Notes=IAM Unit representative only.

### 12.3 Other Test Statistics exact fields

Columns: `No`, `Module code`, `Passed`, `Failed`, `Pending`, `N/A`, `Number of test cases` (B10:H10). Module code uses Feature sheet B2 name. Seven rows and totals are §13. Round1 total8 Passed/0 Failed/0 Pending/0 N/A. Round2 and Round3 each0 Passed/0 Failed/0 Pending/8 N/A because **not performed**, not skipped automated tests. Main statistics link Round1 evidence; do not overwrite with an N/A retest round.

`Test coverage`=(Passed+Failed)×100/(Total−N/A)=100%; `Test successful coverage`=Passed×100/(Total−N/A)=100%. Both summarize the8 formal Other cases, not test-code coverage. A round with all8 N/A has zero denominator: show N/A, not100% or divide-by-zero. Round1 evidence does not count as signed UAT.

### 12.4 Actual template formulas and populated-copy repairs

Unit template: Cover B6=`B5&"_"&"XXX"&"_"&"vx.x"`; Function C2/L2 link Functions code/name; L4=`IF(Functions!E6<>"N/A",SUM(C4*Functions!E6/1000,-O7),"N/A")`; A7=`COUNTIF(F40:HQ40,"P")`; C7=`COUNTIF(F40:HQ40,"F")`; F7=`O7-A7-C7`; L7/M7/N7=`COUNTIF(E39:HQ39,"N"/"A"/"B")`; O7=`COUNTA(E9:HT9)`. Statistics link function counts, Sub total sums each column, and D19–D23 calculate execution/pass/type percentages. Example result rows are shifted and must remain non-report example.

Other template: Cover B6=`B5&"_"&"XXX"&"_"&"vx.x"`; Test Cases D3/D4=`#REF!` (existing broken references); Statistics C5=`C4&"_"&"Test Report"&"_"&"vx.x"`; original summary links only2 Feature sheets, totals D14:H14=`SUM(D9:D13)` etc. Feature1 B4=`COUNTA(A12:A1000)`, Feature2 B4=`COUNTA(A12:A998)`; sample function headings inside those ranges would incorrectly inflate TC count. Round1/2/3 original summary formulas **all use column F**, so round2/3 would repeat round1. Feature1 COUNTIF range F10:F998, Feature2 F10:F996.

When generating populated **copies** (originals unchanged): fix metadata placeholders/links, remove sample IDs/headings from counted areas, add6 Unit function-group sheets and7 Other feature sheets, update summary links/ranges. Unit one-case sheet uses F9=ID, F39=type, F40=P; summarize only populated case columns. Other feature use contiguous case-only rows12…last, B4=COUNTA(A12:A[last]); B6:E6=COUNTIF(F12:F[last],B5/E5 labels), B7:E7 use I12:I[last], B8:E8 use L12:L[last]. Statistics sum all7 feature rows exactly once, copy percentages below them with zero-denominator N/A. Preserve formulas in output, not hardcoded sample cached totals. No template was fixed/modified in this task.

## 13. FEATURE SUMMARY TEMPLATE DATA

These are the seven target feature sheets in populated Other workbook. Column `Test requirement` fills B3; Number of TCs and Round1 B–E use counts below. Round2/3 each have N/A=Number of TCs and all other counts0. Two Account/Auth cases share one sheet; feature totals count8 Other cases.

| No | Sheet Name | Feature / Module code (B2) | Case IDs | Test requirement (B3) / description | Precondition | Number of TCs | Passed | Failed | Pending | N/A |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | Account-Auth | Account/Auth | AT-IAM-001; IT-IAM-001 | Lifecycle, reset/auth storage, sessions/refresh, schema and safe errors | Account fixture + capturing sender + ephemeral keys | 2 | 2 | 0 | 0 | 0 |
| 2 | MFA | MFA | AT-IAM-002 | Optional/mandatory MFA, encrypted seed/hash recovery, replay/atomic challenge | Generated ephemeral MFA material + controlled clock | 1 | 1 | 0 | 0 | 0 |
| 3 | Tenant Authorization | Tenant Authorization | AT-IAM-003 | Exact TENANT, bounded delegation and live revoke | AA MFA complete at Tenant A + staff + Tenant B | 1 | 1 | 0 | 0 | 0 |
| 4 | Company Authorization | Company Authorization | AT-IAM-004 | Exact COMPANY SYSTEM authority, no custom RBAC, live revoke | BO at Company A + Association role + Company B | 1 | 1 | 0 | 0 | 0 |
| 5 | Invitation | Invitation | AT-IAM-005 | Recipient binding, new/existing atomic acceptance, stale authority/resend | Authorized SA/AA/Association manager inviter + custom role + sender double | 1 | 1 | 0 | 0 | 0 |
| 6 | Account Administration | Account Administration | AT-IAM-006 | State invalidation/last admin + bootstrap/DEV isolation/idempotency | SA MFA + target; clean focused fixtures and startup options | 1 | 1 | 0 | 0 | 0 |
| 7 | Integration Reliability | Integration Reliability | IT-IAM-002 | Inbox trusted scope/idempotency/rollback; Outbox retry and stable identity | Real DB + trusted envelope + controlled publisher | 1 | 1 | 0 | 0 | 0 |
|  | Total |  |  |  |  | 8 | 8 | 0 | 0 | 0 |

## 14. Test Reports / analysis

Fresh technical execution confirms the suite result at §6 and all mapped assertions passed. The14 formal cases aggregate6 Unit and8 Other scenarios without expanding every assertion into a spreadsheet case. All40 discovered tests are traceable at §8, including the separate Association/Company Facts and global-role invariant and secure/Development bootstrap/demo data evidence.

High-risk coverage verifies hash-only credentials/action/refresh/invitation/recovery representations, encrypted TOTP, challenge restrictions, atomic single-use/reuse handling, server-side state/stamp revocation, tenant/company isolation, delegation bounds, invitation authority and last usable admin protection, producer integrity and Outbox no false publish. Verification is limited to the exercised branches; for example D10 executes roundtrip/tag/wrong-account/wrong-key and selected TOTP windows, not every dormant mutation branch in helper code.

Database verification uses real iam_db/iam_user, non-superuser,17 public business tables; D1 checks two applied migrations, upgrade/rollback, conflict guard, partial uniqueness and Association constraints. EF reports no model changes. New migration aligns RBAC only; no controller/DTO/password/MFA/session/port change. Existing DevelopmentSuperAdmin source and user's pending edits were preserved. All eight safe README inspection queries were verified against PostgreSQL physical names.

Environment failures are distinct from product defects: previous Development runs before PostgreSQL readiness had transport/startup failures (including server recovery startup); they were not counted as Passed or ignored. The previous verified-tests and this fresh ready-DB run passed; no code was weakened to mask availability problems. A10 deliberately simulates unconfigured transport/damaged fixture schema and verifies503 readiness while live stays200: those expected negative results are passing product assertions, not public schema damage or a discovered production defect. No defect IDs were fabricated.

Development admin audit facts are integrated at §9/AT-IAM-006; forgot/reset architecture and delivery ownership at §11.4/environment. Local seeding does not prove production seeding safety for reused Development DB, and generated test TOTP completion does not mean local public MFA was enrolled. No real reset email, SMTP/Gmail provider, production broker or authoritative external UNIT adapter is claimed verified. Runtime Platform SMTP administration and encrypted notification_db credential storage remain future architecture. Human UAT remains unsigned.

Conclusion for Report5: the master supplies all technical fields, case data, result semantics/statistics, method mappings and limitations needed to populate the3 official templates. Unknown official metadata stays `<TBD>`; N/A fields mean not applicable/not performed, never an invented success. The source is complete for document generation with these placeholders. This is not a production sign-off for external delivery/integration.

Secret-safety audit: no DB/Gmail/SMTP password, private RSA/AES bytes, raw JWT/refresh/reset/verification/invitation token, TOTP seed, recovery code or adaptive hash value was added to this source/other changed docs. Generated probes/TRX remain ignored; confidential settings stay outside Git. No messages/emails sent, no stage/commit/push performed. Future encrypted SMTP credential persistence belongs only to Notification; its master key stays external.

## 15. Known limitations / BLOCKED items

| Item | Status | Report treatment / dependency |
| --- | --- | --- |
| SMTP/Gmail / Notification provider | BLOCKED — NOT CONFIGURED | Runtime sender unconfigured; Notification still scaffold; provider/templates/retry/delivery state future integration |
| Real forgot/reset/verification/invitation email delivery | BLOCKED — NOT VERIFIED | Tests use memory double; legitimate adapter and safe delivery channel needed for manual flow; generic202 does not prove delivery |
| Frontend password-reset URL | BLOCKED — no configuration | Needs agreed FE route; do not invent URL/SMTP keys |
| Production broker / authenticated remote transport | NOT VERIFIED | Local Inbox/Outbox + controlled publisher assertions only; integration owner configure/test production boundary |
| Authoritative UNIT→TENANT relationship | BLOCKED — unavailable | Default fail closed; mocked relationship in tests is not authoritative external proof |
| Delivery-dependent Swagger positive flows | BLOCKED | Use actual legitimate delivered token when adapter exists; no debug raw token endpoint or DB bypass |
| Human UAT / reviewer sign-off | <TBD> — not signed | Automated business acceptance criteria pass; official tester/date/approval not supplied |
| Production-scale load / DR / other service E2E | OUT OF SCOPE | No performance/availability/whole-BizConnect certification |
| Official report metadata / milestones / density norm | <TBD> or N/A per §§1–5/10 | No invented creator/reviewer/date/project code/version; no approved KLOC norm, density N/A |

## 16. Template Coverage Matrix

COMPLETE = source supplied and verified. TBD = field explicitly represented by `<TBD>` because official information is unknown. N/A = not applicable/unperformed/example-only. Template default text/results are examples, not IAM evidence. Grouped rows below list every member field; no blank field is silently omitted.

### 16.1 Word coverage

| Template | Section/sheet | Required field | Source section | Status |
| --- | --- | --- | --- | --- |
| DOCX | Cover | Report title | §1 | COMPLETE |
| DOCX | Cover | Project name | §1 | COMPLETE |
| DOCX | Cover | Location | §1 | TBD |
| DOCX | Cover | Official date | §1 | TBD |
| DOCX | I. Record of Changes | Date | §2 | TBD |
| DOCX | I. Record of Changes | In charge | §2 | TBD |
| DOCX | I. Record of Changes | A* / M, D | §2 | COMPLETE |
| DOCX | I. Record of Changes | Change Description | §2 | COMPLETE |
| DOCX | I. Record of Changes | A/M/D legend | §2 | COMPLETE |
| DOCX | II.1 Scope of Testing | Features/functions in scope | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | NFR/security in scope | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | Out of scope | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | Levels and in-charge | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | Inputs/time | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | Focus/acceptance criteria | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.1 Scope of Testing | Constraints/assumptions | §3; unknown names/schedule explicit TBD | COMPLETE |
| DOCX | II.2.1 Testing Types | Type | §4.1 | COMPLETE |
| DOCX | II.2.1 Testing Types | Objective | §4.1 | COMPLETE |
| DOCX | II.2.1 Testing Types | Technique | §4.1 | COMPLETE |
| DOCX | II.2.1 Testing Types | Completion criteria | §4.1 | COMPLETE |
| DOCX | II.2.2 Test Levels | Type of Tests | §4.2 | COMPLETE |
| DOCX | II.2.2 Test Levels | Unit | §4.2 | COMPLETE |
| DOCX | II.2.2 Test Levels | Integration | §4.2 | COMPLETE |
| DOCX | II.2.2 Test Levels | System | §4.2 | COMPLETE |
| DOCX | II.2.2 Test Levels | Acceptance | §4.2 | COMPLETE |
| DOCX | II.2.3 Supporting Tools | Purpose | §4.3 | COMPLETE |
| DOCX | II.2.3 Supporting Tools | Tool | §4.3 | COMPLETE |
| DOCX | II.2.3 Supporting Tools | Vendor/In-house | §4.3 | COMPLETE |
| DOCX | II.2.3 Supporting Tools | Version | §4.3 | COMPLETE |
| DOCX | II.3.1 Human Resources | Worker/Doer | §5.1 | TBD |
| DOCX | II.3.1 Human Resources | Role | §5.1 | COMPLETE |
| DOCX | II.3.1 Human Resources | Specific Responsibilities/Comments | §5.1 | COMPLETE |
| DOCX | II.3.2 Test Environment | Purpose | §5.2 (unprovided tool/browser exact versions marked TBD) | COMPLETE |
| DOCX | II.3.2 Test Environment | Tool | §5.2 (unprovided tool/browser exact versions marked TBD) | COMPLETE |
| DOCX | II.3.2 Test Environment | Provider | §5.2 (unprovided tool/browser exact versions marked TBD) | COMPLETE |
| DOCX | II.3.2 Test Environment | Version | §5.2 (unprovided tool/browser exact versions marked TBD) | COMPLETE |
| DOCX | II.3.3 Test Milestones | Milestone Task | §5.3 | COMPLETE |
| DOCX | II.3.3 Test Milestones | Start Date | §5.3 | TBD |
| DOCX | II.3.3 Test Milestones | End Date | §5.3 | TBD |
| DOCX | II.4 Test Cases | Unit Test Cases | §10; §11 | COMPLETE |
| DOCX | II.4 Test Cases | Other Test Cases (IT, ST, AT) | §10; §11 | COMPLETE |
| DOCX | II.5 Test Reports | Test result | §6; §12–15 | COMPLETE |
| DOCX | II.5 Test Reports | Statistics | §6; §12–15 | COMPLETE |
| DOCX | II.5 Test Reports | Relevant analysis | §6; §12–15 | COMPLETE |
| DOCX | II.5 Test Reports | Limitations / conclusion | §6; §12–15 | COMPLETE |

### 16.2 Unit workbook coverage

| Template | Section/sheet | Required field | Source section | Status |
| --- | --- | --- | --- | --- |
| XLS | Guideline | Overview/function-sheet policy | §10.1 | COMPLETE |
| XLS | Guideline | Condition/input/confirmation semantics | §10.1 | COMPLETE |
| XLS | Guideline | P/F; N/A/B meanings | §10.1 | COMPLETE |
| XLS | Guideline | Sample date/month/year examples | §10.1 — examples only | N/A |
| XLS | Cover | Project Name | §1; §12.2 | COMPLETE |
| XLS | Cover | Document title | §1; §12.2 | COMPLETE |
| XLS | Cover | Project Code | §1 | TBD |
| XLS | Cover | Creator | §1 | TBD |
| XLS | Cover | Document Code | §1 | TBD |
| XLS | Cover | Issue Date | §1 | TBD |
| XLS | Statistics | Project Name | §1; §12.2 | COMPLETE |
| XLS | Statistics | Notes | §1; §12.2 | COMPLETE |
| XLS | Statistics | Project Code | §1 | TBD |
| XLS | Statistics | Creator | §1 | TBD |
| XLS | Statistics | Document Code | §1 | TBD |
| XLS | Statistics | Issue Date | §1 | TBD |
| XLS | Cover | Version | §1 | TBD |
| XLS | Cover Record of change | Effective Date | §2 | TBD |
| XLS | Cover Record of change | Version | §2 | TBD |
| XLS | Cover Record of change | Change Item | §2 | COMPLETE |
| XLS | Cover Record of change | *A,D,M | §2 | COMPLETE |
| XLS | Cover Record of change | Change description | §2 | COMPLETE |
| XLS | Cover Record of change | Reference | §2 | COMPLETE |
| XLS | Statistics | Reviewer/Approver | §1 | TBD |
| XLS | Functions | Project Name | §1; §5.2; §10.1 | COMPLETE |
| XLS | Functions | Test Environment Setup Description | §1; §5.2; §10.1 | COMPLETE |
| XLS | Functions | Project Code | §1 | TBD |
| XLS | Functions | Normal number of Test cases/KLOC | §10.1 — approved density norm unavailable | N/A |
| XLS | Functions | No | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Requirement Name | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Class Name | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Function Name | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Function Code(Optional) | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Sheet Name | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Description | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Functions | Pre-Condition | §10.1 mapping + six cases §10.3 | COMPLETE |
| XLS | Function sheets | Function Code | §10.1–10.3 | COMPLETE |
| XLS | Function sheets | Function Name | §10.1–10.3 | COMPLETE |
| XLS | Function sheets | Test requirement | §10.1–10.3 | COMPLETE |
| XLS | Function sheets | Created By | §10.1–10.3 | TBD |
| XLS | Function sheets | Executed By | §10.1–10.3 | TBD |
| XLS | Function sheets | Executed Date | §10.1–10.3 | TBD |
| XLS | Function sheets | Lines of code | §10.1 composite representation / density N/A | N/A |
| XLS | Function sheets | Lack of test cases | §10.1 composite representation / density N/A | N/A |
| XLS | Function sheets | Passed | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Failed | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Untested | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | N/A/B (Normal/Abnormal/Boundary) | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Total Test Cases | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | TC ID row9 | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Condition → Precondition | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Condition → Values of inputs | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Confirm → Return | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Confirm → Exception | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Confirm → Log message | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Result → Type(N/A/B) | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Result → Passed/Failed | §10.1–10.3; §12.2 (pure logs N/A) | COMPLETE |
| XLS | Function sheets | Defect ID | §10.2 — no recorded product defect | N/A |
| XLS | Statistics | No | §12.2 | COMPLETE |
| XLS | Statistics | Function code | §12.2 | COMPLETE |
| XLS | Statistics | Passed | §12.2 | COMPLETE |
| XLS | Statistics | Failed | §12.2 | COMPLETE |
| XLS | Statistics | Untested | §12.2 | COMPLETE |
| XLS | Statistics | N | §12.2 | COMPLETE |
| XLS | Statistics | A | §12.2 | COMPLETE |
| XLS | Statistics | B | §12.2 | COMPLETE |
| XLS | Statistics | Total Test Cases | §12.2 | COMPLETE |
| XLS | Statistics | Sub total | §12.2 | COMPLETE |
| XLS | Statistics | Test coverage | §12.2 | COMPLETE |
| XLS | Statistics | Test successful coverage | §12.2 | COMPLETE |
| XLS | Statistics | Normal case | §12.2 | COMPLETE |
| XLS | Statistics | Abnormal case | §12.2 | COMPLETE |
| XLS | Statistics | Boundary case | §12.2 | COMPLETE |
| XLS | Example | Example conditions/confirmation/results/IDs/dates | §10.1 — instructional only, exclude from IAM statistics | N/A |
| XLS | All sheets | Merged cells | §16.4; §12.4 | COMPLETE |
| XLS | All sheets | Formula references/ranges/counts/density/coverage | §16.4; §12.4 | COMPLETE |

### 16.3 Other workbook coverage

| Template | Section/sheet | Required field | Source section | Status |
| --- | --- | --- | --- | --- |
| XLSX | Cover | Project Name | §1; §12.3 | COMPLETE |
| XLSX | Cover | Document title | §1; §12.3 | COMPLETE |
| XLSX | Cover | Project Code | §1 | TBD |
| XLSX | Cover | Creator | §1 | TBD |
| XLSX | Cover | Document Code | §1 | TBD |
| XLSX | Cover | Issue Date | §1 | TBD |
| XLSX | Test Statistics | Project Name | §1; §12.3 | COMPLETE |
| XLSX | Test Statistics | Notes | §1; §12.3 | COMPLETE |
| XLSX | Test Statistics | Project Code | §1 | TBD |
| XLSX | Test Statistics | Creator | §1 | TBD |
| XLSX | Test Statistics | Document Code | §1 | TBD |
| XLSX | Test Statistics | Issue Date | §1 | TBD |
| XLSX | Cover | Version | §1 | TBD |
| XLSX | Cover Record of change | Effective Date | §2 | TBD |
| XLSX | Cover Record of change | Version | §2 | TBD |
| XLSX | Cover Record of change | Change Item | §2 | COMPLETE |
| XLSX | Cover Record of change | *A,D,M | §2 | COMPLETE |
| XLSX | Cover Record of change | Change description | §2 | COMPLETE |
| XLSX | Cover Record of change | Reference | §2 | COMPLETE |
| XLSX | Test Statistics | Reviewer/Approver | §1 | TBD |
| XLSX | Test Cases | Project Name | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Test Environment Setup Description | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | No | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Function Name | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Sheet Name | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Description | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Pre-Condition | §1; §5.2; §11.2 | COMPLETE |
| XLSX | Test Cases | Project Code | §1 | TBD |
| XLSX | Feature 1 / Feature 2 clones | Feature | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Test requirement | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Number of TCs | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Testing Round | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Passed | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Failed | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Pending | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | N/A | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature 1 / Feature 2 clones | Round1/2/3 summary counts | §11.1; §12.3; §13 | COMPLETE |
| XLSX | Feature detail A–O | Test Case ID | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Test Case Description | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Test Case Procedure | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Expected Results | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Pre-conditions | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Round 1 | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail A–O | Note | §11.1/11.3 mapping; Note includes actual/status/tests/roles/permissions/scope/MFA/endpoints | COMPLETE |
| XLSX | Feature detail G/H | Round 1 Test date | §11.3 | TBD |
| XLSX | Feature detail G/H | Round 1 Tester | §11.3 | TBD |
| XLSX | Feature detail I–N | Round 2 | §11.3 — not performed | N/A |
| XLSX | Feature detail I–N | Round 2 Test date | §11.3 — not performed | N/A |
| XLSX | Feature detail I–N | Round 2 Tester | §11.3 — not performed | N/A |
| XLSX | Feature detail I–N | Round 3 | §11.3 — not performed | N/A |
| XLSX | Feature detail I–N | Round 3 Test date | §11.3 — not performed | N/A |
| XLSX | Feature detail I–N | Round 3 Tester | §11.3 — not performed | N/A |
| XLSX | Test Statistics | No | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Module code | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Passed | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Failed | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Pending | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | N/A | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Number of test cases | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Sub total | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Test coverage | §12.3; §13 | COMPLETE |
| XLSX | Test Statistics | Test successful coverage | §12.3; §13 | COMPLETE |
| XLSX | All sheets | Merged cells | §16.4; §12.4 — fix populated copies only | COMPLETE |
| XLSX | All sheets | Broken #REF! metadata links | §16.4; §12.4 — fix populated copies only | COMPLETE |
| XLSX | All sheets | Round formula columns | §16.4; §12.4 — fix populated copies only | COMPLETE |
| XLSX | All sheets | Case count / subtotal / coverage formulas | §16.4; §12.4 — fix populated copies only | COMPLETE |

### 16.4 Read-only template fingerprints and merges

Exact SHA-256 values and actual merge ranges below allow identifying the same official files later. XLS ranges use Excel A1 syntax; these are layout facts, not additional test cases.

- `Report5_Test Documentation.docx` SHA-256: `4ff653d4794fd23b905e9c85f26e33adf2ea6851cb15a1be3fa7f9270e4a2dfc`.

- `Report5_Test Report.xlsx` SHA-256: `de84dd6f064abe4c2b0e20f20b493e0c196eefb5414948a3f023ff91a353f4d1`.

- `Report5_Unit Test.xls` SHA-256: `54924d33ab35f957979c6b62cc423a9afd3653db117d6bc5a3ee81f06b9f537d`.

| Template | Sheet | Actual merged ranges |
| --- | --- | --- |
| Report5_Test Report.xlsx | Cover | B2:F2, B6:D6, B5:D5, B4:D4 |
| Report5_Test Report.xlsx | Test Cases | D5:F5, B3:C3, B5:C5, D4:F4, D3:F3, B4:C4 |
| Report5_Test Report.xlsx | Test Statistics | E4:F4, C6:H6, B1:H1, C5:D5, E5:F5, C3:D3, E3:F3, C4:D4 |
| Report5_Test Report.xlsx | Feature 1 | B3:E3, B2:E2, B4:E4 |
| Report5_Test Report.xlsx | Feature 2 | B3:E3, B2:E2, B4:E4 |
| Report5_Unit Test.xls | Guideline | None |
| Report5_Unit Test.xls | Cover | B2:F2, B4:D4, B5:D5, B6:D6 |
| Report5_Unit Test.xls | Functions | A7:D7, A4:D4, A5:D5, E4:H4, E5:H5, E7:H7, A6:D6 |
| Report5_Unit Test.xls | Statistics | A2:I2, B4:C4, D4:E4, B5:C5, D5:E5, F4:I4, F5:I5, F6:I6, B6:C6, D6:E6, B7:I7 |
| Report5_Unit Test.xls | Function 1 | A2:B2, C2:E2, F2:K2, B40:D40, F7:K7, C7:E7, A7:B7, A3:B3, A4:B4, C4:D4, B41:D41, B42:D42, B39:D39, C3:E3, D19:E19, A6:B6, A5:B5, C5:T5, L6:N6, O7:T7, O6:T6, L2:T2, L3:N3, C6:E6, F3:K3, L4:T4, F6:K6, F4:K4 |
| Report5_Unit Test.xls | Function 2 | A2:B2, O7:T7, F2:K2, L2:T2, C2:D2, O6:T6, L3:N3, C6:E6, F3:K3, L4:T4, F6:K6, F4:K4, L6:N6, F7:K7, C7:E7, B40:D40, A5:B5, C5:T5, B41:D41, A7:B7, B42:D42, B39:D39, C3:E3, A3:B3, A4:B4, C4:D4, D19:E19, A6:B6 |
| Report5_Unit Test.xls | Function3 | L2:T2, C2:D2, F6:K6, F4:K4, O6:T6, L3:N3, L4:T4, C4:D4, A2:B2, F2:K2, B40:D40, B41:D41, C7:E7, A7:B7, C6:E6, F3:K3, A3:B3, A4:B4, B42:D42, B39:D39, C3:E3, D19:E19, A6:B6, A5:B5, C5:T5, L6:N6, O7:T7, F7:K7 |
| Report5_Unit Test.xls | Example | A2:B2, C2:E2, F2:K2, L2:T2, A3:B3, C3:E3, F3:K3, L3:N3, A4:B4, C4:D4, F4:K4, L4:T4, A5:B5, C5:T5, F6:K6, L6:N6, O6:T6, A7:B7, C7:E7, F7:K7, O7:T7, B48:D48, D20:E20, B45:D45, B46:D46, B47:D47, A6:B6, C6:E6 |

### 16.5 Generation readiness and consistency

Arithmetic: 8+15+13+4=40; IntegrationTests15+13+4=32; Unit formal6 + Other formal8=14; feature summary2+1+1+1+1+1+1=8. Unit types1N+3A+2B=6. Passed+Failed+Skipped equals discovered; formal round1 Passed+Failed+Pending+N/A equals its own population. Round2/3 are unperformed N/A and not counted as automated skips.

All40 discovered tests have one inventory row/report mapping; all14 formal cases link real tests. Original templates unchanged. The former separate Development/reset audit has no remaining exclusive report facts; reference now points here, evidence remains ignored. Unknown official names/dates/approval/code/version/schedule/location/tool versions are explicitly `<TBD>`. No source-code inspection is required to fill technical values, procedures, roles, MFA, rounds, statistics or limitations. Future generators must repair the **populated copy** formulas identified in §12.4 and preserve the original official templates.

IAM REPORT 5 MASTER SOURCE: COMPLETE

## Final role-definition authorization alignment audit (02-10-2026)

Before this audit, CUSTOM role management mappings could authorize definition writes. Current policy reserves them to SYSTEM SA/AA with live scope/MFA; legacy CUSTOM paths are suppressed, and definition permissions cannot be delegated via PUT/grant/invitation. Persisted catalog metadata and canonical seeder mappings stay unchanged (SA11/AA8/BO3); scoped custom-delegation TENANT catalog contains6 permissions. No model or migration change; one-active-role migration unchanged, 17 business tables preserved.

Chỉ SYSTEM SUPER_ADMIN (mọi Tenant) và ASSOCIATION_ADMIN (Tenant của mình) được tạo/sửa/activate/deactivate CUSTOM role và PUT RolePermission. Association CUSTOM staff luôn bị từ chối các thao tác này, kể cả role cũ chứa iam.roles.manage/iam.role_permissions.manage. Hai permission này không được delegate vào CUSTOM role; PUT/grant/invitation chứa chúng trả403 PERMISSION_NOT_ASSIGNABLE. Authorized Association manager vẫn được quản lý staff assignment/invitation đúng TENANT/UNIT nếu có đủ scoped permissions và mọi quyền cần delegate; BUSINESS_OWNER không có quyền này.

A6 now verifies all five definition mutations return403 for an actual logged-in staff account with both old mappings, no role/version/mapping/Outbox change, no effective definition permission; AA delegation of both reserved permissions is rejected by the shared SA/AA delegation policy. The same staff manager grants/revokes a weaker role, issues an invitation and recipient accepts it; foreign-Tenant invitation is denied. U6 covers reserved permissions despite actor ownership. Existing A6 helpers cover SA cross-Tenant management and AA isolation; A7 verifies BO denials. These are awaited helpers inside existing Facts, not added discovered cases.

Current run evidence is under .artifacts/iam-final-authorization-audit/verified-tests; prior RBAC migration evidence remains historical in §6. Notification future architecture in §11.4 is not an implementation claim.

Final verification:40 discovered/pass,0 failed/skipped (Unit8,Infrastructure15,API/System13,Messaging4); build0 errors/warnings. EF pending-model check reports no changes. Read-only public SQL verifies17 business tables,2 applied migrations and UNIQUE(account_id) WHERE status='ACTIVE'. Both migrations/Designer/snapshot/configurations and AuthorizationSeeder are SHA-256 unchanged from this audit baseline; existing canonical SA11/AA8/BO3 seed metadata retained. Exact12 affected source/doc/test paths are in .artifacts/iam-final-authorization-audit/affected-files.txt. No stage/commit/push or unrelated database cleanup.
