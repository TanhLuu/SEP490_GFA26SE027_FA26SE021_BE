# Company & Membership — Swagger test guide

## Phase 8 — identity và security hiện tại

Company kiểm chứng access JWT **RS256** bằng PUBLIC KEY trước khi gọi IAM; exact issuer/audience/kid, typJWT, lifetime/skew30s và UUID sub/sid/sst/jti, iat=nbf/exp. Contract IAM Development dùng issuer=https://localhost:5100, audience=bizconnect.local, kid=iam-development-v1: đây là audience IAM đã công bố, không phải audience billing-payment-service và không tự tạo Company audience.

Deployment cung cấp CompanyUserAuthentication__Issuer, __Audience, __KeyId, __PublicKeyPem từ environment/user-secrets/secret store; không copy private IAM key. IamApi__BaseUrl hiện chỉ chấp nhận https://localhost:5100 theo approved destination contract. Missing/invalid public trust→503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED; invalid/expired/revoked token→401; IAM timeout/unavailable→503 IAM_DEPENDENCY_UNAVAILABLE, invalid response→503 IAM_INVALID_RESPONSE; role/scope sai→403.

Sau crypto, /api/accounts/me kiểm tra ACTIVE/verified account và accountId khớp JWT; /api/accounts/me/permissions kiểm tra SYSTEM role trong đúng context. IAM thực thi session/stamp/device/MFA/revocation; Company không cache authority và không tự suy ra role/scope từ JWT hoặc X-* headers. AA chỉ own Tenant; BO chỉ own Company; SA không thay AA trong governance. CUSTOM/UNIT deny vì actual catalog chưa công bố delegated Company permission/UNIT-to-Tenant grant.

Kestrel giới hạn body toàn cục 1MiB; business controllers có RequestSizeLimit riêng 65.536 bytes. Vượt giới hạn tương ứng→413 REQUEST_TOO_LARGE, không raw diagnostics. Description/information text≤4000, decision reason≤2000, Company contact value≤500; các giới hạn UUID/enum/version/page≤100/search≤255/hierarchy/UTC hiện có được giữ. Không binary upload, không schema change.

Suite giữ **19 discovered =5 Unit+14 Integration/System**; thêm assertion vào existing workflows, không thêm Fact/Theory. Current fresh Phase8 result/evidence nằm ở test-report §6. HTTPS5102, Development110paths145operations, ProductionSwagger404; Docker app/UID1654/HTTP8080. Controlled AMQPS consumer kiểm tra CA/hostname/ACL; không đánh đồng với external Production deployment.

Real IAM deployment/public trust, external Production AMQPS certificate/credentials/ACL và real MoMo transaction vẫn chưa verified. Company Outbox publisher, renewal/proration/recalculation/refund policy/Event Fee/Platform Subscription vẫn deferred.

**Report 5: canonical source được tổng hợp ở Phase 8; UAT/sign-off `<TBD>`.**


Development: https://localhost:5300/swagger. JSON: /swagger/v1/swagger.json; **110 paths /145 operations**. /health200 ngoài Swagger. Authorize bằng access token thật của IAM, không role/account/company/tenant headers. Nếu IAM chưa chạy/không xác minh được →503; không bypass.

Automated verification dùng controlled IAM HTTP contract và PostgreSQL thật disposable; kết quả không phải live deployed end-to-end. Owner token chỉ tồn tại sau IAM provisioning riêng; approval Outbox chưa tự cấp token/role.

## Registration: applicant có verified email

Prefix R = /api/business-registrations/{registrationId}.

| API | Cách kiểm tra / kết quả |
|---|---|
| POST /api/business-registrations | Body bên dưới →201 Company pending +registration DRAFT/version0; tax trùng409; email chưa verified403 (IAM thực tế có thể từ chối token401); anonymous401; spoof applicant/status400 |
| GET R | Own200; account khác403; không tồn tại404 |
| PUT R | DRAFT/NEED_MORE_INFO: toàn bộ fields +version +companyVersion →200; stale409; SUBMITTED/UNDER_REVIEW/final409 |
| POST R/submit | {version} DRAFT→SUBMITTED; sai state409 |
| POST R/resubmit | {version} NEED_MORE_INFO→SUBMITTED; sai state409; submitted_at ban đầu giữ nguyên |
| GET R/history | Own200, các transition/reason không mất |
| GET R/documents | Own200, metadata only |
| POST R/documents | Body metadata+registration version →201; chỉ DRAFT/NEED_MORE_INFO; invalid400/stale409; không upload binary/delete |

```json
{
  "taxId": "TEST-COMPANY-001",
  "legalName": "Test Company Legal",
  "displayName": "Test Company",
  "companySize": "Descriptive text"
}
```

PUT R cũng nhận foundedDate, websiteUrl, description, logoObjectKey; companySize null hoặc ≤100. Gửi version của registration và companyVersion của Company từ GET R.

Document body:

```json
{
  "version": 0,
  "documentType": "LEGAL",
  "fileName": "proof.pdf",
  "objectKey": "provided-storage-reference/proof.pdf",
  "contentType": "application/pdf",
  "checksumSha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
}
```

Checksum trên chỉ test placeholder; dùng metadata/hash thật khi tích hợp storage được phê duyệt.

## Super Admin @ PLATFORM

Prefix A = /api/admin/business-registrations.

| API | Cách kiểm tra / kết quả |
|---|---|
| GET A | status/search/page/pageSize; page1..100000,size1..100; SA200, actor khác403 |
| GET A/{id} | Company +registration, SA200 |
| GET A/{id}/history | SA xem lịch sử/reason |
| GET A/{id}/documents | SA xem metadata evidence |
| POST A/{id}/start-review | {version}: SUBMITTED→UNDER_REVIEW; reviewer trusted, chưa final decision |
| POST A/{id}/request-more-info | {version,reason:"Bổ sung hồ sơ"}: UNDER_REVIEW→NEED_MORE_INFO; blank400 |
| POST A/{id}/approve | {version}: UNDER_REVIEW→APPROVED; Company ACTIVE/verifiedAt; history+1 Outbox; duplicate/stale/state sai409 |
| POST A/{id}/reject | {version,reason:"Lý do"}: UNDER_REVIEW→REJECTED; blank400; Company vẫn pending; không approval Outbox/Membership |

Luồng: create→submit→start-review→more-info→edit/add evidence→resubmit→start-review→approve hoặc reject. DRAFT→approve/reject, SUBMITTED→decision, NEED_MORE_INFO→approve đều409. Final states không reopen. Approval luôn ZERO Membership; IAM role provisioning còn deferred.

## Company Owner @ đúng COMPANY

Prefix C = /api/companies/{companyId}. Mọi write nhận **version của Company**, kể cả nested resource. GET C sau write để lấy version mới; child response không tự chứa Company version.

| API | Kiểm tra |
|---|---|
| GET C | Own ACTIVE Company/full resources, gồm PRIVATE; foreign scope403 |
| PUT C | {version,displayName,...profile fields}; taxId/legalName/status/verifiedAt/createdAt/updatedAt/CompanyId400; stale409 |
| GET C/contacts | Full own contacts |
| POST C/contacts | {version,contactType,label?,value,isPrimary,visibilityLevel?} →201 |
| PUT C/contacts/{id} | Fields như create; omit visibility giữ giá trị row hiện tại |
| DELETE C/contacts/{id} | {version}→204, hard delete |
| GET C/representatives | Full metadata |
| POST C/representatives | {version,accountId,fullNameSnapshot,positionTitle?,isPrimary,status:"ACTIVE"}→201; không cấp role |
| PUT C/representatives/{id} | Metadata/status ACTIVE hoặc INACTIVE |
| DELETE C/representatives/{id} | {version}→204 |
| GET C/products-services | Gồm ACTIVE/ARCHIVED |
| POST C/products-services | {version,name,description?,categoryText?,visibilityLevel?}→201 ACTIVE |
| PUT C/products-services/{id} | Fields; không client-set status |
| POST C/products-services/{id}/archive | {version}→200 ARCHIVED, không xóa row |
| GET C/capabilities | Gồm ACTIVE/ARCHIVED |
| POST C/capabilities | {version,name,description,visibilityLevel?}→201 ACTIVE |
| PUT C/capabilities/{id} | Fields; không client-set status |
| POST C/capabilities/{id}/archive | {version}→200 ARCHIVED |
| GET C/markets | Own markets |
| POST C/markets | {version,marketType,marketCode,marketName,isPrimary}→201; duplicate type/code409 |
| PUT C/markets/{id} | Fields/version; foreign child404 |
| DELETE C/markets/{id} | {version}→204 |
| GET C/industries | Linked Industry views |
| PUT C/industries/{industryId} | {version,isPrimary}; catalog existing only; missing404 |
| DELETE C/industries/{industryId} | {version}→204; chỉ bỏ link |
| GET C/visibility-policies | Defaults per resource |
| PUT C/visibility-policies/{resourceType} | {version,visibilityLevel}; upsert; không rewrite children |
| DELETE C/visibility-policies/{resourceType} | {version}→204; absent default PRIVATE, PROFILE không public |
| GET /api/industries | Verified actor; search/page/pageSize bounded; empty catalog hợp lệ; không CRUD/seed |
| GET /api/system/info | System scaffold,200 |

Nested ID của Company khác trong route Company mình →404; route Company khác →403. AA/CUSTOM/Super Admin không quản lý profile; owner không review registrations.

Allowed enums: contactType EMAIL/PHONE/ADDRESS/WEBSITE/OTHER; marketType DOMESTIC_REGION/COUNTRY/EXPORT_MARKET; resourceType PROFILE/CONTACT/PRODUCT_SERVICE/CAPABILITY; visibility PUBLIC/ASSOCIATION_MEMBERS/CONNECTED_ONLY/PRIVATE. Body enum integer/unknown enum/unknown fields →400.

## Anonymous public profile

GET C/public-profile →200 **chỉ ACTIVE + explicit PROFILE PUBLIC**; nếu thiếu/private/nonpublic/pending →404. Chỉ PUBLIC contact +ACTIVE PUBLIC product/capability, industries/markets/core display fields; không representatives/taxId/legalName/registrations/documents/outbox. Không membership/connected headers/query để mở dữ liệu.

New child omit visibility: matching default hoặc PRIVATE; explicit valid visibility thắng default. Update row omit visibility giữ row. ASSOCIATION_MEMBERS/CONNECTED_ONLY lưu được nhưng anonymous không thấy. Directory FOUNDATION/PARTIAL ONLY.


## Membership catalog: ASSOCIATION_ADMIN @ đúng TENANT

Prefix T = /api/association/tenants/{tenantId}/membership-tiers; Q = /api/association/tenants/{tenantId}/membership-requirements.
Chỉ SYSTEM AA đúng TENANT; BO/SA/CUSTOM/UNIT403, anonymous401. Tenant khác403; ID của Tenant khác dưới route Tenant mình404.
Code unique trong Tenant, trùng409; cùng code ở Tenant khác hợp lệ. Không hard-delete Tier/Requirement, không fee/entitlement/IAM grant.

| API | Body / kiểm tra |
|---|---|
| GET T | status=ACTIVE hoặc INACTIVE, page/pageSize; size≤100; invalid400 |
| POST T | {code,name,description?} →201 ACTIVE |
| GET T/{tierId} | Own Tenant200, missing/foreign404 |
| PUT T/{tierId} | {code,name,description?}; updatedAt mới; duplicate code409 |
| POST T/{tierId}/activate | Không body; ACTIVE |
| POST T/{tierId}/deactivate | Không body; INACTIVE; không rewrite hồ sơ cũ |
| GET T/{tierId}/benefits | Descriptive rows, sortOrder |
| POST T/{tierId}/benefits | {benefitName,description?,sortOrder} →201 |
| PUT T/{tierId}/benefits/{benefitId} | Cùng fields; foreign Tier/benefit404 |
| DELETE T/{tierId}/benefits/{benefitId} | →204; không version/status/archive tự tạo |
| GET Q | status/page/pageSize bounded, chỉ own Tenant |
| POST Q | {code,name,description?,requirementType:"INFORMATION" hoặc "DOCUMENT",isRequired,sortOrder} →201 ACTIVE/version0 |
| GET Q/{requirementId} | Own200, foreign404 |
| PUT Q/{requirementId} | Fields như create +version; stale409; không rewrite snapshot |
| POST Q/{requirementId}/activate | {version}; ACTIVE/version+1 |
| POST Q/{requirementId}/deactivate | {version}; INACTIVE/version+1; chỉ loại khỏi snapshot tương lai |

## Membership application: BUSINESS_OWNER @ đúng COMPANY

Prefix C = /api/companies/{companyId}; M = /api/membership-applications/{applicationId}.
Company phải ACTIVE để discover/create/submit/resubmit. IAM scope lấy theo Company thật trong hồ sơ.
Platform ref chưa có supported Tenant validation contract: **NOT_VERIFIED**, không có bằng chứng Tenant tồn tại/ACTIVE; đây là ngoại lệ “where supported” của prompt.
Không fee0/FREE: authoritativeFeeStatus=NOT_YET_INTEGRATED.

| API | Body / kiểm tra |
|---|---|
| GET C/associations/{tenantId}/membership-options | ACTIVE tiers/benefits/requirements; feeStatus và tenantValidationStatus rõ ràng; foreign owner403 |
| POST C/membership-applications | {tenantId,requestedTierId?} →201 DRAFT/version0; snapshot tất cả ACTIVE requirements một lần; Company nonactive409; Tier foreign404/inactive409 |
| GET M | {application,company,requestedTier,requirements,documents,informationRequests}; own200/foreign403 |
| PUT M | {version,requestedTierId?}; chỉ DRAFT/NEED_MORE_INFO; inactive Tier409, stale409 |
| GET M/requirements | Snapshot immutable; definition rename/deactivate không đổi row cũ |
| PUT M/requirements/{applicationRequirementId}/response | {version,responseText}; chỉ INFORMATION; DOCUMENT400; blank required lưu được nhưng submit409 |
| GET M/documents | Metadata only, own scope |
| POST M/documents | Body bên dưới →201; chỉ editable; linked snapshot phải DOCUMENT cùng application |
| PUT M/documents/{documentId} | Cùng body +latest version; foreign document/snapshot404; INFORMATION link400 |
| POST M/submit | {version}; DRAFT→SUBMITTED; required INFO nonblank, required DOC exact linked row; thiếu409 |
| GET M/information-requests | Các vòng OPEN/RESPONDED/CLOSED, không mất history |
| POST M/information-requests/{requestId}/respond | {version,responseMessage:"Đã bổ sung"}; chỉ NEED_MORE_INFO +OPEN; blank400; repeat409 |
| POST M/resubmit | {version}; NEED_MORE_INFO→SUBMITTED; completeness lại +không OPEN; RESPONDED→CLOSED atomically, latest submittedAt |

Document body:
```json
{
  "version": 0,
  "applicationRequirementId": null,
  "documentType": "EVIDENCE",
  "fileName": "proof.pdf",
  "objectKey": "approved-storage-reference/proof.pdf",
  "checksumSha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
}
```
Null applicationRequirementId là extra supporting metadata, không thỏa required DOCUMENT. Không contentType trong Membership document DTO, không binary storage/delete API.
Sau mỗi child mutation, GET M lấy application.version mới; stale409. SUBMITTED/REJECTED không editable.
Unknown system/snapshot/status/tenant/company/reviewer/approvedTier JSON fields400.

## Membership review: ASSOCIATION_ADMIN @ đúng TENANT

Prefix V = /api/association/tenants/{tenantId}/membership-applications.

| API | Body / kiểm tra |
|---|---|
| GET V | status/companyId/search/page/pageSize; own Tenant only, bounded100; foreign Tenant403 |
| GET V/{applicationId} | Basic Company identity/profile +application evidence; không PRIVATE contacts/representatives/B2B |
| POST V/{applicationId}/request-more-info | {version,message:"Cần bổ sung"}; SUBMITTED→NEED_MORE_INFO +OPEN row; blank400; wrong state/stale409 |
| POST V/{applicationId}/reject | {version,reason:"Lý do"}; chỉ SUBMITTED→REJECTED; reviewer/time trusted; Company vẫn ACTIVE, Membership0 |

Luồng: create DRAFT→fill INFO/link DOC→submit→AA more-info→BO correct/respond→resubmit; lặp round rồi reject.
Approval/recovery Phase4B có dưới đây; withdraw chưa có endpoint. Concurrent same-Tenant applications và request deadline **NOT DEFINED**.
CUSTOM delegated membership permission **NOT VERIFIED / DEFERRED**: catalog IAM không có code hợp lệ, không lấy iam.roles.manage làm membership permission.


## MembershipInvitation — Phase 4A

Không phải IAM AccessInvitation; không cấp role/staff và không tạo Membership. Chỉ target Company ACTIVE; proposed Tier tùy chọn, ACTIVE/cùng Tenant. expiresAt nullable; supplied phải tương lai UTC, không default duration. Duplicate PENDING invitations và cleanup competing sources **NOT DEFINED**, không tự merge/cancel.

Prefix I = /api/association/tenants/{tenantId}/membership-invitations (AA SYSTEM own TENANT).
Prefix B = /api/companies/{companyId}/membership-invitations (BO SYSTEM own COMPANY).

| API | Cách kiểm tra / kết quả |
|---|---|
| POST I | {companyId,proposedTierId?,expiresAt?} →201 PENDING; Company thiếu404/nonactive409, Tier foreign404/inactive409, expiry quá khứ400 |
| GET I | status/page/pageSize; own Tenant only, size≤100; invalid400 |
| GET I/{invitationId} | Scoped200; foreign Tenant403 hoặc foreign row dưới own scope404 |
| POST I/{invitationId}/cancel | No body hoặc {}; PENDING→CANCELLED; terminal409; expired normalize EXPIRED +409 |
| GET B | Own Company invitations, status/page/pageSize bounded; foreign Company403 |
| GET B/{invitationId} | Own200; invitation Company khác dưới own route404 |
| POST B/{invitationId}/accept | No body hoặc {}; PENDING→ACCEPTED +one linked DRAFT application +ACTIVE requirement snapshots atomically; duplicate/concurrent409 |
| POST B/{invitationId}/decline | No body hoặc {}; PENDING→DECLINED +trusted responder/time; no application/Membership |

Create example:
```json
{
  "companyId": "<ACTIVE_COMPANY_UUID>",
  "proposedTierId": null,
  "expiresAt": null
}
```

GET/list item trả {invitation,effectiveStatus}. Stored PENDING nhưng past-due có effectiveStatus=EXPIRED; GET không ghi DB. Filter PENDING loại overdue; EXPIRED gồm persisted EXPIRED và overdue PENDING. State-changing accept/decline/cancel normalize overdue sang persisted EXPIRED trong transaction rồi trả409 INVITATION_EXPIRED. Không worker.

Accept response200:
{invitation:{invitation,effectiveStatus},application:{application,company,requestedTier,requirements,documents,informationRequests}}.
application.invitationId đúng invitation UUID, DRAFT/version0, requestedTierId copy, approvedTier/reviewer/submittedAt null.
Company/Tier được kiểm tra lại tại accept. Requirements snapshot tại **accept/application creation**, không tại invitation creation. Sau đó điền/submit/more-info/resubmit/reject bằng API Phase3 với application.version như trước.

Direct application invitationId luôn null. Client gửi invitationId/status/invitedBy/respondedBy/reviewer/snapshot fields qua write DTO →400. AA không accept/decline thay BO; BO không create/cancel; SA/CUSTOM/UNIT không tự có authority. IAM unavailable503, không header workaround.

Traceability sau Phase4B approval: Membership.source_type=APPLICATION; source_id→Application; Application.invitation_id→Invitation. INVITATION enum giữ reserved. Acceptance riêng vẫn chỉ linked DRAFT, không Membership/payment.

## Membership approval / Phase 4B

V=/api/association/tenants/{tenantId}/membership-applications; S=/api/association/tenants/{tenantId}/memberships. Chỉ SYSTEM AA own Tenant; SA/BO/CUSTOM/UNIT403, foreign row404, anonymous/spoof headers401.

| API | Body / các trường hợp |
|---|---|
| POST V/{applicationId}/approve | {version,approvedTierId,decisionReason?,membershipFeeDueAt?}; SUBMITTED/current version, ACTIVE Company/same-Tenant Tier, required INFO/DOC. Sai state/stale/incomplete/existing Membership409; missing Tier400/foreign404/inactive409; requested Tier substitution409; financial/system extra fields400 |
| GET S/{membershipId} | Own business state/version; foreign row404/foreign Tenant403 |
| POST S/{membershipId}/billing-invoice/retry | {version}; PENDING_FEE+APPROVED+invoice null; caller invoiceId/new obligation/due fields400; stale/ineligible409. GET source lookup then404→same original POST;200/201 Billing accepted, Company response200;409 conflict/422 rule race/503 outage sanitized |

Approval200 {application,membership,invoiceProvisioningStatus}: Billing rule0→NOT_REQUIRED/ACTIVE/no invoice/activation timestamps;1→paid;>1→409 BILLING_POLICY_AMBIGUOUS; auth/outage→503 with no local approval. Paid requires caller-supplied future UTC due (null/past/nonUTC400); no hardcoded duration. Successful invoice→PROVISIONED/PENDING_FEE/no activation. Timeout/409/422/auth failure AFTER local commit→200 durable APPROVED/PENDING_FEE/invoice null with safe BILLING_* provisioning status. FE phải đọc business state, không gọi approval lại để recovery.

Billing request backend-only: membershipFeeObligationId=applicationId, tenantId, companyId, membershipTierId, dueAt. Không amount/currency/provider/parties/secret; future renewal cần obligation khác. Original command/due giữ existing Outbox, không whole invoice/price authority. Retry lookup match all correlations/due;409 không overwrite,422 không free, expired original due không auto-renew.

Controlled tests dùng production RS256 signer và Billing-compatible HTTP host: 0/1 policy,409 ambiguous,401/403/503 fail closed, invoice201/200/409/422/recovery; không phải deployed Billing/MoMo proof. Missing runtime key vẫn fail closed; không gọi public user-only ChargeRules.

Không Swagger endpoint để giả payment/broker event. Internal trusted handler billing.invoice.status_changed.v1/version1 kiểm tra invoice/source/application/tenant/company/payer/payee; PAID→ACTIVE +history/Outbox/Inbox PROCESSED atomic. Duplicate không đổi history/timestamps. Wrong type/version/unknown status/correlation→safe FAILED Inbox/no activation; retry failed correlation sau provision được hỗ trợ. PARTIALLY_PAID/ISSUED/OVERDUE/VOID không activate; REFUNDED không auto-cancel. Không free-form status PATCH, payment engine, MoMo callback/network/credentials, Billing DB hoặc cross-DB FK.

Persistence vẫn32 tables/278 columns/2 migrations. Real financial execution, renewal/recalculation/refund policy/Event Fee/Platform Subscription deferred. HISTORY Phase5 controlled78/78 không phải live payment proof; current controlled broker workflows cũng không chứng minh real MoMo payment.

Errors:400 invalid request;401 anonymous/invalid Bearer;403 actor/scope/owner/email không đủ;404 missing permitted resource;409 lifecycle/unique/version conflict;503 IAM/DB dependency; response ProblemDetails/code/traceId, không SQL/token/private values.


## Company → Billing runtime trust

Production Company→Billing RS256 signer đã triển khai. Service identity/sub=company-membership-service; audience=billing-payment-service; typ=JWT; kid/issuer lấy external config. Mỗi call chỉ một scope: billing.membership-fee.policy.read, billing.membership-fee.create hoặc billing.membership-fee.read. Không impersonate AA/public ChargeRule API. Default TTL120s, configurable60..300s; iat=nbf, UUID jti, tenant_id; cache thread-safe tối đa32 entries, refresh15s trước expiry, rotate config/kid/key có hiệu lực lần gọi tiếp. Missing/invalid key→503 BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED, không gửi anonymous.

Deployment cung cấp BillingServiceAuthentication:Issuer, :KeyId, :PrivateKeyPem, :TokenLifetimeSeconds từ secret store/environment, ví dụ tên biến BillingServiceAuthentication__PrivateKeyPem; không đưa giá trị private key vào source/Markdown/log/DB/image. Billing chỉ nhận matching PUBLIC KEY/kid/issuer external. BillingApi:BaseUrl=https://localhost:5600 mặc định approved; deployment khác phải cấu hình cả BillingApi:AllowedAuthority khớp authority HTTPS chính xác. Không redirect/certificate bypass; timeout10s, buffer262144bytes, cancellation. Package mới Microsoft.IdentityModel.JsonWebTokens8.14.0. Ephemeral-key test host kiểm tra wire/trust contract thật; HTTP host chưa chứng minh deployed Billing/MoMo; broker E2E riêng được kiểm chứng trong Phase6.

## Membership management Phase 5

AA SYSTEM @own TENANT quản lý Membership/lifecycle, contacts/tags/unit types/units/participation. BO SYSTEM @own COMPANY chỉ gửi/cancel change requests, đọc Membership/contacts và quản lý offers của mình. SA không thay AA; CUSTOM/UNIT deny vì chưa có delegated permission được xác minh. Tenant/Company lấy từ route và được IAM scope kiểm tra, không tin identity headers.

ACTIVE→SUSPENDED/EXPIRED/CANCELLED là explicit actions {version,reason}; EXPIRED chỉ khi EndsAt có giá trị đã elapsed. PENDING_FEE chỉ trusted PAID handler kích hoạt. BO requests REACTIVATE từ SUSPENDED/EXPIRED; AA approve→ACTIVE giữ term/activation lịch sử (không renewal), CANCELLED không reactivate. LEAVE_ASSOCIATION approved→CANCELLED, không auto-refund/xóa dữ liệu. UPGRADE_TIER/DOWNGRADE_TIER: active different same-Tenant tier; chỉ free→free với billingInvoiceId=null và hai fee-policy lookup=0 được approve hành chính. Có financial dependency→409 FINANCIAL_RECALCULATION_CONTRACT_DEFERRED; request giữ PENDING, không tạo phí/proration từ Company. Không suy ra tier ranking từ tên vì model không có rank.

MembershipContacts tách global CompanyContact; AA CRUD, BO own read. Primary switch atomic qua partial unique index; không overwrite Company master. Tags có BIGINT version, ACTIVE/INACTIVE/search/tenant filter; assignment same Tenant, duplicate idempotent. Unit types linh hoạt, units valid active parent/type, no self/cycle/foreign Tenant; archive giữ rows. Join requires ACTIVE Membership và unit; LEFT giữ current interval, mọi join/leave ghi MembershipHistory để giữ toàn bộ lịch sử rejoin. Nonactive Membership làm participation effectivelyActive=false.

Offers informational, BO own ACTIVE Membership create/update/activate; draft/active update, explicit expire khi ValidTo elapsed, deactivate→ARCHIVED. effectiveVisibility yêu cầu ACTIVE Membership +ACTIVE offer +[ValidFrom,ValidTo); list/get lịch sử vẫn được scoped authorized caller đọc. Không checkout/payment/coupon engine.

Child writes dùng latest Membership.version (contacts/assignment/participation/offers/change requests), tag uses tag.version. PostgreSQL advisory/row locks serialize across instances; stale409, duplicate desired assignment/join không tăng version. UnitType/Unit không có version trong frozen schema: serialized tenant mutations, không giả optimistic version field. No schema change; lifecycle/tier/participation histories append-only.


## Phase 5 endpoint inventory / quick tests

Current Swagger:110 paths/145 operations. Prefix A=/api/association/tenants/{tenantId}; B=/api/companies/{companyId}; M={membershipId}. Existing inventory above remains valid. JSON enum dùng strings; unknown fields400. GET collections page=1&pageSize=20, max100; invalid paging400. Body version phải lấy từ latest aggregate GET; absent400/stale409.

| Routes (append to prefix) | Methods / body | Test ngắn |
|---|---|---|
| A/memberships | GET ?status=ACTIVE&tagId=UUID&page=1&pageSize=20 | AA own list/filter; foreign tag404; wrong role403 |
| A/memberships/M/history | GET | ordered lifecycle/tier/unit audit; foreign parent404 |
| A/memberships/M/suspend, /expire, /cancel | POST {version,reason} | ACTIVE only; expire cần EndsAt elapsed; invalid409; reason400; stale409 |
| B/memberships, B/memberships/M | GET | BO own Company only; wrong Company403 |
| B/memberships/M/change-requests | GET, POST {version,requestType,requestedTierId?,reason} | LEAVE_ASSOCIATION/REACTIVATE/UPGRADE_TIER/DOWNGRADE_TIER; duplicate pending409; invalid/foreign tier400/404 |
| B/memberships/M/change-requests/{requestId} | GET | scoped request detail; foreign row404 |
| B/memberships/M/change-requests/{requestId}/cancel | POST {version} | BO own PENDING only; terminal409 |
| A/memberships/M/change-requests, /{requestId} | GET | AA own read/list |
| A/memberships/M/change-requests/{requestId}/approve, /reject | POST {version,reason} | AA only; BO/SA/CUSTOM/UNIT403; finance dependency409 request stays PENDING; reject preserves Membership |
| A/memberships/M/contacts | GET, POST {version,fullName,accountId?,positionTitle?,email?,phone?,isPrimary} | atomic primary; invalid email400; BO write403 |
| A/memberships/M/contacts/{contactId} | GET, PUT same create body, DELETE {version} | scoped row; stale409; global CompanyContact unchanged |
| B/memberships/M/contacts | GET | BO own read only |
| A/membership-tags | GET ?search=...&status=ACTIVE; POST {name,description?} | AA only; tenant uniqueness409; name max100 |
| A/membership-tags/{tagId} | GET, PUT {version,name,description?} | version is TAG version; foreign404/stale409 |
| A/membership-tags/{tagId}/activate, /deactivate | POST {version} | ACTIVE/INACTIVE only |
| A/memberships/M/tags | GET | AA internal list; BO403 |
| A/memberships/M/tags/{tagId} | PUT/DELETE {version} | parent Membership version; same Tenant; inactive assign409; duplicate no new rows |
| A/unit-types | GET; POST {code,name,description?} | any logical type incl COMMITTEE/NETWORK; tenant unique code409 |
| A/unit-types/{id} | GET, PUT same create body | own Tenant; no fabricated version field |
| A/unit-types/{id}/activate, /deactivate | POST no body | active units using type block deactivate409 |
| A/units | GET; POST {unitTypeId,parentUnitId?,name,description?} | type/parent same Tenant ACTIVE; foreign404 |
| A/units/{id} | GET, PUT same create body | self/cycle409; archived edit409 |
| A/units/{id}/activate, /deactivate, /archive | POST no body | active child/member blocks inactive/archive409; archive terminal |
| A/units/{id}/memberships | GET | current interval +effectivelyActive; historic LEFT retained |
| A/units/{id}/memberships/M/join, /leave | POST {version} | ACTIVE Membership join only; duplicate active idempotent; leave/rejoin histories retained |
| B/memberships/M/offers | GET; POST {version,title,description,validFrom?,validTo?} | BO own ACTIVE creates DRAFT; all other states409 |
| B/memberships/M/offers/{id} | GET, PUT same create body | get {offer,effectivelyVisible}; DRAFT/ACTIVE editable; time UTC/end>start400 |
| B/memberships/M/offers/{id}/activate, /deactivate, /expire | POST {version} | ACTIVE eligibility; scheduled visibilityfalse; deactivate ARCHIVED; expiry ValidTo elapsed |
| A/memberships/M/offers | GET | AA own scoped informational/history read |

Role negative suite: anonymous401; foreign AA/SA/CUSTOM/UNIT/BO on admin families403; foreign child within permitted scope404. No arbitrary Membership status PATCH or manual PENDING_FEE activation. No financial sender/body override endpoints.

## Phase 6 — API inventory và event verification

Business Swagger vẫn **110 paths /145 operations**, HTTPS localhost5102; Development UI/JSON200, Production404. Không thêm public event/send/payment-status API. Health endpoints ngoài business Swagger: `/health` và `/health/live`200 independent; `/health/ready` kiểm tra DB và opt-in RabbitMQ,503 khi broker enabled nhưng unavailable,200 sau reconnect.

Paid approval/invoice201/200 chỉ PENDING_FEE. Reload Membership để thấy ACTIVE sau trusted Billing PAID delivery; FE/Swagger không được gửi giả payment status hoặc claim authority bằng X-Role/X-Service. Non-PAID/REFUNDED không kích hoạt/cancel. Dùng controlled broker workflows để thử PAID/duplicate, invalid producer/version/DLQ, outage/recovery; không đổi actual admin/BO/SA/CUSTOM rules.

RabbitMQ thật và production publisher/consumer có kiểm chứng; **real MoMo payment và external Production broker deployment NOT VERIFIED**. Fresh Phase 8 suite gồm19 workflows; API/broker workflows nằm trong14 Integration, không cộng thêm. Canonical Report 5 source đã finalized; human UAT/sign-off `<TBD>`.
