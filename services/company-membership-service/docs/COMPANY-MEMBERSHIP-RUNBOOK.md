# Company & Membership — Runbook

## Phase 8 — identity và security hiện tại

Company kiểm chứng access JWT **RS256** bằng PUBLIC KEY trước khi gọi IAM; exact issuer/audience/kid, typJWT, lifetime/skew30s và UUID sub/sid/sst/jti, iat=nbf/exp. Contract IAM Development dùng issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1: đây là audience IAM đã công bố, không phải audience billing-payment-service và không tự tạo Company audience.

Deployment cung cấp CompanyUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem từ environment/user-secrets/secret store; không copy private IAM key. IamApi__BaseUrl hiện chỉ chấp nhận https://localhost:5100 theo approved destination contract. Missing/invalid public trust→503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; invalid/expired/revoked token→401; IAM timeout/unavailable→503 IAM_DEPENDENCY_UNAVAILABLE, invalid response→503 IAM_INVALID_RESPONSE; role/scope sai→403.

Sau crypto, /api/accounts/me kiểm tra ACTIVE/verified account và accountId khớp JWT; /api/accounts/me/permissions kiểm tra SYSTEM role trong đúng context. IAM thực thi session/stamp/device/MFA/revocation; Company không cache authority và không tự suy ra role/scope từ JWT hoặc X-* headers. AA chỉ own Tenant; BO chỉ own Company; SA không thay AA trong governance. CUSTOM/UNIT deny vì actual catalog chưa công bố delegated Company permission/UNIT-to-Tenant grant.

Kestrel giới hạn body toàn cục 1MiB; business controllers có RequestSizeLimit riêng 65.536 bytes. Vượt giới hạn tương ứng→413 REQUEST_TOO_LARGE, không raw diagnostics. Description/information text≤4000, decision reason≤2000, Company contact value≤500; các giới hạn UUID/enum/version/page≤100/search≤255/hierarchy/UTC hiện có được giữ. Không binary upload, không schema change.

Suite giữ **19 discovered =5 Unit+14 Integration/System**; thêm assertion vào existing workflows, không thêm Fact/Theory. Current fresh Phase8 result/evidence nằm ở test-report §6. HTTPS5102, Development110paths145operations, ProductionSwagger404; Docker app/UID1654/HTTP8080. Controlled AMQPS consumer kiểm tra CA/hostname/ACL; không đánh đồng với external Production deployment.

Real IAM deployment/public trust, external Production AMQPS certificate/credentials/ACL và real MoMo transaction vẫn chưa verified. Company Outbox publisher, renewal/proration/recalculation/refund policy/Event Fee/Platform Subscription vẫn deferred.

**Report 5: canonical source được tổng hợp ở Phase 8; UAT/sign-off `<TBD>`.**


## Chạy local HTTPS

Từ repo root, giữ current branch/Phase1–3 work. Cấu hình connection secret bằng environment/user-secrets bên ngoài source. Không ghi secret vào Markdown/appsettings.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5432;Database=company_membership_db;Username=company_membership_user;Password=<LOCAL_SECRET>'
$env:IamApi__BaseUrl = 'https://localhost:5100'
$taskSolution = 'services/company-membership-service/BizConnect.CompanyMembership.sln'
dotnet restore $taskSolution
dotnet build $taskSolution --no-restore
dotnet test $taskSolution --no-build
dotnet dev-certs https --trust
dotnet run --project services/company-membership-service/src/BizConnect.CompanyMembership.API --launch-profile https
```

https://localhost:5102/health200 Healthy; Swagger UI/JSON200 trong Development,110 paths/145 operations. Không -k/--insecure. Liveness không gọi DB/IAM/Billing, kể cả khi request có Bearer. Business endpoints cần DB; API không tự create/migrate. Không chạy HTTPS profile và Docker host5102 cùng lúc.

## EF/database

```powershell
$taskEf = '.artifacts/company-membership/tools/dotnet-ef'
$taskInfra = 'services/company-membership-service/src/BizConnect.CompanyMembership.Infrastructure'
$taskApi = 'services/company-membership-service/src/BizConnect.CompanyMembership.API'
& $taskEf database update --project $taskInfra --startup-project $taskApi
& $taskEf migrations has-pending-model-changes --project $taskInfra --startup-project $taskApi
```

Tool8.0.11 provision local. Phase1–3 baseline32 tables/277 columns/1 migration. Phase4A aligned32 tables/278 columns/2 migrations; no EF drift. Migration1 unchanged; migration2 AddMembershipInvitationApplicationLink adds invitation provenance FK/unique and primary contact partial unique. Không drop/recreate database, sửa migration1 hoặc dùng admin account vượt lỗi. External Account/Tenant/Billing IDs không FK/foreign DB access.

Shared company_membership_db không query/migrate trong Phase4B. database update command trên chỉ dành deliberate migration khi operator chọn đúng DB/credentials. Verification chỉ disposable PostgreSQL18.4:32 business tables/278 columns/2 migrations,39 internal RESTRICT FKs/35 CHECK/0 external-ID FKs; EF model drift NONE. Existing rollback/reapply/preservation tests retained, không migration3.
Nếu triển khai migration2 trên môi trường đã có contacts, trước migration phải kiểm tra duplicate primary:
```sql
SELECT membership_id, count(*)
FROM "MembershipContact"
WHERE is_primary = TRUE
GROUP BY membership_id HAVING count(*) > 1;
```
Index không tự xóa/đổi business data. Nếu có duplicates, cần approved data reconciliation trước khi apply; không tự sửa để migration qua.

## Controlled automated workflow

dotnet test tự tạo PostgreSQL18 Docker container với random loopback port; mỗi test database cm_test_<uuid>, cleanup thuộc fixture. Credential trong fixture chỉ cho disposable environment; không override thành DB thật. Không SQLite/InMemory. Production authentication handler +IAM response adapter chạy trong tests với controlled HTTP response double; không auth bypass trong runtime.

HISTORY Phase5:17 Unit +61 Integration/System =78 passed/0 failed/0 skipped; API subset49 nằm trong Integration, không cộng thêm. Build0 errors/warnings. Retained Phase4B58 là HISTORY; regression dùng PostgreSQL18.4 và controlled IAM/trusted Billing host.

## Manual business verification

1. Chạy IAM local đúng trusted HTTPS localhost5100, certificate trusted và signed active-session Bearer. IAM branch/source không được import vào service này.
2. Account verified: create registration→edit/add metadata→submit. SA @ PLATFORM start-review→request-more-info hoặc decision. Applicant correct/resubmit. Dùng latest registration version và companyVersion.
3. SA approve: ACTIVE/verifiedAt/history; Outbox PENDING exactly1, Membership0. Duplicate/stale409. Rejected Company vẫn pending, reason retained.
4. IAM BUSINESS_OWNER provisioning do workflow IAM riêng; Company Outbox publication và IAM BUSINESS_OWNER consumer **NOT IMPLEMENTED**. Không giả role/headers/DB assignments để tiếp tục.
5. Với owner token đúng Company, GET profile và quản lý nested resources. Mỗi write dùng Company version, reload GET C sau write. TaxId/legalName locked khỏi owner DTO.
6. Public profile chỉ ACTIVE+PROFILE PUBLIC; restricted children/representatives không được public. Bỏ PROFILE policy→404; omit child default→PRIVATE khi không có policy.

Nếu IAM chưa chạy/chưa cấu hình đúng đích/certificate/response invalid →503 fail closed. Company kiểm chứng signature/issuer/audience/kid/lifetime trước, IAM kiểm tra live session/account/scope; token invalid401. Non-local Production IAM authority **NOT VERIFIED**, cần explicit approved destination contract trước khi mở support. Không đổi X-Role/X-Account headers, TLS callback hoặc allowlist để “test cho qua”.

Live deployed business E2E với IAM thật trong lần này: **NOT VERIFIED**. HTTPS smoke thật và controlled API/System tests đã chạy riêng, không đánh đồng hai kết quả.

## Membership Phase 3 sequence

1. AA SYSTEM @TENANT tạo tiers/benefits và INFORMATION/DOCUMENT requirements, ACTIVE/INACTIVE; Requirement update/status dùng latest version.
2. BO @đúng COMPANY còn ACTIVE gọi membership-options. Fee NOT_YET_INTEGRATED. Tenant validation **NOT_VERIFIED** vì audited Platform branch không có supported consumer contract; không coi options là bằng chứng Tenant ACTIVE.
3. Create DRAFT {tenantId,requestedTierId?}; snapshots ACTIVE requirements tại thời điểm tạo. Điền INFORMATION, thêm metadata link đúng DOCUMENT snapshot. GET application lấy version sau mỗi write.
4. Submit {version}; required completeness/Tier/Company checks. SUBMITTED chỉ đọc; AA đúng Tenant xem basic Company/application evidence.
5. AA request-more-info {version,message}; BO edit/respond OPEN requests; resubmit {version}. Không OPEN, required completeness lại; RESPONDED→CLOSED, latest submittedAt; repeat round giữ history.
6. AA reject {version,reason} chỉ SUBMITTED; reason/reviewer/time retained, Company không đổi, Membership0.
7. Kiểm tra anonymous401, role/scope sai403, foreign nested resource404, invalid400, lifecycle/stale409, IAM503. CUSTOM/UNIT/SA không Membership reviewer/catalog manager.
8. Tiếp approval/recovery Phase4B dưới đây; withdraw/storage relay chưa có. Same-Tenant simultaneous applications/request deadline NOT DEFINED.

Platform read-only ref origin/feature/implementation_Platform&TenantService=e4b093cc71b2bd95a0a0518f0ee4f667a863e76f. GET admin Tenant detail SA-only và profile SA/AA-scoped không usable consumer validator; không credentials/DB/header workaround. New ITargetTenantValidation là application port, không invented HTTP/gRPC contract. Nếu sau này có mandatory supported adapter mà unavailable phải503; controlled port tests hiện không phải Platform integration.

Delegated CUSTOM membership permission chưa có trong actual IAM catalog: NOT VERIFIED/DEFERRED, deny. Live IAM/Platform E2E lần này NOT VERIFIED. Dùng [Swagger guide](COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md) cho exact routes/bodies.

## MembershipInvitation Phase 4A sequence

1. AA @own TENANT POST /api/association/tenants/{tenantId}/membership-invitations {companyId,proposedTierId?,expiresAt?}. Target ACTIVE; Tier same Tenant/ACTIVE; expiry null hoặc future, không default.
2. AA own Tenant list/get/cancel; BO @target COMPANY list/get /api/companies/{companyId}/membership-invitations.
3. BO POST /{invitationId}/accept hoặc /decline, no body hoặc {}. AA cancel /{invitationId}/cancel. Không gửi actor/status/provenance fields.
4. Accept200: ACCEPTED +one linked DRAFT +current ACTIVE snapshots. Lấy applicationId/version trong response rồi dùng toàn bộ Phase3 requirements/documents/submit/more-info/respond/resubmit/reject workflow.
5. Repeat/terminal/conflicting command409; Company/Tier không còn ACTIVE thì accept409 và invitation vẫn PENDING. Foreign parent scope403/foreign row404.
6. Past-due PENDING GET có effectiveStatus EXPIRED; response/cancel normalize persisted EXPIRED rồi409, không application. GET không mutate, không worker.
7. Acceptance chưa tạo Membership/contact/Billing/IAM grant; application phải được submit/review/approve. Same-Tenant duplicate invitations/competing sources không auto-cleanup.

## Membership approval / Billing sequence

1. AA own Tenant review SUBMITTED, completeness INFO/DOCUMENT, Company/Tier ACTIVE. Approved tier giữ nonnull requestedTier; null thì chọn explicit same-Tenant ACTIVE tier. Chỉ gửi version/approvedTierId/decisionReason?/membershipFeeDueAt? tới existing review /approve.
2. Billing GET /api/internal/billing/membership-fee-policy?tenantId=...&membershipTierId=... bằng service scope; Billing chọn currentUTC:0→free ACTIVE,1→PENDING_FEE,>1→409 BILLING_POLICY_AMBIGUOUS,auth/outage→503 no approval. Paid due required UTC/future, không hidden default.
3. Paid local commit APPROVED +Membership/history/original 5-field obligation command Outbox; sau commit POST /api/internal/billing/membership-fee-invoices. applicationId là initial obligation, source APPLICATION→application→invitation provenance. Invoice201/200 chỉ persist external UUID, vẫn pending.
4. Timeout/409/422/auth failure giữ durable approval/pending/no invoice, response safe provisioning status. Reload application/membership rồi own Tenant POST memberships/{id}/billing-invoice/retry {version}. Lookup by-source trước;404 mới POST original command/due. Không override invoice/amount/currency/obligation;409 investigate,422 không free, expired original due không tự gia hạn.
5. Verified Billing PAID internal event match all correlations mới ACTIVE; transaction membership/history/outbox/inbox. Failed correlation retained safe FAILED; duplicate/retry không history/timestamp duplicate. Non-PAID không activate; refund không automatic cancel. Không HTTP fake event/payment status endpoint, MemberOffer publishing requires ACTIVE Membership.

MANUAL LIVE APPROVAL/RECOVERY cần IAM chạy, Company private key và Billing matching public trust key configured external, Billing HTTPS reachable với certificate trusted. Khi chưa có key, fail closed503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED; không bypass auth/TLS.

AUTOMATED workflow dùng production Company IAM/Billing response adapters với controlled handlers, PostgreSQL thật; không cần live unsecured Billing. Actual financial PAID execution/MoMo PaymentIntent/IPN/Query/renewal/recalculation/refund policy/Event Fee/Platform Subscription deferred. Phase 8 final verification được ghi trong canonical test source §6; không nới auth để test.

## Docker

```powershell
docker build -f services/company-membership-service/Dockerfile -t bizconnect-company-membership .
```

Production Dockerfile giữ USER app, HTTP8080; Compose mapping hiện có5102:8080. Cung cấp external connection secret từ deployment, không source. Health không require reachable DB/IAM.

Phase5 fresh original Dockerfile build/smoke PASS: USER app UID1654, runtimes8.0.31, HTTP8080/health200 với DB/IAM/Billing unavailable. Phase4B cached-image/metadata EOF là HISTORY; Phase5 không cần workaround.

SDK: sha256:78235e09001f52b6592c458ac010775ebac6725422e80cd0c1650590f67b2743. ASP.NET: sha256:2f202e1169ec507bdc07007cf68c14d0ff3a098110b17c460a60185e1f36a9d1. Không biến workaround cache thành deployment requirement.

## Deferred

Real MoMo execution, renewal/fee recalculation/refund policy/Event Fee/Platform Subscription, directory/connected context/binary upload, Outbox publishing/IAM consumer, legal re-verification/company status/Industry administration. Company directory FOUNDATION/PARTIAL ONLY. Không Company financial engine/Billing DB/cross-DB FK/MoMo network/real payment credential/VNPAY/manual/bank/cash/provider-selection workflow. Registration reapplication/concurrent applications/request deadline NOT DEFINED. Không delete submitted evidence; chỉ thêm metadata trong NEED_MORE_INFO.


## Company → Billing runtime trust

Production Company→Billing RS256 signer đã triển khai. Service identity/sub=company-membership-service; audience=billing-payment-service; typ=JWT; kid/issuer lấy external config. Mỗi call chỉ một scope: billing.membership-fee.policy.read, billing.membership-fee.create hoặc billing.membership-fee.read. Không impersonate AA/public ChargeRule API. Default TTL120s, configurable60..300s; iat=nbf, UUID jti, tenant_id; cache thread-safe tối đa32 entries, refresh15s trước expiry, rotate config/kid/key có hiệu lực lần gọi tiếp. Missing/invalid key→503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED, không gửi anonymous.

Deployment cung cấp BillingServiceAuthentication:Issuer, :KeyId, :PrivateKeyPem, :TokenLifetimeSeconds từ secret store/environment, ví dụ tên biến BillingServiceAuthentication__PrivateKeyPem; không đưa giá trị private key vào source/Markdown/log/DB/image. Billing chỉ nhận matching PUBLIC KEY/kid/issuer external. BillingApi:BaseUrl=https://localhost:5105 mặc định approved; deployment khác phải cấu hình cả BillingApi:AllowedAuthority khớp authority HTTPS chính xác. Không redirect/certificate bypass; timeout10s, buffer262144bytes, cancellation. Package mới Microsoft.IdentityModel.JsonWebTokens8.14.0. Ephemeral-key test host kiểm tra wire/trust contract thật; HTTP host chưa chứng minh deployed Billing/MoMo; broker E2E riêng được kiểm chứng trong Phase6.

## Membership management Phase 5

AA SYSTEM @own TENANT quản lý Membership/lifecycle, contacts/tags/unit types/units/participation. BO SYSTEM @own COMPANY chỉ gửi/cancel change requests, đọc Membership/contacts và quản lý offers của mình. SA không thay AA; CUSTOM/UNIT deny vì chưa có delegated permission được xác minh. Tenant/Company lấy từ route và được IAM scope kiểm tra, không tin identity headers.

ACTIVE→SUSPENDED/EXPIRED/CANCELLED là explicit actions {version,reason}; EXPIRED chỉ khi EndsAt có giá trị đã elapsed. PENDING_FEE chỉ trusted PAID handler kích hoạt. BO requests REACTIVATE từ SUSPENDED/EXPIRED; AA approve→ACTIVE giữ term/activation lịch sử (không renewal), CANCELLED không reactivate. LEAVE_ASSOCIATION approved→CANCELLED, không auto-refund/xóa dữ liệu. UPGRADE_TIER/DOWNGRADE_TIER: active different same-Tenant tier; chỉ free→free với billingInvoiceId=null và hai fee-policy lookup=0 được approve hành chính. Có financial dependency→409 FINANCIAL_RECALCULATION_CONTRACT_DEFERRED; request giữ PENDING, không tạo phí/proration từ Company. Không suy ra tier ranking từ tên vì model không có rank.

MembershipContacts tách global CompanyContact; AA CRUD, BO own read. Primary switch atomic qua partial unique index; không overwrite Company master. Tags có BIGINT version, ACTIVE/INACTIVE/search/tenant filter; assignment same Tenant, duplicate idempotent. Unit types linh hoạt, units valid active parent/type, no self/cycle/foreign Tenant; archive giữ rows. Join requires ACTIVE Membership và unit; LEFT giữ current interval, mọi join/leave ghi MembershipHistory để giữ toàn bộ lịch sử rejoin. Nonactive Membership làm participation effectivelyActive=false.

Offers informational, BO own ACTIVE Membership create/update/activate; draft/active update, explicit expire khi ValidTo elapsed, deactivate→ARCHIVED. effectiveVisibility yêu cầu ACTIVE Membership +ACTIVE offer +[ValidFrom,ValidTo); list/get lịch sử vẫn được scoped authorized caller đọc. Không checkout/payment/coupon engine.

Child writes dùng latest Membership.version (contacts/assignment/participation/offers/change requests), tag uses tag.version. PostgreSQL advisory/row locks serialize across instances; stale409, duplicate desired assignment/join không tăng version. UnitType/Unit không có version trong frozen schema: serialized tenant mutations, không giả optimistic version field. No schema change; lifecycle/tier/participation histories append-only.


## Phase 5 verification / runtime prerequisites

Run restore/build/test commands above. HISTORY Phase5 discovery:17 Unit +61 Integration/System=78 passed,0 failed/skipped; API subset49 within Integration. TRX and logs under .artifacts/company-membership/phase5/authoritative. EF pending-model NONE; PostgreSQL18.4 owned disposable database applied only existing two migrations,32/278/2,39 internal RESTRICT FKs/35 CHECK/0 external-ID FKs.

Manual: (1) IAM trusted local HTTPS5100 and user access token; (2) externally configure Company RS256 private signing key +issuer+kid; (3) Billing external matching public trust key+issuer+kid; (4) approved HTTPS Billing destination/certificate; (5) Company DB migrations applied deliberately. Missing signing configuration is503, not free. Do not put private key/token into source, docs, command logs or evidence. No live financial/provider or broker verification performed here.

Test lifecycle→change request→AA review→contacts/tags→units join/leave→BO offers using Swagger inventory. Every child write refreshes parent Membership version. Expire only an already elapsed configured term; do not infer invoice overdue. For paid activation, wait for enabled authenticated RabbitMQ consumer; no fabricated HTTP event or Billing DB poll.

Fresh original Docker build/smoke PASS (no metadata EOF this run), HTTP8080 USER app UID1654/health200; health independent of unavailable DB/IAM/Billing. Production Swagger404, Development110 paths/145 operations. Owned API/container/image cleanup complete. Billing durable Outbox→real broker→Company consumer đã verified; Phase7 chạy lại với current Billing image.

## Phase 6 — broker runtime và recovery

1. Cung cấp external RabbitMQ HostName/Port/VirtualHost/UserName/Password/TlsEnabled/TlsServerName/ConnectionName, BillingPublisherUser; Exchange/Queue/DLX/DLQ có canonical defaults; Prefetch default1, TimeoutSeconds5, RecoverySeconds5. Không ghi secret vào source/docs/log.
2. Compose dùng cùng RabbitMQ4.3.4 digest đã verified Billing; hostname `rabbitmq`, default network, volume `rabbitmq-data`. Khai báo RABBITMQ_DEFAULT_USER/PASS/VHOST ngoài Git để bootstrap, provision riêng Billing publisher và Company consumer user/ACL/no impersonator tag; set RABBITMQ_COMPANY_USER/PASSWORD/BILLING_USER và COMPANY_RABBITMQ_ENABLED=true. `.env.example` chỉ tên biến/blank secret. TLS production cần deployment override, không dùng plain Development Compose làm evidence TLS.
3. Apply hai migration Company bằng company_membership_user; API không tự migrate. `docker compose -f deploy/docker-compose.yml up -d --wait postgres rabbitmq company-membership-service` (Company image build nếu cần). Existing external-PG stack thêm `-f deploy/docker-compose.external.yml`. Broker phải healthy, không sleep để đoán startup.
4. Kiểm tra `/health/live`200, `/health/ready`200. Stop riêng broker→live200/ready503; start→ready200, native consumer reconnect. Không restart process Company để sửa outage. DLQ terminal input không tự replay; operator điều tra producer/contract/correlation trước khi replay giữ eventId. Local committed correlation Inbox retries tối đa8 theo exponential schedule, FAILED exhaustion retained.
5. PAID E2E: Billing persisted Invoice/history/Outbox→production Billing publisher→broker→Company durable queue→transactional Inbox/handler→ACTIVE/activatedAt/History ACTIVATED/Company Outbox. Duplicate giữ timestamp/history/outbox; PARTIALLY_PAID đi cùng path nhưng giữ PENDING_FEE. Thử malformed/wrong producer/version/UUID→DLQ; pre-intake rollback không ACK. Không HTTP fake event/foreign Billing DB poll trong Company production.

### Automated workflow prerequisites

- Docker engine và approved pinned RabbitMQ image; PostgreSQL18 image (`pgvector/pgvector:pg18` cho controlled tests).
- Build current Company application image as `bizconnect-company-phase7:20261004` từ canonical Dockerfile; read-only Billing Phase7 runtime image `bizconnect-billing-phase7:20261004` phải có.
- Read-only built Billing Phase6 `ComposeProbe.dll` hỗ trợ migrate/seed owned disposable Billing DB. Default tìm trong sibling `_BillingPayment/.artifacts/billing-payment/phase6-rabbitmq/compose-probe/bin/Debug/net8.0/`; nếu nơi khác set `COMPANY_PHASE6_BILLING_PROBE` tới absolute DLL path. Không copy Billing business code/reference vào Company. Đây là explicit two-worktree E2E prerequisite; thiếu dependency test FAIL, không skip hoặc fake-pass.
- Restore/build/full `dotnet test` như trên: 5 Unit +14 Integration/System=19 discovered workflows; 10 ordinary API workflows và3 broker workflows là subsets, không cộng thêm. 17 Unit/61 Integration cũ được gom thành5/11 coherent risk workflows, thêm3 broker; mọi assertion step cũ vẫn chạy. Mapping trong RiskWorkflowTests.cs, helpers giữ named steps cho failure stack trace; không parameterized discovery/filter/skip để giảm count.
- Tests tạo project `company-p7-<random>`, canonical Compose +ignored test-only port/image override, external ephemeral credentials; DB company_membership_user/billing_payment_user non-superuser. Billing init chỉ qua read-only compiled probe. Cleanup project container/network/volumes, không chạm shared postgres-pgvector. Không cần chạy IAM/MoMo Internet.
- Controlled Docker build có thể dùng ignored copy với official .NET base digests đã resolved nếu mutable-tag registry unavailable; production Dockerfile không đổi.

No external Production AMQPS/live IAM/live MoMo deployment claim; controlled AMQPS acceptance is separate. Phase8 explicitly authorizes two reviewed Company commits/pushes; no force-push. **Report 5: canonical source được tổng hợp ở Phase 8; UAT/sign-off `<TBD>`.**.
## AMQPS consumer và deployment ACL

Runtime không cần administrator/management/impersonator tag. Vhost được provision riêng. Vì consumer hiện tự declare/bind topology:
- configure: ^(bizconnect\.events\.v1|bizconnect\.dlx\.v1|company-membership\.billing-events(\.dlq)?\.v1)$
- write: ^(bizconnect\.dlx\.v1|company-membership\.billing-events(\.dlq)?\.v1)$
- read: ^(bizconnect\.events\.v1|bizconnect\.dlx\.v1|company-membership\.billing-events(\.dlq)?\.v1)$
- topic bizconnect.events.v1: write ^$; read ^billing\.invoice\.status_changed\.v1$
- topic bizconnect.dlx.v1: write/read ^company-membership\.billing-events\.v1$

Queue binding cần write queue/read exchange; DLX queue declaration cần read source queue/write DLX. Company không được publish Billing exchange, đọc queue service khác hoặc bind routing key khác. Company Outbox publisher chưa tồn tại; không cấp publish permissions dự phòng. Bootstrap admin tách runtime. [RabbitMQ permissions](https://www.rabbitmq.com/docs/access-control), [TLS](https://www.rabbitmq.com/docs/ssl).

Automated prerequisites: Docker; built current Company Phase7 image và read-only Billing Phase7 image; built read-only migrate/seed Billing probe. Không build/write Billing để làm test pass. Ba broker workflows nằm trong14 Integration: E2E/duplicate/commit barrier; poison/DLQ/retry; AMQPS+least privilege+Docker outage/recovery/volume. AMQPS dùng CA/leaf/CRL/credentials ephemeral, native chain/name/revocation validation không đổi. Fixture thêm đúng public CA một ngày vào current-user trust store và gỡ đúng thumbprint trong finally. Windows có thể yêu cầu xác nhận trust CA bằng hộp thoại hệ điều hành; không sửa certificate policy để bỏ xác nhận. Không có certificate callback/trust-all. Dọn đúng owned containers/temp CA, giữ shared postgres-pgvector.

Manual IAM/Swagger cần external public trust và IAM session thật; thiếu cấu hình503, không bypass. Production broker cần external CA/certificate/hostname/credentials/ACL; controlled local pass không chứng minh production broker hoặc payment provider reachable.

## AI context sync

Operator deployment phải cấp `ConnectionStrings__DefaultConnection` của Company,
`AiContext__BaseUrl` (HTTPS root), `AiContext__AllowedAuthority` (exact host:port),
`AiServiceAuthentication__Issuer`, `Audience`, `KeyId`, `PrivateKeyPem` từ secret store.
AI cấp matching public trust và allowlist `company-membership-service`. Signer dùng
RSA≥2048/RS256/JWT120s, sub=service, jti/iat/nbf/exp; không sid/sst, không user JWT.
Không ghi key/token vào Markdown, source hoặc stdout.

Sau khi inject config, chạy từ repository root:

```powershell
dotnet run --project services/company-membership-service/src/BizConnect.CompanyMembership.API --no-launch-profile -- --sync-ai-context --tenant=<TENANT_UUID> --page=1 --page-size=50 --max-pages=10
```

Không mở HTTP listener. Output `AI_SYNC_OK Sent=N NextPage=DONE` hoặc page tiếp theo;
continue với `--page=<NextPage>`. Size1..100, max-pages1..100, page1..100000. Mỗi tenant
chạy riêng; inactive cũng được gửi để vô hiệu hóa projection cũ. Retry/rebuild bằng
full pass từ page1; duplicate no-op, stale ignored, conflict cùng version dừng an toàn.
Snapshot RepeatableRead mỗi page; commit trước HTTP. Schedule reconciliation theo
freshness deployment; concurrent edits/inserts cần full pass tiếp theo. Đây là sync
nội bộ explicit, không phải durable event publisher hay endpoint dành cho FE.

Development Docker/loopback HTTP chỉ khi `ASPNETCORE_ENVIRONMENT=Development` và
`AiContext__AllowLocalHttp=true`, host phải loopback hoặc alias `ai-service`, authority
vẫn explicit. Production không nhận opt-in này. Certificate validation không bypass.
Missing config/signing key→AI_SYNC_NOT_CONFIGURED; downstream denial/conflict→
AI_SYNC_REJECTED; network→AI_SYNC_UNAVAILABLE; timeout→AI_SYNC_TIMEOUT. Nonzero exit
cần điều tra safe category rồi repeat, không log raw HTTP body/token/exception.

Current full suite21/21 (5 Unit+16 Integration), build0 errors/warnings, no model drift.
Hai workflow mới kiểm bootstrap/privacy/paging/tenant/lifecycle và signed HTTP/allowlist/
missing trust. Existing Phase8 Report5 history không thay đổi.
