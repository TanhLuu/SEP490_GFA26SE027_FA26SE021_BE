# Company & Membership — FE integration

## Phase 8 — identity và security hiện tại

Company kiểm chứng access JWT **RS256** bằng PUBLIC KEY trước khi gọi IAM; exact issuer/audience/kid, typJWT, lifetime/skew30s và UUID sub/sid/sst/jti, iat=nbf/exp. Contract IAM Development dùng issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1: đây là audience IAM đã công bố, không phải audience billing-payment-service và không tự tạo Company audience.

Deployment cung cấp CompanyUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem từ environment/user-secrets/secret store; không copy private IAM key. IamApi__BaseUrl hiện chỉ chấp nhận https://localhost:5100 theo approved destination contract. Missing/invalid public trust→503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; invalid/expired/revoked token→401; IAM timeout/unavailable→503 IAM_DEPENDENCY_UNAVAILABLE, invalid response→503 IAM_INVALID_RESPONSE; role/scope sai→403.

Sau crypto, /api/accounts/me kiểm tra ACTIVE/verified account và accountId khớp JWT; /api/accounts/me/permissions kiểm tra SYSTEM role trong đúng context. IAM thực thi session/stamp/device/MFA/revocation; Company không cache authority và không tự suy ra role/scope từ JWT hoặc X-* headers. AA chỉ own Tenant; BO chỉ own Company; SA không thay AA trong governance. CUSTOM/UNIT deny vì actual catalog chưa công bố delegated Company permission/UNIT-to-Tenant grant.

Kestrel giới hạn body toàn cục 1MiB; business controllers có RequestSizeLimit riêng 65.536 bytes. Vượt giới hạn tương ứng→413 REQUEST_TOO_LARGE, không raw diagnostics. Description/information text≤4000, decision reason≤2000, Company contact value≤500; các giới hạn UUID/enum/version/page≤100/search≤255/hierarchy/UTC hiện có được giữ. Không binary upload, không schema change.

Suite giữ **19 discovered =5 Unit+14 Integration/System**; thêm assertion vào existing workflows, không thêm Fact/Theory. Current fresh Phase8 result/evidence nằm ở test-report §6. HTTPS5102, Development110paths145operations, ProductionSwagger404; Docker app/UID1654/HTTP8080. Controlled AMQPS consumer kiểm tra CA/hostname/ACL; không đánh đồng với external Production deployment.

Real IAM deployment/public trust, external Production AMQPS certificate/credentials/ACL và real MoMo transaction vẫn chưa verified. Company Outbox publisher, renewal/proration/recalculation/refund policy/Event Fee/Platform Subscription vẫn deferred.

**Report 5: canonical source được tổng hợp ở Phase 8; UAT/sign-off `<TBD>`.**


Base Development HTTPS https://localhost:5102; Swagger110 paths/145 operations. [Endpoint inventory và test](COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md). Chỉ gửi Authorization: Bearer <IAM_ACCESS_TOKEN>; không role/account/company/tenant hoặc membership/connected identity headers.

## Actor và dependency

Backend dùng IAM /api/accounts/me để xác nhận signed/live Account, ACTIVE và emailVerifiedAt; /api/accounts/me/permissions để xác nhận SYSTEM SUPER_ADMIN @ PLATFORM, BUSINESS_OWNER @ COMPANY hoặc ASSOCIATION_ADMIN @ TENANT tương ứng route. Không đọc role/scope từ JWT. AA/CUSTOM không edit Company; SA review registrations nhưng không edit normal profile.

Adapter hiện chỉ support approved local https://localhost:5100, certificate validation mặc định, timeout5s, redirects off. Runtime IAM unavailable/unconfigured/invalid evidence503 fail closed; Production authority khác/live deployed E2E NOT VERIFIED. Tests dùng controlled trusted HTTP double, không hướng dẫn bypass. IAM invalid Bearer401, verified-email gate403 nếu IAM cho profile unverified. Đăng ký do Account verified, applicant ID backend resolve; không gửi applicant/reviewer IDs.

## Registration screens

POST /api/business-registrations: taxId, legalName, displayName required; foundedDate, websiteUrl, description, logoObjectKey, companySize optional. companySize null hoặc text≤100; không SMALL/MEDIUM/LARGE enum. Response201 {registration,company}: DRAFT +PENDING_VERIFICATION.

Prefix R=/api/business-registrations/{id}:
GET R, PUT R, POST R/submit, POST R/resubmit, GET R/history, GET/POST R/documents.
PUT R là full editable fields +version=registration.version +companyVersion=company.version. Read own; account khác403.

| Status | Applicant action | SA @ PLATFORM action |
|---|---|---|
| DRAFT | Edit/add metadata/submit | Read, chưa decision |
| SUBMITTED | Read only | Start-review |
| UNDER_REVIEW | Read only | More-info/approve/reject |
| NEED_MORE_INFO | Correct fields/add evidence/resubmit | Read, phải qua resubmit/review mới decision |
| APPROVED | Read final | Read final |
| REJECTED | Read final | Read final |

Prefix A=/api/admin/business-registrations:
GET A?status=&search=&page=1&pageSize=20, GET A/{id}, GET A/{id}/history, GET A/{id}/documents;
POST A/{id}/start-review, /request-more-info, /approve, /reject.
Commands {version}; more-info/reject thêm nonblank reason. Listing pageSize≤100,page≤100000. More-info reason ở history; không có free-text applicant response API.

Initial submittedAt giữ nguyên qua resubmission; history thêm mỗi transition, không overwrite. Registration state/system/reviewer/decision fields không thuộc editable DTO.

Approval: Company ACTIVE/verifiedAt +history+BusinessRegistrationApproved Outbox trong một transaction; no Membership. **UI chỉ nói Company được verified, không nói role provisioning đã hoàn tất.** IAM BUSINESS_OWNER consumer/publisher chưa triển khai. Rejection giữ pending Company/no approval event. Reapplication policy NOT DEFINED, không UI reopen/cooldown tự suy đoán.

## Document metadata

POST R/documents: {version,documentType,fileName,objectKey,contentType,checksumSha256}. Checksum64 hex; timestamp/IDs backend controlled. Chỉ DRAFT/NEED_MORE_INFO; thêm row, không xóa evidence. Không multipart/binary upload/download provider; object storage NOT IMPLEMENTED. Không giả file upload thành công chỉ vì metadata được lưu.

## Owner Company profile

Prefix C=/api/companies/{companyId}:
GET C trả Company/Contacts/Representatives/Industries/ProductsServices/Capabilities/Markets/VisibilityPolicies, gồm private own rows.
PUT C nhận {version,displayName,foundedDate?,websiteUrl?,description?,logoObjectKey?,companySize?}.
**taxId/legalName không owner-editable**, legal re-verification NOT DEFINED; status/verifiedAt/timestamps/IDs cũng không client-set. Unknown fields400.

Resources:
contacts/representatives/markets: GET list,POST create,PUT {id},DELETE {id};
products-services/capabilities: GET,POST,PUT {id},POST {id}/archive;
industries: GET,PUT/DELETE {industryId},chỉ existing catalog;
visibility-policies: GET,PUT/DELETE {PROFILE|CONTACT|PRODUCT_SERVICE|CAPABILITY}.
GET /api/industries?search=&page=&pageSize= chỉ catalog read,empty hợp lệ; không catalog CRUD/seed.

Mọi owner write gồm nested/DELETE cần **Company version**. Child DTO response không có latest Company version: reload GET C sau mutation. Foreign child404, foreign Company403; archived product/capability giữ row và không có client-set lifecycle status. Contact/market/representative/policy/link DELETE là hard delete; no global soft-delete framework.

CompanyRepresentative AccountId chỉ metadata, không role/invitation/staff authority. Phone chỉ contact, không login/SMS/reset identity.

## Visibility / public projection

Level PUBLIC/ASSOCIATION_MEMBERS/CONNECTED_ONLY/PRIVATE.
Create contact/product/capability: explicit level hoặc matching policy; không policy →PRIVATE.
Update omit visibility giữ row hiện tại. Đổi default không rewrite rows. Delete policy: matching default PRIVATE; PROFILE absent không public.

GET C/public-profile anonymous: ACTIVE +explicit PROFILE PUBLIC →200; otherwise404.
Core public DTO chỉ CompanyId/displayName/foundedDate/websiteUrl/description/logoObjectKey/companySize.
PUBLIC contacts, ACTIVE PUBLIC products/capabilities, industries/markets được include; representatives/legal identity/registration/documents/outbox không public.

ASSOCIATION_MEMBERS và CONNECTED_ONLY chưa có trusted Membership/B2B context ở Phase2; FE không được giả headers/query để unlock. **COMPANY DIRECTORY: FOUNDATION /PARTIAL ONLY**, chưa full member-aware directory.

## Membership screens / Phase 3

**AA @đúng TENANT:** catalog prefix /api/association/tenants/{tenantId}; Tier create/list/detail/update/activate/deactivate, descriptive Benefits list/create/update/remove; Requirements INFORMATION/DOCUMENT +isRequired/sortOrder/status. Requirement update/activate/deactivate cần version. Tier/Benefit không có invented version/status/history. Không fee/entitlement tự tạo. SA không AA, CUSTOM/UNIT chưa có verified delegated permission nên403.

**BO @đúng COMPANY ACTIVE:** GET /api/companies/{companyId}/associations/{tenantId}/membership-options trả ACTIVE tiers/benefits/requirements, authoritativeFeeStatus=NOT_YET_INTEGRATED, tenantValidationStatus=NOT_VERIFIED. UI hiện “Phí chưa tích hợp”; không 0/FREE. Platform ref đã audit nhưng chưa có supported Tenant-status consumer contract: không hiển thị “Tenant đã được xác minh ACTIVE”. Không invented validation URL; future supported mandatory adapter unavailable503.

Create POST /api/companies/{companyId}/membership-applications {tenantId,requestedTierId?} →201 {application,company,requestedTier,requirements,documents,informationRequests}; DRAFT. Requested Tier tùy chọn, phải ACTIVE/cùng target Tenant. Backend snapshot tất cả ACTIVE requirements một lần. Requirement definition sửa/deactivate/new chỉ ảnh hưởng hồ sơ tạo sau; FE không sửa snapshot code/name/type/isRequired.

Prefix M=/api/membership-applications/{applicationId}:
- GET M; PUT M {version,requestedTierId?}; chỉ DRAFT/NEED_MORE_INFO.
- GET M/requirements; PUT M/requirements/{applicationRequirementId}/response {version,responseText}; chỉ INFORMATION. Required nonblank trước submit, optional blank không block.
- GET/POST M/documents; PUT M/documents/{documentId}. Body {version,applicationRequirementId?,documentType,fileName,objectKey,checksumSha256}. Linked snapshot phải DOCUMENT cùng application. Extra null link được lưu nhưng không thỏa required DOCUMENT. Metadata only; no contentType/binary/delete API.
- POST M/submit {version}: DRAFT→SUBMITTED; Company still ACTIVE/live owner, valid Tier và required completeness; missing409.
- GET M/information-requests; POST M/information-requests/{requestId}/respond {version,responseMessage}; chỉ NEED_MORE_INFO/OPEN, nonblank.
- POST M/resubmit {version}: completeness lại/no OPEN; RESPONDED→CLOSED +SUBMITTED/latest submittedAt atomically.

`application.version` là token chung cho requestedTier/answer/document/request writes. GET M sau child mutation lấy latest version;409 reload trước khi user quyết định gửi lại. Không auto-replay reviewer decision. Không gửi tenant/company/status/reviewer/submittedBy/approvedTier/snapshot system fields; unknown400.

**AA review:** GET /api/association/tenants/{tenantId}/membership-applications?status=&companyId=&search=&page=&pageSize=; GET /{applicationId}; POST /{applicationId}/request-more-info {version,message}; POST /{applicationId}/reject {version,reason}.
List own Tenant/bounded100; detail basic Company identity/profile/evidence, không PRIVATE contact/representative/B2B. More-info chỉ SUBMITTED→NEED_MORE_INFO +new OPEN row; nhiều round retained. Reject chỉ SUBMITTED, nonblank; Company status không đổi và không tạo Membership.

| Application status | BO action | AA action |
|---|---|---|
| DRAFT | Edit responses/Tier/metadata, submit | Read permitted review view |
| SUBMITTED | Read only | More-info, reject hoặc approve |
| NEED_MORE_INFO | Correct, respond OPEN, resubmit | Read, chờ resubmit |
| REJECTED | Read final | Read final |
| APPROVED | Read final application; không đồng nghĩa ACTIVE Membership | Read result/retry invoice khi eligible |
| WITHDRAWN | Enum reserved | Không working withdraw command |

Approval/retry actions và Phase5 lifecycle có dưới đây; withdraw chưa triển khai. Concurrent same-Tenant applications/request deadline NOT DEFINED; không tự disable tạo hồ sơ hoặc dựng deadline. Exact endpoint inventory: [Swagger guide](COMPANY-MEMBERSHIP-SWAGGER-TEST-GUIDE.md).

## MembershipInvitation screens / Phase 4A

AA prefix I=/api/association/tenants/{tenantId}/membership-invitations: POST {companyId,proposedTierId?,expiresAt?}, GET list/detail, POST /{invitationId}/cancel.
BO prefix B=/api/companies/{companyId}/membership-invitations: GET list/detail, POST /{invitationId}/accept hoặc /decline. Commands không body hoặc {}. List query status/page/pageSize≤100.

Invited target là ACTIVE Company, không email/Account. proposedTierId optional phải ACTIVE/same Tenant; supplied expiresAt phải future UTC, null không có configured expiry. Không tự đặt duration. SA/CUSTOM/UNIT không có invitation-management authority; AA không response thay BO, BO không create/cancel.

Response list/get {invitation,effectiveStatus}; dùng effectiveStatus để ẩn Accept/Decline khi overdue. Stored PENDING có thể effective EXPIRED; GET không ghi DB, command normalize EXPIRED rồi409 INVITATION_EXPIRED. Không timer/backend expiry worker tự tạo.
Accept200 {invitation,application}; application dùng MembershipApplicationView như Phase3, DRAFT với application.invitationId exact. requestedTier copy; ACTIVE requirements snapshot tại accept, không lúc invite. Reload application.version và dùng existing Phase3 editors/submission/more-info flow.
Decline/CANCELLED không application. Repeated/concurrent accept409, không duplicate app; không blind replay command. Company/Tier được kiểm tra lại lúc accept.

invitationId trong application response là read-only provenance. Client không gửi invitationId/status/actor/reviewer/snapshot fields vào mutation; unknown400. Direct DRAFT invitationId=null. Acceptance chưa tạo Membership/IAM grant; phải qua application submission/review approval Phase4B.

Invitation status PENDING→ACCEPTED/DECLINED/CANCELLED/EXPIRED; terminal không response/reopen. Duplicate invitations/competing applications cleanup NOT DEFINED; không tự dedup/cancel.
Approval Tier: requestedTierId !=null thì approvedTierId phải giữ đúng; requested null thì reviewer chọn explicit ACTIVE/same-Tenant approvedTierId. MembershipContact/term/renewal workflow chưa triển khai; DB giữ zero-or-one primary.

Schema aligned32 tables/278 columns/2 migrations; Application nullable invitation link +FK/unique, primary contact partial unique. No new table. Live Tenant status validation NOT VERIFIED, trusted IAM response/scoped authority preserved.

## Error / concurrency handling

| HTTP | FE behavior |
|---|---|
| 400 | Sửa validation/unknown field/enum/version missing/reason blank |
| 401 | Token invalid/expired/revoked hoặc anonymous; dùng flow IAM |
| 403 | Actor/scope/ownership/email không đủ; không retry bằng spoof header |
| 404 | Resource không tồn tại trong route Company được phép hoặc public profile không eligible |
| 409 | Reload latest view; hiển thị lifecycle/unique/concurrency conflict; không blind replay approval |
| 422 | Billing không fulfill original fee obligation; giữ PENDING_FEE, cần kiểm tra rule |
| 503 | IAM/DB/Billing dependency/auth unavailable; không downgrade authority |
| 500 | Safe INTERNAL_ERROR; không SQL/stack trong response |

ProblemDetails có code/traceId; invalid model400 dùng ASP.NET validation ProblemDetails. Một approval request mất response có thể đã commit: GET latest trạng thái trước khi thao tác tiếp; duplicate approval409 không tạo event thứ hai. FE không tự tăng server version/status hoặc coi ACTIVE là role provisioning.

## Membership approval / invoice recovery

AA own TENANT: POST /api/association/tenants/{tenantId}/membership-applications/{applicationId}/approve:
```json
{
  "version": 1,
  "approvedTierId": "<ACTIVE_SAME_TENANT_TIER_UUID>",
  "decisionReason": "Đủ điều kiện",
  "membershipFeeDueAt": "<FUTURE_UTC_TIMESTAMP_Z_OR_+00:00>"
}
```
Due optional khi free, required UTC/future khi Billing có đúng1 applicable rule; UI không tự áp +7/+30 ngày. Fee lookup 0→free ACTIVE;1→paid PENDING_FEE;>1→409 BILLING_POLICY_AMBIGUOUS; auth/outage→503 chưa approve. Price/currency do Billing owns; không gửi amount/currency/invoiceId/paymentStatus/provider.

200 response {application,membership,invoiceProvisioningStatus}. NOT_REQUIRED=free/ACTIVE/null invoice; PROVISIONED=paid/PENDING_FEE/UUID invoice; BILLING_* failure có thể là **local APPROVED/PENDING_FEE đã commit**, invoice null. Không hiển thị toàn bộ approval thất bại hoặc payment thành công. Lost response: reload application và membership, không blind replay approval.

GET /api/association/tenants/{tenantId}/memberships/{membershipId} trả business state/version. POST cùng prefix /{membershipId}/billing-invoice/retry chỉ body {"version":0}; state phải PENDING_FEE+APPROVED+no invoice. Backend dùng original applicationId/tenant/company/tier/dueAt, GET by-source rồi404 mới POST. 200 recovery trả {membership,invoiceProvisioningStatus:"PROVISIONED"};409 conflict không overwrite,422/503 vẫn pending. Nếu original due đã hết hạn mà chưa có invoice, cần điều tra; không cho UI đổi obligation/invoice/due để né conflict.

Chỉ trusted Billing PAID event tương quan đúng mới ACTIVE. Redirect/paymentStatus từ FE không được dùng; non-PAID giữ pending, refund không tự cancel. Invitation trace APPLICATION/applicationId→invitationId giữ nguyên. PENDING_FEE không đủ quyền MemberOffer/ACTIVE-only; MemberOffer API đã triển khai với ACTIVE-only eligibility.

SA/BO/CUSTOM/UNIT không approval/retry; trusted Company service auth đã triển khai, runtime cần external signing/trust config. FE không nhận/gửi service JWT. Delegated CUSTOM chưa verified; broker E2E có kiểm chứng Phase6; real MoMo payment chưa verified.

Persistence **32 business tables/278 columns/2 migrations**; chỉ external billingInvoiceId UUID, no financial engine/Billing DB/cross-DB FK/MoMo credential or network call. Deferred: real MoMo execution, renewal/fee recalculation/refund policy, Event Fee/Platform Subscription, binary storage/member context/legal re-verification.


## Company → Billing runtime trust

Production Company→Billing RS256 signer đã triển khai. Service identity/sub=company-membership-service; audience=billing-payment-service; typ=JWT; kid/issuer lấy external config. Mỗi call chỉ một scope: billing.membership-fee.policy.read, billing.membership-fee.create hoặc billing.membership-fee.read. Không impersonate AA/public ChargeRule API. Default TTL120s, configurable60..300s; iat=nbf, UUID jti, tenant_id; cache thread-safe tối đa32 entries, refresh15s trước expiry, rotate config/kid/key có hiệu lực lần gọi tiếp. Missing/invalid key→503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED, không gửi anonymous.

Deployment cung cấp BillingServiceAuthentication:Issuer, :KeyId, :PrivateKeyPem, :TokenLifetimeSeconds từ secret store/environment, ví dụ tên biến BillingServiceAuthentication__PrivateKeyPem; không đưa giá trị private key vào source/Markdown/log/DB/image. Billing chỉ nhận matching PUBLIC KEY/kid/issuer external. BillingApi:BaseUrl=https://localhost:5105 mặc định approved; deployment khác phải cấu hình cả BillingApi:AllowedAuthority khớp authority HTTPS chính xác. Không redirect/certificate bypass; timeout10s, buffer262144bytes, cancellation. Package mới Microsoft.IdentityModel.JsonWebTokens8.14.0. Ephemeral-key test host kiểm tra wire/trust contract thật; HTTP host chưa chứng minh deployed Billing/MoMo; broker E2E riêng được kiểm chứng trong Phase6.

## Membership management Phase 5

AA SYSTEM @own TENANT quản lý Membership/lifecycle, contacts/tags/unit types/units/participation. BO SYSTEM @own COMPANY chỉ gửi/cancel change requests, đọc Membership/contacts và quản lý offers của mình. SA không thay AA; CUSTOM/UNIT deny vì chưa có delegated permission được xác minh. Tenant/Company lấy từ route và được IAM scope kiểm tra, không tin identity headers.

ACTIVE→SUSPENDED/EXPIRED/CANCELLED là explicit actions {version,reason}; EXPIRED chỉ khi EndsAt có giá trị đã elapsed. PENDING_FEE chỉ trusted PAID handler kích hoạt. BO requests REACTIVATE từ SUSPENDED/EXPIRED; AA approve→ACTIVE giữ term/activation lịch sử (không renewal), CANCELLED không reactivate. LEAVE_ASSOCIATION approved→CANCELLED, không auto-refund/xóa dữ liệu. UPGRADE_TIER/DOWNGRADE_TIER: active different same-Tenant tier; chỉ free→free với billingInvoiceId=null và hai fee-policy lookup=0 được approve hành chính. Có financial dependency→409 FINANCIAL_RECALCULATION_CONTRACT_DEFERRED; request giữ PENDING, không tạo phí/proration từ Company. Không suy ra tier ranking từ tên vì model không có rank.

MembershipContacts tách global CompanyContact; AA CRUD, BO own read. Primary switch atomic qua partial unique index; không overwrite Company master. Tags có BIGINT version, ACTIVE/INACTIVE/search/tenant filter; assignment same Tenant, duplicate idempotent. Unit types linh hoạt, units valid active parent/type, no self/cycle/foreign Tenant; archive giữ rows. Join requires ACTIVE Membership và unit; LEFT giữ current interval, mọi join/leave ghi MembershipHistory để giữ toàn bộ lịch sử rejoin. Nonactive Membership làm participation effectivelyActive=false.

Offers informational, BO own ACTIVE Membership create/update/activate; draft/active update, explicit expire khi ValidTo elapsed, deactivate→ARCHIVED. effectiveVisibility yêu cầu ACTIVE Membership +ACTIVE offer +[ValidFrom,ValidTo); list/get lịch sử vẫn được scoped authorized caller đọc. Không checkout/payment/coupon engine.

Child writes dùng latest Membership.version (contacts/assignment/participation/offers/change requests), tag uses tag.version. PostgreSQL advisory/row locks serialize across instances; stale409, duplicate desired assignment/join không tăng version. UnitType/Unit không có version trong frozen schema: serialized tenant mutations, không giả optimistic version field. No schema change; lifecycle/tier/participation histories append-only.


## FE sequence Phase 5

1. BO GET own memberships; AA GET own Tenant memberships/filter/history. Render actual status; APPROVED application/PENDING_FEE không là ACTIVE.
2. Mutation lấy latest Membership.version; children không có version riêng. 409→reload aggregate/list và người dùng quyết định lại, không blind retry. Tag update lấy tag.version.
3. BO submit change request, lấy requestId; AA review bằng latest parent version/reason. Financial-recalculation409 hiển thị deferred, vẫn PENDING. Không tự swap tier/mark approved. REACTIVATE không mở term renewal.
4. AA primary contact/save tag/units; BO chỉ own contact read, không internal tags/unit admin. Unit/Type schema không có version: backend serialize writes, FE không gửi field giả.
5. BO ACTIVE create offer DRAFT→activate. UI dùng effectivelyVisible trong get/list, không chỉ offer.status; Membership suspended thì visibilityfalse. Deactivate/expire giữ lịch sử. Không checkout flow.
6. Service signing/trust configuration là deployment dependency, không UI input. Không expose JWT/private key/Billing raw error; FE không gọi internal Billing bằng user access token.

## Phase 6 — asynchronous Billing delivery

Billing event transport đã có: persisted Billing Outbox→RabbitMQ→Company transactional Inbox. Invoice provisioned vẫn PENDING_FEE; UI reload/poll scoped Membership GET theo cadence hợp lý và dùng status thực. Chỉ trusted PAID cùng correlation mới ACTIVE; event duplicate không đổi activatedAt hoặc tạo thêm History/Company Outbox. Non-PAID giữ pending, REFUNDED không tự cancel. FE không gọi internal handler, không truy cập broker và không gửi payment status/identity headers để activate.

Health readiness503 khi enabled broker unavailable là dependency outage; liveness vẫn200 và process tự reconnect. Đừng diễn giải APPROVED/Invoice PROVISIONED/redirect từ MoMo là ACTIVE. Không expose broker password/service JWT/exception. RabbitMQ integration verified với actual isolated runtimes; real MoMo transaction/live IAM/external Production broker deployment chưa verified. Company32 tables/278 columns/2 migrations unchanged; renewal/recalculation/refund policy còn deferred. Report 5 đã được tổng hợp trong canonical test source; human sign-off vẫn `<TBD>`.


## P1 discovery APIs

See [Discovery API contract](../../../docs/DISCOVERY-API-CONTRACT.md) for the self-only registration list, Association directory and AA-scoped Company lookup. Normal selectors use server pagination and IDs from responses; existing mutations and IAM role authority are unchanged.
