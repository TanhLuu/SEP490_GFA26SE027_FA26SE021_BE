# Company & Membership Service

Phase 8 tổng hợp audit và release readiness cho phạm vi đã triển khai. Production RS256 IAM/Billing adapters, Membership workflows và controlled RabbitMQ/AMQPS đã có; kết quả fresh và giới hạn triển khai nằm trong docs/testing/COMPANY-MEMBERSHIP-TEST-REPORT-SOURCE.md.

## Ranh giới và kiến trúc

Company là danh tính doanh nghiệp toàn cục; Membership là quan hệ Company–Association/Tenant. Registration Model A tạo Company PENDING_VERIFICATION + hồ sơ DRAFT. Approval tạo Company ACTIVE, verified_at, lịch sử và đúng một BusinessRegistrationApproved Outbox trong một transaction PostgreSQL; **không tạo Membership, không cấp role IAM**.

Sáu project .NET8 độc lập: Domain, Application, Infrastructure, API, UnitTests, IntegrationTests. Application chứa các business services, MembershipApprovalService/BillingInvoiceStatusHandler và persistence/identity/Billing ports. Infrastructure thực hiện EF store, transaction, trusted IAM HTTP adapter và BillingMembershipFeeClient; API ánh xạ DTO/use-case/ProblemDetails. Không cross-service ProjectReference; Phase5 thêm Microsoft.IdentityModel.JsonWebTokens8.14.0 cho RS256 signer.

## Authentication / authorization

Đã audit read-only origin/feature/implementation_IAMService tại 2c55962d12a2f4dfd9622aa3c3687e7244e53619. IAM dùng RS256, Development issuer https://localhost:5100, audience bizconnect.local; JWT có sub/sid/sst/jti/iat/nbf/exp/amr/mfa, không có role/scope/emailVerified.

Sau local RS256 verification, Bearer được gửi transient đến **đúng IAM local HTTPS localhost:5100**: GET /api/accounts/me xác thực token/session sống, trả AccountId/ACTIVE/emailVerifiedAt; GET /api/accounts/me/permissions xác nhận SYSTEM role trong scope PLATFORM, COMPANY hoặc TENANT. Service không tự tin role từ JWT/headers, không lưu Bearer, không đọc iam_db. Adapter chặn redirect, dùng certificate validation mặc định, timeout5s; URL không đúng allowlist/không cấu hình hoặc dependency lỗi →503. IAM401 →401; role/scope sai →403.

Applicant có verified email quản lý registration của mình. SUPER_ADMIN @ PLATFORM chỉ review; không sửa profile. BUSINESS_OWNER đúng COMPANY quản lý profile ACTIVE của mình. AA/CUSTOM không sửa Company master. Không tự thêm điều kiện “Account bắt buộc có zero role”; contract toàn cục của IAM không được tái tạo trong service.

Development IamApi:BaseUrl đã trỏ https://localhost:5100. Production authority khác và live deployed IAM end-to-end: **NOT VERIFIED / cần contract đích được phê duyệt**, không nới allowlist hay bypass TLS. Integration tests dùng controlled HTTP IAM double theo response contract thật, không phải live IAM.

## Hành vi đã triển khai

- Registration: create/read/edit DRAFT hoặc NEED_MORE_INFO; submit/resubmit; metadata documents, history giữ nguyên; Super Admin list/detail/start-review/more-info/approve/reject.
- Chỉ sáu transition được phép. Lệnh sai trạng thái/version và tax trùng →409. More-info/reject bắt buộc reason; initial submitted_at được giữ qua resubmission.
- Owner update display_name, founded_date, website_url, description, logo_object_key, company_size; tax_id/legal_name không có trong owner DTO. Không generic status API.
- Contacts, representatives, industries assignments, products/services, capabilities, markets, visibility policies. Representative chỉ metadata; Industry catalog chỉ đọc/search, không seed taxonomy/CRUD.
- Products/capabilities archive; contact/market/representative/policy/industry-assignment delete thực sự. Documents không có delete/binary upload.
- Child creation lấy explicit visibility hoặc matching policy; không có policy →PRIVATE. Đổi default không rewrite rows cũ.
- Public profile cần Company ACTIVE + explicit PROFILE PUBLIC; chỉ PUBLIC contacts và ACTIVE PUBLIC products/capabilities. Không representatives/legal registration/documents/outbox. ASSOCIATION_MEMBERS/CONNECTED_ONLY chỉ lưu giá trị, chưa mở quyền consumer.

Request DTO tách EF entities, unknown JSON fields/integer enum bị từ chối. Registration/Company BIGINT version tăng qua SaveChanges; child writes dùng Company version và transaction. Approval duplicate/competing command →409, không retry tự động/publisher.

## Membership Phase 3

- AA SYSTEM đúng TENANT quản lý Tier ACTIVE/INACTIVE, descriptive Benefits và INFORMATION/DOCUMENT Requirements. SA không tự trở thành Association reviewer; BO không quản lý catalog. Code unique per Tenant; Requirement BIGINT version →409 nếu stale.
- BO đúng COMPANY còn ACTIVE discover/create DRAFT/submit/resubmit; requested Tier tùy chọn phải ACTIVE/cùng target Tenant. Không authoritative fee: NOT_YET_INTEGRATED, không số 0/FREE.
- DRAFT creation snapshot tất cả ACTIVE requirements một lần trong transaction. Definition đổi/deactivate chỉ ảnh hưởng hồ sơ tương lai. Snapshot definition không applicant-editable.
- DRAFT/NEED_MORE_INFO được edit Tier, INFORMATION answer, DOCUMENT metadata. Required INFO cần nonblank; required DOC cần row link đúng snapshot DOCUMENT của cùng application. Extra unlinked metadata được phép nhưng không thỏa requirement.
- SUBMITTED immutable; AA request-more-info tạo OPEN request +NEED_MORE_INFO atomically; BO respond OPEN→RESPONDED; resubmit completeness lại/no OPEN, RESPONDED→CLOSED +SUBMITTED/latest submittedAt trong transaction. Các round cũ được giữ.
- AA reject chỉ SUBMITTED, nonblank reason, trusted reviewer/time. Không thay Company, không tạo Membership/Billing/IAM role. Review projection không private contacts/representatives/B2B.
- Withdraw, renewal billing, storage binary adapter và application-history table chưa triển khai; Membership lifecycle đã có Phase5. Concurrent same-Tenant application policy/request deadline NOT DEFINED; không tự đặt uniqueness/deadline.

Read-only Platform/Tenant ref origin/feature/implementation_Platform&TenantService tại e4b093cc71b2bd95a0a0518f0ee4f667a863e76f: **chưa có supported Company-consumer Tenant validation contract**. Admin detail chỉ SA, profile chỉ SA/AA; không repurpose thành BO/internal validator. Runtime application port trả **NOT_VERIFIED**, không giả ACTIVE và không gọi Platform DB. Prompt cho validation “where supported”; khi có supported adapter, lỗi dependency phải503, không fallback caller data. Controlled port tests chỉ kiểm tra chính sách lỗi, không chứng minh Platform wire/live E2E.

IAM permission catalog tại 2c55962d12a2f4dfd9622aa3c3687e7244e53619 không có delegated membership code: CUSTOM membership manager **NOT VERIFIED / DEFERRED**, hiện deny CUSTOM/UNIT. Không role/permission identifier tự tạo.

Current scope được mô tả theo workflow/API thực tế; không suy ra coverage sản phẩm ngoài yêu cầu Phase 4B từ mã FR lịch sử.

## MembershipInvitation Phase 4A

- AA @own TENANT create/list/view/cancel invitations tới Company ACTIVE; proposed Tier optional, phải ACTIVE/cùng Tenant. Không IAM AccessInvitation/role grant.
- BO @own COMPANY list/view/accept/decline. Acceptance kiểm tra Company/Tier lại, atomically ACCEPTED +trusted responder/time +exactly one linked DRAFT application +current ACTIVE requirement snapshots; duplicate/concurrent accept409.
- Reuse Phase3 application/snapshot/completeness/more-info/reject workflow, không duplicate. Invitation link immutable; direct DRAFT invitationId=null.
- ExpiresAt optional, supplied phải future UTC; không default hoặc worker. GET effectiveStatus phản ánh overdue; accept/decline/cancel normalize PENDING overdue→EXPIRED trong transaction rồi409. Cancel/decline không tạo application.
- Acceptance chỉ tạo linked DRAFT, chưa tạo Membership. Duplicate pending invitation/competing-source policy vẫn NOT DEFINED.
- Membership sau review dùng APPLICATION/applicationId; Application.invitationId giữ provenance. INVITATION enum vẫn reserved cho undefined future flow.
- Approved Tier giữ đúng nonnull requestedTierId; requested null thì reviewer chọn explicit ACTIVE same-Tenant Tier. Không substitution âm thầm.
- MembershipContact API đã triển khai với atomic zero-or-one primary constraint; renewal billing chưa có workflow.

## Membership approval / Billing Phase 4B

AA SYSTEM @own TENANT approve SUBMITTED bằng version, approvedTierId, decisionReason? và membershipFeeDueAt?. Kiểm tra Company ACTIVE, Tier ACTIVE/cùng Tenant, required INFORMATION/DOCUMENT evidence và chưa có Membership Tenant–Company. SA/BO/CUSTOM/UNIT không được approve/retry; IAM hiện chưa có delegated Membership permission hợp lệ cho CUSTOM.

Billing GET /api/internal/billing/membership-fee-policy?tenantId=UUID&membershipTierId=UUID bằng trusted service scope; Billing chọn server UTC: **0 rules → free**, **1 → paid**, **>1 →409 BILLING_POLICY_AMBIGUOUS; auth/outage →503**, không giả free. Public ChargeRules API không được Company gọi.

- Free: transaction APPROVED +ACTIVE Membership/startsAt/activatedAt +ACTIVATED history +Company Outbox PENDING; billingInvoiceId=null.
- Paid: transaction APPROVED +PENDING_FEE, timestamps activation null +history +original fee request trong existing Outbox. Sau commit mới POST Billing; invoice thành công chỉ lưu external UUID, vẫn PENDING_FEE.
- Request v1 có đúng membershipFeeObligationId=applicationId, tenantId, companyId, membershipTierId, dueAt. Paid cần due UTC/future được reviewer cung cấp; không mặc định +7/+30 ngày. Không gửi amount/currency/provider/parties/secret.
- Billing201/200 được chấp nhận;409 cần điều tra,422 sau policy lookup không biến thành free. Timeout/auth/HTTP failure trả safe invoiceProvisioningStatus cùng Membership đã commit, invoice có thể null.
- Scoped POST retry dùng Membership.version và state PENDING_FEE/APPROVED/no invoice. GET invoice by-source để reconcile; nếu404 thì retry POST với **cùng original 5-field command/dueAt**. Không đổi obligation, không nhận arbitrary invoiceId. DueAt trong Outbox là intent phục hồi, Billing Invoice vẫn owns authoritative due date; hết hạn trước lần create thực sự cần điều tra, không tự gia hạn.
- Internal BillingInvoiceStatusHandler.HandleVerifiedBillingAsync xử lý billing.invoice.status_changed.v1/payloadVersion1. Invoice/source/application/Tenant/Company/payer/payee phải match. Trusted PAID mới activate, ghi history/Outbox và Inbox PROCESSED trong một transaction; duplicate event không đổi timestamp/history. Failed correlation có safe FAILED Inbox để retry sau provisioning. Handler không có HTTP endpoint; RabbitMQ adapter xác minh Billing origin bằng broker-validated UserId và envelope.
- PARTIALLY_PAID/ISSUED/OVERDUE/VOID giữ pending; REFUNDED không tự cancel. PENDING_FEE và application APPROVED không có quyền ACTIVE-only. MemberOffer publishing đã triển khai cho BO own ACTIVE Membership.

Production Company→Billing RS256 signer đã triển khai. Service identity/sub=company-membership-service; audience=billing-payment-service; typ=JWT; kid/issuer lấy external config. Mỗi call chỉ một scope: billing.membership-fee.policy.read, billing.membership-fee.create hoặc billing.membership-fee.read. Không impersonate AA/public ChargeRule API. Default TTL120s, configurable60..300s; iat=nbf, UUID jti, tenant_id; cache thread-safe tối đa32 entries, refresh15s trước expiry, rotate config/kid/key có hiệu lực lần gọi tiếp. Missing/invalid key→503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED, không gửi anonymous.

Deployment cung cấp BillingServiceAuthentication:Issuer, :KeyId, :PrivateKeyPem, :TokenLifetimeSeconds từ secret store/environment, ví dụ tên biến BillingServiceAuthentication__PrivateKeyPem; không đưa giá trị private key vào source/Markdown/log/DB/image. Billing chỉ nhận matching PUBLIC KEY/kid/issuer external. BillingApi:BaseUrl=https://localhost:5105 mặc định approved; deployment khác phải cấu hình cả BillingApi:AllowedAuthority khớp authority HTTPS chính xác. Không redirect/certificate bypass; timeout10s, buffer262144bytes, cancellation. Package mới Microsoft.IdentityModel.JsonWebTokens8.14.0. Ephemeral-key test host kiểm tra wire/trust contract thật; HTTP host chưa chứng minh deployed Billing/MoMo; broker E2E riêng được kiểm chứng trong Phase6.

Company không query billing_payment_db, không financial engine, cross-database FK, MoMo call hoặc real payment credential. Renewal dùng obligation UUID riêng trong phase tương lai.

## Database

Phase1–3: **32 tables /277 columns /1 migration**. Phase4A: **32 business tables /278 columns /39 internal RESTRICT FKs /35 CHECK /48 secondary indexes,13 unique**. External Account/Tenant/Billing IDs chỉ UUID,0 foreign DB FKs. Company không tenant_id. Company size VARCHAR(100) NULL/descriptive, không enum/ranges. Documents metadata only; JSONB chỉ Inbox/Outbox payload.

Migration1 **20261003122646_InitialCompanyMembershipSchema** và migration2 **20261003142857_AddMembershipInvitationApplicationLink** unchanged trong Phase4B. Migration2 đã thêm invitation link/FK/unique và primary contact partial unique. Phase4B: **32 business tables/278 columns/2 migrations**, zero model changes. Six BIGINT concurrency fields unchanged; approval dùng optimistic concurrency/unique Tenant–Company; event/recovery dùng PostgreSQL advisory/row locks, không process-local lock.

## Chạy / kiểm chứng

Từ repository root, cấu hình connection secret bên ngoài source:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5432;Database=company_membership_db;Username=company_membership_user;Password=<LOCAL_SECRET>'
$taskSolution = 'services/company-membership-service/BizConnect.CompanyMembership.sln'
dotnet restore $taskSolution
dotnet build $taskSolution --no-restore
dotnet test $taskSolution --no-build
dotnet dev-certs https --trust
dotnet run --project services/company-membership-service/src/BizConnect.CompanyMembership.API --launch-profile https
```

Local https://localhost:5102/swagger; Development only, **110 paths /145 operations**. /health200 là liveness, không gọi DB/IAM/Billing kể cả có Bearer. API không tự migrate DB.

```powershell
$taskEf = '.artifacts/company-membership/tools/dotnet-ef'
$taskInfra = 'services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure'
$taskApi = 'services/company-membership-service/src/BizConnect.CompanyMembership.API'
& $taskEf database update --project $taskInfra --startup-project $taskApi
& $taskEf migrations has-pending-model-changes --project $taskInfra --startup-project $taskApi
docker build -f services/company-membership-service/Dockerfile -t bizconnect-company-membership .
```

Shared database không được query/migrate trong Phase4B. Commands trên dành deliberate deployment migration sau khi chọn đúng DB/credentials; API không auto migrate. Verification dùng disposable PostgreSQL, apply/rollback/reapply cả hai migration.

EF tool8.0.11; EF Core8.0.11/Npgsql EF8.0.8. HISTORY Phase5:17 Unit +61 Integration/System =78 Passed/0 Failed/0 Skipped; build0 errors/warnings, EF no drift. History Phase4B58/58. Tests PostgreSQL18.4 disposable Docker, controlled IAM and Billing-compatible ephemeral RS256 HTTP host; no live payment.

Docker Phase5 fresh original Dockerfile build/smoke PASS, USER app UID1654/HTTP8080, runtimes8.0.31/health200 khi DB/IAM/Billing unavailable. Floating-tag metadata lookup lần này thành công; EOF Phase4B chỉ HISTORY. Không private key trong image.

## Deferred / NOT DEFINED

DEFERRED: Company Outbox publisher, real Billing MoMo PaymentIntent/IPN/Query/PAID execution, renewal fee obligation, upgrade/downgrade fee recalculation, refund→Membership policy, Event Fee/Platform Subscription, IAM BUSINESS_OWNER consumer, binary upload/member-aware directory/connected context/legal re-verification. **COMPANY DIRECTORY: FOUNDATION / PARTIAL ONLY.** Phase 8 technical verification and Report 5 consolidation are finalized in the canonical test source; human UAT/sign-off remains `<TBD>`.

Concurrent same-Tenant application policy, information-request deadline, registration reapplication after rejection, Company status admin transitions, legal re-verification, Industry admin/taxonomy và các business rule ngoài prompt: **NOT DEFINED**. Không local IAM tables/role assignment, Business Staff, Company CUSTOM RBAC, payment engine hay cross-database access.

Canonical docs: [Swagger guide](docs/COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md), [Runbook](docs/COMPANY-MEMBERSHIP-RUNBOOK.md), [FE guide](docs/COMPANY-MEMBERSHIP-FE-INTEGRATION.md), [Test report](docs/testing/COMPANY-MEMBERSHIP-TEST-REPORT-SOURCE.md).


## Phase 8 — identity và security hiện tại

Company kiểm chứng access JWT **RS256** bằng PUBLIC KEY trước khi gọi IAM; exact issuer/audience/kid, typJWT, lifetime/skew30s và UUID sub/sid/sst/jti, iat=nbf/exp. Contract IAM Development dùng issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1: đây là audience IAM đã công bố, không phải audience billing-payment-service và không tự tạo Company audience.

Deployment cung cấp CompanyUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem từ environment/user-secrets/secret store; không copy private IAM key. IamApi__BaseUrl hiện chỉ chấp nhận https://localhost:5100 theo approved destination contract. Missing/invalid public trust→503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; invalid/expired/revoked token→401; IAM timeout/unavailable→503 IAM_DEPENDENCY_UNAVAILABLE, invalid response→503 IAM_INVALID_RESPONSE; role/scope sai→403.

Sau crypto, /api/accounts/me kiểm tra ACTIVE/verified account và accountId khớp JWT; /api/accounts/me/permissions kiểm tra SYSTEM role trong đúng context. IAM thực thi session/stamp/device/MFA/revocation; Company không cache authority và không tự suy ra role/scope từ JWT hoặc X-* headers. AA chỉ own Tenant; BO chỉ own Company; SA không thay AA trong governance. CUSTOM/UNIT deny vì actual catalog chưa công bố delegated Company permission/UNIT-to-Tenant grant.

Kestrel giới hạn body toàn cục 1MiB; business controllers có RequestSizeLimit riêng 65.536 bytes. Vượt giới hạn tương ứng→413 REQUEST_TOO_LARGE, không raw diagnostics. Description/information text≤4000, decision reason≤2000, Company contact value≤500; các giới hạn UUID/enum/version/page≤100/search≤255/hierarchy/UTC hiện có được giữ. Không binary upload, không schema change.

Lịch sử Phase8: **19 discovered =5 Unit+14 Integration/System**; kết quả Phase8 nằm ở test-report §6. Phase smart-context hiện tại: **21 passed =5 Unit+16 Integration/System, failed0/skipped0**, thêm hai broad workflows producer/bootstrap và signer/allowlist. HTTPS5102, Development110paths145operations, ProductionSwagger404; Docker app/UID1654/HTTP8080. Controlled AMQPS consumer kiểm tra CA/hostname/ACL; không đánh đồng với external Production deployment.

Real IAM deployment/public trust, external Production AMQPS certificate/credentials/ACL và real MoMo transaction vẫn chưa verified. Company Outbox publisher, renewal/proration/recalculation/refund policy/Event Fee/Platform Subscription vẫn deferred.

**Report 5: canonical source được tổng hợp ở Phase 8; UAT/sign-off `<TBD>`.**



## Membership management Phase 5

AA SYSTEM @own TENANT quản lý Membership/lifecycle, contacts/tags/unit types/units/participation. BO SYSTEM @own COMPANY chỉ gửi/cancel change requests, đọc Membership/contacts và quản lý offers của mình. SA không thay AA; CUSTOM/UNIT deny vì chưa có delegated permission được xác minh. Tenant/Company lấy từ route và được IAM scope kiểm tra, không tin identity headers.

ACTIVE→SUSPENDED/EXPIRED/CANCELLED là explicit actions {version,reason}; EXPIRED chỉ khi EndsAt có giá trị đã elapsed. PENDING_FEE chỉ trusted PAID handler kích hoạt. BO requests REACTIVATE từ SUSPENDED/EXPIRED; AA approve→ACTIVE giữ term/activation lịch sử (không renewal), CANCELLED không reactivate. LEAVE_ASSOCIATION approved→CANCELLED, không auto-refund/xóa dữ liệu. UPGRADE_TIER/DOWNGRADE_TIER: active different same-Tenant tier; chỉ free→free với billingInvoiceId=null và hai fee-policy lookup=0 được approve hành chính. Có financial dependency→409 FINANCIAL_RECALCULATION_CONTRACT_DEFERRED; request giữ PENDING, không tạo phí/proration từ Company. Không suy ra tier ranking từ tên vì model không có rank.

MembershipContacts tách global CompanyContact; AA CRUD, BO own read. Primary switch atomic qua partial unique index; không overwrite Company master. Tags có BIGINT version, ACTIVE/INACTIVE/search/tenant filter; assignment same Tenant, duplicate idempotent. Unit types linh hoạt, units valid active parent/type, no self/cycle/foreign Tenant; archive giữ rows. Join requires ACTIVE Membership và unit; LEFT giữ current interval, mọi join/leave ghi MembershipHistory để giữ toàn bộ lịch sử rejoin. Nonactive Membership làm participation effectivelyActive=false.

Offers informational, BO own ACTIVE Membership create/update/activate; draft/active update, explicit expire khi ValidTo elapsed, deactivate→ARCHIVED. effectiveVisibility yêu cầu ACTIVE Membership +ACTIVE offer +[ValidFrom,ValidTo); list/get lịch sử vẫn được scoped authorized caller đọc. Không checkout/payment/coupon engine.

Child writes dùng latest Membership.version (contacts/assignment/participation/offers/change requests), tag uses tag.version. PostgreSQL advisory/row locks serialize across instances; stale409, duplicate desired assignment/join không tăng version. UnitType/Unit không có version trong frozen schema: serialized tenant mutations, không giả optimistic version field. No schema change; lifecycle/tier/participation histories append-only.

## Phase 6 foundation — RabbitMQ consumer (retained)

RabbitMQ.Client **7.2.2** chỉ trong Infrastructure; Microsoft.AspNetCore.App framework cung cấp worker/health primitives. Consumer dùng connection dài hạn, channel riêng, automatic recovery, manual ACK, prefetch mặc định **1** (configurable 1..32). Application giữ handler/Inbox transaction hiện có; chỉ PAID với đủ Invoice/application/Tenant/Company/payer/payee correlation kích hoạt PENDING_FEE→ACTIVE và ghi một History/Company Outbox. Duplicate không đổi activatedAt. Non-PAID không kích hoạt; REFUNDED không tự cancel.

Topology durable topic: `bizconnect.events.v1`, routing `billing.invoice.status_changed.v1`, queue `company-membership.billing-events.v1`; DLX `bizconnect.dlx.v1`, DLQ `company-membership.billing-events.dlq.v1`; không auto-delete/exclusive. Envelope 8 fields, payloadVersion1/11 fields, MessageId=eventId. Native broker-validated UserId phải khớp external BillingPublisherUser, cùng producer=billing-payment-service/type/version/UUID/UTC. Không tin queue, body Tenant hay identity headers. Production phải provision riêng user Billing/Company, giới hạn vhost/exchange/topic ACL, không administrator/impersonator tags. Isolated tests cấp rộng ACL cho user không tag để thử negative producer.

ACK chỉ sau transactional commit/đã xử lý duplicate, hoặc committed FAILED correlation Inbox chuyển cho local retry. Pre-intake exception: delay2s, một NACK requeue; redelivery vẫn lỗi→DLQ. Poison/conflicting identity→DLQ. Inbox correlation retry: tối đa8, cumulative delay5/15/35/75/155/315/635/1275s tính từ receivedAt và retryCount persisted; compare retry slot dưới advisory lock chống nhiều worker. Hết retry giữ FAILED để điều tra; không mất payload. Không thêm persistence/migration/financial engine/Company Outbox publisher.

Real E2E phát hiện PostgreSQL timestamptz truncate 100ns tick: envelope từ Outbox có độ chính xác microsecond, JSON giữ tick gốc. Company so **cùng UTC microsecond bucket**, không broad clock skew; boundary khác microsecond bị từ chối. Migration/model giữ nguyên.

`RabbitMQ:Enabled=false` mặc định. `/health` và `/health/live` chỉ liveness; `/health/ready` kiểm tra DB và consumer/broker khi Enabled=true. Outage→live200/ready503; recovery→ready200. HTTP Development có thể chạy khi consumer disabled và không có broker. Default cert/hostname/revocation validation; Production yêu cầu AMQPS/TlsEnabled=true/TlsServerName. Plain AMQP chỉ Development/Testing; **external Production AMQPS deployment NOT VERIFIED**.

Canonical `deploy/docker-compose.yml` mở rộng bằng official **rabbitmq:4.3.4-management@sha256:cfba143b43318e968df9ddb1fc60c5cc5bab43eb056816ca5ac72b1b0d95172a**. Service DNS rabbitmq, default network, rabbitmq-data volume, rabbitmq-diagnostics ping healthcheck; external PostgreSQL override giữ broker dependency. Broker separate container; Company image app/UID1654/HTTP8080, không RabbitMQ server. Development mapping5102 HTTP cho Docker; local HTTPS vẫn localhost5102. Không chạy hai listener cùng port.

Controlled full test suite dùng actual Billing image/publisher + PostgreSQL + RabbitMQ + actual Company runtime. Billing source read-only. Normal tests không chạm MoMo Internet; không chứng minh tiền đã thanh toán. Schema32 tables/278 columns/2 migrations/39 internal RESTRICT FKs/35 CHECK/0 external FKs. Runtime real IAM/Tenant integration, Company Outbox publication, renewal/financial recalculation/refund policy vẫn deferred.

Final Report 5 source đã được tổng hợp ở Phase 8; §6 ghi kết quả mới, §7 giữ lịch sử riêng, §9–10 có 5 Unit +14 Integration formal cases. Chưa tạo file Office hoặc thực hiện human UAT.
HISTORY Phase6 fresh full suite: **19/19 passed =5 Unit+14 Integration/System;failed0/skipped0**, 10 ordinary API workflows+3 broker workflows subsets. Baseline78 assertion steps retained in16 grouped workflows; no critical assertions deleted. Build0errors/0warnings, EF no drift;HTTPS live/ready/UI/JSON200,110paths145operations,ProductionSwagger404. PAID/duplicate/commit-barrier/DLQ/durable-retry/outage/recovery/canonicalCompose+volume E2E PASS. HISTORY Billing401/401 hashes/status unchanged; Historical Phase6 preservation; Phase8 Git publication/preservation is recorded in current §6. Source scan no foreign Billing DB in production, no auth/TLS bypass/real secrets;75 frozen persistence/entity files unchanged. Report5 finalized in the canonical source; human sign-off remains`<TBD>`.

## AI smart-context producer

Đã thêm operator command `--sync-ai-context`: đọc snapshot Company/Membership theo
tenant, phân trang, gửi HTTP có JWT RS256 vào AI. Không thêm public API, broker,
table/migration hay quyền cho user. Company outbox publisher vẫn chưa triển khai.
Bootstrap dữ liệu cũ và reconciliation định kỳ dùng cùng command; repeat an toàn,
không mutate nguồn, không giữ DB transaction trong lúc gọi HTTP. Chưa có automatic
event sync; deployment phải chọn lịch chạy phù hợp freshness và chạy lại từ page1
sau thay đổi đồng thời hoặc lỗi giữa chừng.

Eligible = Company ACTIVE + Membership ACTIVE; PENDING_FEE/SUSPENDED/EXPIRED/CANCELLED
không đóng góp aggregate. Không tự phát minh rule chuyển trạng thái theo EndsAt.
Tenant lấy từ Membership; Company không tự là member mọi tenant. Chỉ profile PUBLIC,
Industry.Code active và tên capability/product PUBLIC/ACTIVE được gửi. Private profile
active chỉ đóng góp count, không xuất chi tiết. Inactive gửi IDs/versions, không profile.
Không gửi tax/legal/contact/token/document/invoice/bank. Company.Version bao phủ profile
và child writes; Membership.Version bao phủ lifecycle. Industry catalog hiện read-only;
out-of-band catalog mutation không tăng version bị AI từ chối409.

AI dùng `ai_match_candidates` và namespace `cm:<CompanyId>`, giữ vector version,
chống stale/replay; không đổi lexical ranking. Không query DB của AI; chỉ own Company
repository + authenticated HTTP. Sync/bootstrap/aggregate **0 provider calls/0 tokens**.
Production HTTPS + explicit authority allowlist; signer secrets cấp ngoài source.
Xem [operator runbook](docs/COMPANY-MEMBERSHIP-RUNBOOK.md#ai-context-sync)
và [integration contract](../../docs/AI-SERVICE-INTEGRATION.md#companymembership-smart-context).
Schema vẫn32 tables/278 columns/2 migrations, EF no drift; build0 errors/0 warnings.
