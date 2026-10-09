# Billing & Payment — FE Integration

API local Development:https://localhost:5600;Swagger41paths45operations. ProductionSwagger404. Browser chỉ gọi public user APIs bằng IAM access token;không giữ private signing key/serviceJWT/merchant/broker credential,không gọi internal billing APIs hoặc broker.

## Authentication và context

Production adapter kiểm tra RS256 bằng external public trust rồi gọi IAM profile/permissions không cache. Chọn `?iamScopeType=TENANT&iamScopeId=<TenantUUID>` cho AA,`COMPANY/<CompanyUUID>` cho BO,`PLATFORM` (không scopeId) cho SA. Query chỉ chọn context;IAM live response mới cấp quyền. Không tự suy quyền từ JWT role/header. Anonymous/invalid/revoked401;forbidden403;missing trust503 TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED;IAM outage503 IAM_DEPENDENCY_UNAVAILABLE. Không biến503 thành login thành công/quyền miễn phí.

|Actor|Được phép theo scope|Giới hạn|
|---|---|---|
|SYSTEM AA@ownTenant|ChargeRule/Tenant receiving config;own scoped invoice read/admin;pay Tenant-payer subscription;privileged own-Tenant membership/event Refund|Không foreignTenant hoặc global reconciliation/recovery|
|SYSTEM BO@ownCompany|Đọc payment/history/receipt/refund và issue Receipt thuộc Company entitlement;khởi tạo payment Company-payer|Không Invoice catalog/detail/by-source,ChargeRule/config/refund administration/global operations|
|SYSTEM SA@Platform|MOMO catalog/scoped financial read;Refund administration cho Platform subscription;global reconciliation/recovery|Không giả làm AA quản lý Tenant ChargeRule;payment initiation vẫn yêu cầu đúng payer|
|CUSTOM/UNIT|Không có Billing financial delegation đã xác minh|Không bật nút dựa vào permission tự khai báo/header|

## Luồng chính

1 Company backend gọi trusted fee policy;response200 `feeRequired=false` mới là free. >1rule409,auth/network503 và create422 không phải free. Internal policy/input chỉTenant+tier,không trả giá/credential.
2 Khi cần phí,Company gửi5fields `membershipFeeObligationId,tenantId,companyId,membershipTierId,dueAt`;Billing resolve server price và parties. FE không gọi internal endpoint hoặc nhập amount/currency/party. New201/retry200;same source immutable;conflict409.
3 Invoice catalog/detail/by-source chỉAA ownTenant hoặcSA Platform;BO nhận invoiceId từ Company workflow và dùng PaymentIntent/history/Receipt APIs theo entitlement. AA/SA đọc snapshot,totalAmount,paidAmount,status,version. Issue/void/mark-overdue chỉAA ownTenant và state hợp lệ;dùng version hiện tại,409 thì reload. Không dùng UI để đặt PAID/PARTIALLY_PAID/REFUNDED.
4 POST /api/billing/invoices/{invoiceId}/payment-intents với `{ "clientRequestId":"<UUID>" }`. Giữ UUID cho cùng một logical initiation khi retry. Backend lấy remainingVND integer1000..50000000 và destination;không cho user chọn partial amount/provider/sender. Company payer chỉBOđúngCompany;Tenant payer chỉAAđúngTenant.
5 Chỉ mở HTTPS payUrl đã được backend trả. Browser redirect không chứng minh PAID. GET PaymentIntent (Invoice APIs chỉAA/SA) và POST /payment-intents/{id}/refresh để reconcile qua Query;kết quả uncertain giữ pending,không tự gọi Create mới.
6 Verified signed IPN hoặc validatedTLS+correlated Query mới cập nhật money atomically. Partial fixture regression200000/500000→PARTIALLY_PAID;next intent300000→PAID;đây không phải live Sandbox. Duplicate/race không tăng paidAmount lần hai.
7 GET transactions/receipts/refunds theo entitlement. POST correlated successful transaction/receipt tạo một immutable Receipt;objectKey có thểnull,không hiển thị giả PDF. Refund request `{ "refundId":"<UUID>","amount":1000,"reason":"<business reason>" }` chỉ privileged AA/SA hợp lệ;dùng cùng refundId khi retry. REQUESTED→APPROVED→PROCESSING→SUCCEEDED hoặc failure/reject. Timeout→refresh cùng provider identity;không blind execute lại. Partial refund giữ invoice status;fullREFUNDED;paidAmount là gross collection,originalPAYMENT/Receipt không sửa.
8 SA global reconciliation query-only:OPEN/NEED_REVIEW cần trạng thái rõ ràng,không coi là refund/payment repair thành công. ReminderTRIGGERED=Outboxenqueue;PUBLISHED=brokerconfirmed,rather than email/SMS delivered.

## Async và lỗi

Current Billing→RabbitMQ→read-only Company Inbox PAID→MembershipACTIVE,duplicate and commit-before-ACK được kiểm chứng controlled E2E. FE đọc/poll state authoritative từ từng service;không tựactivate Membership và không publish event. Outbox at-least-once,sameUUIDretry;không tạo payment mới chỉ vì broker retry. Broker outage:liveness200/readiness503→200 khi recover.

Dùng ProblemDetails.code để xử lý,không hiển thị raw providerexception.400invalidbody/unknownfields/query;401reauth;403disableforbiddenaction;404notfound;409reload/conflict;422business/config/amountunavailable;502/503dependency/unconfigured có retry có kiểm soát,không assume free/paid. Không log access token,signature,credential,responsewholepayload hoặc secretReference material.

Production IAM adapter có thật nhưng public trust/endpoint deployment vẫn external;controlled test không chứng minh real IAM/provider availability. **MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.** UAT,Notification delivery,ReceiptPDF và production deployment chưa xác minh. [Master current result](testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md).