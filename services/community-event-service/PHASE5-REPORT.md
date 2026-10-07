# Community & Event — Phase 5 report

Ngày xác minh: **2026-10-06**, Asia/Bangkok. Hoàn thành Event, Schedule, Registration và
Event Fee application boundary; dừng tại Phase 5. Chỉ sửa `services/community-event-service/`.
Không sửa source Billing/Company/Membership/IAM/PlatformTenant hoặc contracts của service khác.
Baseline đầu phase: **155 tests, 18 business tables, 16 internal FKs**.

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest cuối báo cáo so với SHA256 baseline đầu Phase 5; Git working tree còn chứa thay đổi Phase 1–4 chưa commit. |
| 2 | 3 entities mới | Event, EventScheduleItem, EventRegistration. |
| 3 | Lifecycle | DRAFT -> PUBLISHED -> OPEN -> CLOSED -> COMPLETED; DRAFT/PUBLISHED/OPEN/CLOSED -> CANCELLED. Không reopen/hard-delete/scheduler. COMPLETE cần now >= EndsAt. |
| 4 | Time/location | StartsAt < EndsAt; registration bounds hợp lệ và không vượt StartsAt; null capacity unlimited, số khác phải >0. Physical và HTTP(S) online information có thể cùng tồn tại, không lưu explicit mode. |
| 5 | Schedule | Aggregate DRAFT replace, item nằm trong Event period, sort by SortOrder/time/id. Freeze từ PUBLISHED; không thêm item Version. Invalid replacement không mất agenda cũ. |
| 6 | Visibility | PUBLIC vẫn authenticated + usable Company; MEMBERS_ONLY thêm active Membership; participant không xem DRAFT. SQL lọc visibility/tenant trước pagination. |
| 7 | TARGETED | Cho phép DRAFT giữ enum; publish/open 409, register 403, participant listing/detail ẩn. Không invent audience/JSON/schema. |
| 8 | Management auth | Same-tenant AssociationAdmin baseline; CUSTOM TENANT + explicit permission; UNIT-only và BusinessOwner management 403. Creator từ current actor. |
| 9 | PUBLIC eligibility | Authenticated account + authoritative usable company representation; không cần Membership; MembershipId persist null. Invalid/inactive company 403, dependency/mismatched context 503. |
| 10 | MEMBERS_ONLY eligibility | Active Membership cùng tenant được boundary resolve; lưu external MembershipId. Không có active Membership thì deny. |
| 11 | Registration lifecycle | Free còn chỗ -> CONFIRMED; paid còn chỗ -> PENDING_PAYMENT; full -> WAITLISTED. CONFIRMED/PENDING_PAYMENT/WAITLISTED có thể CANCELLED theo policy. Không invent reject-management workflow. |
| 12 | Capacity | PostgreSQL Event row FOR UPDATE cho mọi registration/cancel/lifecycle/Billing mutation; đếm occupied rồi insert trong cùng transaction. SQLite concurrent characterization PASS. |
| 13 | Pending capacity | **PENDING_PAYMENT + CONFIRMED đều giữ chỗ**; pending không tự expire. Payment confirmation không tạo thêm occupied seat. Policy conservative được document, chưa có authoritative expiry rule. |
| 14 | Duplicate/concurrency | Unique(EventId, AccountId); concurrent cùng account có một winner, loser 409. Sau cancel vẫn không tạo registration thứ hai. Event/Registration dùng EF Version token hiện hữu. |
| 15 | Billing boundary | IEventFeeConfigurationBoundary validate paid publish, production unavailable ->503. EventFeeHandler là application-only Inbox handler; chưa có transport/publisher/consumer production. Không sửa Billing. |
| 16 | Invoice request | EventFeeInvoiceRequested Outbox cùng transaction với PENDING_PAYMENT row. Payload có stable RegistrationId source/idempotency key, không amount/currency. Waitlist/free không tạo request. |
| 17 | Invoice-created | Validate context, lưu BillingInvoiceId; không confirm. Same invoice/delivery idempotent; late invoice có thể correlate cancelled history, không revive. |
| 18 | Verified-payment | Chỉ handler cho trusted Billing adapter: validate invoice/context/capacity; PENDING_PAYMENT -> CONFIRMED. Inbox và state commit atomic. Same/different delivery ID không lặp transition. |
| 19 | Payment failure | InvoiceRejected/PaymentFailed notices được ghi Inbox, không tự confirm hoặc chuyển REJECTED/PAYMENT_FAILED. Pending giữ nguyên; Billing retry/reconciliation policy còn mở. |
| 20 | Cancellation/refund | Participant cancel trước StartsAt hoặc khi Event đã cancelled, không cancel COMPLETED; Version bắt buộc. Giữ row/invoice/history. Event cancellation giữ registrations. Không refund, không fake cancellation/refund event hoặc auto-promotion. |
| 21 | API | 14 operations ở README và bảng bên dưới. Không mark-paid/QR/attendance endpoints. Swagger runtime được test, không có snapshot OpenAPI riêng trong repo. |
| 22 | Migration | **20261006065644_AddCommunityEvents**; chỉ thêm events/event_schedule_items/event_registrations và keys/checks/indexes. |
| 23 | Business table count | **21**, không tính __EFMigrationsHistory; verified bằng model/migration và relational test schema. Không tuyên bố real PostgreSQL apply. |
| 24 | Internal FK count | **2 mới / 18 tổng**. ScheduleItem -> Event cascade owned agenda; Registration -> Event restrict history. Không external FK. |
| 25 | Phase 5 UnitTests added | **8** flow tests. |
| 26 | Phase 5 IntegrationTests added | **10** flow tests. |
| 27 | Tổng tests mới | **18**, trong khoảng 15–20 yêu cầu. |
| 28 | Final UnitTests | **89/89 PASS** = 81 existing + 8 mới; 0 failed/skipped. |
| 29 | Final IntegrationTests | **84/84 PASS** = 74 existing + 10 mới; 0 failed/skipped. Existing total **155**; final total **173**. |
| 30 | Build/format | Restore PASS; build **0 errors / 0 warnings**. Format/whitespace kết quả final ở verification dưới. |
| 31 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 32 | PostgreSQL | POSTGRESQL_REAL_APPLY = NOT_VERIFIED; POSTGRESQL_EVENT_REGISTRATION_CONCURRENCY = NOT_VERIFIED. Không hard-code credential, không auto-apply. |
| 33 | Decisions | Giữ Phase 1–4; bổ sung/ghi rõ sáu Event decisions bên dưới. Không tự thêm schema để giải quyết. |
| 34 | Deferred Phase 6/later | QR/CheckInToken, Attendance, OfflineCheckInOperation, AI planning, B2B networking, Notification transport; production Company/Billing adapters, refund contract và PostgreSQL verification khi có môi trường. |

## Implementation semantics

PUBLISHED hiển thị nhưng chưa nhận registration; OPEN nhận trong UTC window; CLOSED
đóng registration; COMPLETED management hoàn tất sau EndsAt. DRAFT chỉnh toàn bộ;
từ PUBLISHED mọi config/schedule edit trả 409, vì chưa có approved safe-edit policy.
Không tự đổi capacity/payment/visibility/time khi đã public. Event detail cho management
và participant dùng chung route nhưng authorize theo access khác nhau.

Không có explicit Event mode: venue/address/online URL chỉ là thông tin. Location có
thể bỏ trống; URL nếu có phải HTTP(S). Schedule phải nằm trong Event range; overlap được
phép do chưa có no-overlap policy. Request giới hạn 200 schedule items, Title 250,
VenueName 200, OnlineUrl 1000 ký tự. Schedule-only edit vẫn đánh dấu Event thay đổi để
EF tăng Version, kể cả clock không đổi; không thêm cơ chế concurrency mới.

PUBLIC trong phase này không phải anonymous API: mọi participant cần same-tenant JWT
và authoritative Company context. BusinessOwner không cần management permission;
CUSTOM/AssociationAdmin cần explicit COMMUNITY_EVENT_REGISTER. MEMBERS_ONLY còn cần
active Membership. Participant catalog gồm non-DRAFT visible history; OPEN/window
được kiểm tra riêng lúc register. TARGETED fail closed vì không có canonical audience.

Cancel/read registration cũ kiểm tra same account + verified company, không buộc
Membership vẫn active. Company inactive/unavailable vẫn fail closed. Participant khác
account/company không thể xem registration của người khác.

## Transaction và capacity

Registration resolve context ngoài transaction; sau đó khóa tenant-scoped Event và
kiểm tra trạng thái/window, existing account registration, occupied count, insert row
và Outbox nếu cần. Occupied = CONFIRMED + PENDING_PAYMENT. Không dùng count trong memory
hoặc count ngoài transaction. Cancel/Billing dùng cùng Event lock, nên payment conversion
không âm thầm vượt capacity và registration không chạy qua Event cancellation.

Unique(event_id, account_id) là guard cuối. Duplicate trả 409, kể cả row đã CANCELLED.
Không cho re-register/revive; capacity null unlimited. Waitlist không gửi Billing request;
không tự promote khi seat được giải phóng. Pending giữ chỗ vô thời hạn trong baseline
này cho tới cancellation hoặc policy mới, là giới hạn được công khai chứ không phải
ngầm định rằng Billing đã có timeout workflow.

Version được tăng bởi foundation SaveChanges, giữ EF concurrency predicate. Event
Version không bị tăng giả khi chỉ registration thay đổi. Cancellation nhận Version của
Registration; API mutation Event nhận Event Version. Test có cả stale API request và
hai DbContexts trực tiếp tranh update để kiểm tra EF token, không chỉ pre-check ứng dụng.

## Billing contract và trust boundary

Repository inspection không tìm thấy authoritative pending-seat/refund policy hay
Event Fee transport. Contract v1 ở Application/README là **service-owned proposal** cho
adapter sau này, không tuyên bố Billing Service hiện đã consume được. Provisional
IBillingIntegration Phase 1 không được gọi đồng bộ trong transaction.

Paid publish gọi IEventFeeConfigurationBoundary ngoài transaction, rồi recheck Version
khi lock. False ->409, unavailable ->503. Connector production chưa có thì fail closed;
test fake chỉ nằm trong test project. CommunityEvent không quản amount/currency/rule.

Outgoing EventFeeInvoiceRequested: envelope delivery EventId mới; payload business
EventId, RegistrationId, TenantId, AccountId, CompanyId, OccurredAt, PayloadVersion=1,
SourceReference=RegistrationId, IdempotencyKey=RegistrationId. Retry phải giữ business
reference này; Billing phải deduplicate obligation theo stable key. Outbox stays PENDING
khi chưa có dispatcher, không mark PUBLISHED giả. Fault sau Outbox INSERT rollback cả
Registration và Outbox đã được test.

Incoming EventFeeNotice: IntegrationEventId, Kind, PayloadVersion, TenantId, business
EventId, RegistrationId, AccountId, CompanyId, BillingInvoiceId, OccurredAt. Chỉ future
authenticated/authorized Billing adapter được gọi EventFeeHandler; không có HTTP ingress
cho client tự nhận là Billing. Adapter phải dùng fresh DI scope cho mỗi delivery và
không precommit receipt riêng: handler tự commit Inbox cùng registration mutation.

- InvoiceCreated lưu invoice reference, giữ PENDING_PAYMENT; invoice khác bị reject.
- PaymentVerified đòi invoice đã correlate, cùng context và capacity hợp lệ; mới confirm.
- InvoiceRejected không có invoice ID, giữ pending/cancelled state và processed Inbox
  phục vụ reconciliation; không fallback amount hoặc tự đánh dấu registration REJECTED.
- PaymentFailed cần đúng invoice, không confirm/downgrade hoặc invent status mới.

Out-of-order PaymentVerified trước InvoiceCreated bị conflict và rollback receipt,
cho phép consumer retry sau khi invoice đã correlate. Same message ID phải có cùng
structured payload; khác payload bị conflict. JSON key order/whitespace không làm
duplicate jsonb trở thành message khác. Different delivery IDs cho cùng invoice/payment
không lặp mutation/Version; Inbox PK vẫn bảo vệ collision cross-aggregate.

Late payment sau Event/Registration cancellation không revive; được ghi Inbox cho
Billing reconciliation. Invoice-created sau cancellation có thể lưu reference lịch sử.
Payment sau COMPLETED cần reconciliation, không invent retroactive confirm. Các notice
không tự refund. Refund/cancellation wire contract và operational consumer retry/dead-letter
chưa được triển khai; không có frontend paid flag hoặc mark-paid API.

## Cancellation boundary

Free/paid/waitlisted cancellation giữ RegistrationId, AccountId, CompanyId và invoice
reference, set CancelledAt UTC và tăng Version. Stale/repeated cancel trả 409. Event
cancellation chỉ đổi Event.Status, không bulk xóa/chuyển toàn bộ historical registrations.
Pending invoice request vẫn tồn tại sau cancel để không mất reliable request lịch sử.

Không có approved Billing refund/cancellation contract, nên không tạo refund hoặc event
giả. Paid obligations cần reconciliation ở Billing khi được tích hợp. Không auto-promote
waitlist, không quyết định FCFS/random/admin rule, không auto-expire pending registrations.

## API

Base `/api/tenants/{tenantId}/events`:

| Method | Suffix | Behavior |
| --- | --- | --- |
| POST | collection | Create DRAFT, creator/tenant từ trusted context |
| GET | collection | Management page |
| GET | /{eventId} | Management hoặc authorized participant detail + schedule |
| PUT | /{eventId} | DRAFT replacement, request version + configuration |
| POST | /{eventId}/publish | Version + fee configuration check nếu paid |
| POST | /{eventId}/open | Version, registration enabled |
| POST | /{eventId}/close | Version, registration closed |
| POST | /{eventId}/cancel | Version, preserve history |
| POST | /{eventId}/complete | Version, sau EndsAt |
| GET | /available | Participant-visible SQL-filtered page |
| POST | /{eventId}/registrations | No trusted request body; current participant |
| GET | /{eventId}/registrations/me | Own account/company record |
| POST | /{eventId}/registrations/me/cancel | Registration Version |
| GET | /{eventId}/registrations | Management SQL page + optional status filter |

Không expose EF entities. Không company/account name search khi chưa có safe contract.
Pagination mặc định page=1/pageSize=20, tối đa 100. ProblemDetails: 400 invalid input,
401 unauthenticated, 403 authorization/eligibility, 404 invisible/missing, 409 lifecycle/
stale/duplicate, 503 unavailable boundary, 500 sanitized unexpected failure. No secrets,
SQL hoặc raw Billing errors trong response/log ứng dụng.

## Verification

Đã chạy từ thư mục service:

```powershell
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-build --logger 'console;verbosity=minimal' --logger 'trx;LogFilePrefix=phase5' --results-directory TestResults
dotnet format BizConnect.CommunityEvent.sln --no-restore --verify-no-changes
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
```

Restore/build/tests/drift PASS. Format và whitespace audit: PASS (exit 0).
Build 0 warnings/errors; Unit **89/89**, Integration **84/84**, không skipped.
TRX local ignored: TestResults/phase5_net8.0_20261006140648.trx và
TestResults/phase5_net8.0_20261006140708.trx.

EF CLI thông báo host thiếu JWT configuration rồi dùng design-time factory thành công,
exit 0, không model drift. Không mở kết nối PostgreSQL hay apply migration thật.

**POSTGRESQL_REAL_APPLY = NOT_VERIFIED**

**POSTGRESQL_EVENT_REGISTRATION_CONCURRENCY = NOT_VERIFIED**

SQLite concurrency PASS là characterization của test provider, không phải PostgreSQL
capacity/concurrency PASS. Không hard-code credentials hoặc sửa service khác để chạy test.

Unit mới gộp 8 flow: lifecycle; time/capacity/location; schedule; visibility/eligibility;
registration states; cancel/version; authorization; Billing invoice/payment distinction.
Duplicate account được kiểm tra tại relational integration layer với unique constraint,
không dựng fake unit test bắt chước database.

Integration mới gộp 10 flow: create/update/publish/version/auth; schedule rollback;
PUBLIC/company/privacy; MEMBERS_ONLY/TARGETED/dependency; duplicate concurrent;
capacity concurrent free/paid; paid Outbox atomicity; Billing Inbox idempotency/rollback;
cancellation/history/no-refund/no-promotion; migration/schema/OpenAPI.
Các test Phase 1–4 giữ behavior assertions, chỉ scope inventory cũ bỏ Event mới và
đổi assertion cấm Event endpoint của Phase 4 thành cấm QR/Attendance.

## Documentation decisions

Giữ toàn bộ decisions Phase 1–4 trong README và báo cáo cũ. Phase 5:

- TARGETED_EVENT_AUDIENCE_DECISION_REQUIRED.
- UNIT_EVENT_OWNERSHIP_DECISION_REQUIRED.
- EVENT_MODE_REPRESENTATION_DECISION_REQUIRED.
- EVENT_PENDING_PAYMENT_CAPACITY_DECISION_REQUIRED.
- EVENT_PAYMENT_FAILURE_STATE_DECISION_REQUIRED.
- EVENT_WAITLIST_PROMOTION_DECISION_REQUIRED.

Không thêm audience/unit/mode/financial schema để tự giải quyết. Post-publication edits,
registration re-entry, pending timeout, waitlist promotion và refund integration cần
policy/contract authoritative trước khi mở rộng.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Query database service khác? | **KHÔNG**. |
| Cross-database FK? | **KHÔNG**. |
| Đúng 21 business tables sau Phase 5? | **CÓ**, model/migration và relational schema; real PostgreSQL apply chưa verify. |
| Event lưu fee amount/currency? | **KHÔNG**. |
| BillingInvoiceId là external ID? | **CÓ**, không FK tới Billing. |
| PUBLIC cần authenticated Account + active Company? | **CÓ**. |
| MEMBERS_ONLY cần active Membership? | **CÓ**, authoritative đúng tenant. |
| TARGETED dùng schema tự phát minh? | **KHÔNG**, fail closed. |
| Client tự mark paid? | **KHÔNG**. |
| Invoice-created đồng nghĩa registration đã paid? | **KHÔNG**. |
| Chỉ verified payment trusted Billing mới confirm paid registration? | **CÓ**, qua application handler; production transport chưa nối. |
| Registration + Billing request Outbox cùng transaction? | **CÓ**, rollback được test. |
| Capacity concurrency-safe? | **CÓ** theo implementation/local characterization; không tuyên bố PostgreSQL PASS. |
| Implement QR/Attendance sớm? | **KHÔNG**. |
| Sửa Billing Service? | **KHÔNG**. |
| Phase 5 có khoảng 15–20 tests mới? | **CÓ**, đúng **18**, tổng cuối **173**. |

## Phase 5 file manifest

| Status | Path relative to services/community-event-service |
| --- | --- |
| Added | PHASE5-REPORT.md |
| Modified | README.md |
| Added | src/BizConnect.CommunityEvent.API/Controllers/EventsController.cs |
| Modified | src/BizConnect.CommunityEvent.API/Foundation.cs |
| Modified | src/BizConnect.CommunityEvent.Application/DependencyInjection.cs |
| Added | src/BizConnect.CommunityEvent.Application/Events/EventAccess.cs |
| Added | src/BizConnect.CommunityEvent.Application/Events/EventContracts.cs |
| Added | src/BizConnect.CommunityEvent.Application/Events/EventFeeMessages.cs |
| Added | src/BizConnect.CommunityEvent.Application/Events/EventService.cs |
| Added | src/BizConnect.CommunityEvent.Domain/Events/Event.cs |
| Added | src/BizConnect.CommunityEvent.Domain/Events/EventRegistration.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/EventConfigurations.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/EventRepository.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261006065644_AddCommunityEvents.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261006065644_AddCommunityEvents.Designer.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentPersistenceTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs |
| Added | tests/BizConnect.CommunityEvent.IntegrationTests/EventFlowTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/SurveyFlowTests.cs |
| Added | tests/BizConnect.CommunityEvent.IntegrationTests/TestEventBoundary.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs |
| Added | tests/BizConnect.CommunityEvent.UnitTests/EventTests.cs |

Historical migration SHA256 (all unchanged):

| File | SHA256 |
| --- | --- |
| 20261005150654_AddCommunityEventIntegrationCore.cs | DC6BFBCDC90A86F007E187C4D2495D2AB3BD3C26FC65FC18FA12BB6C6C25A402 |
| 20261005150654_AddCommunityEventIntegrationCore.Designer.cs | 5E8ADB64DC613DCB7F325E182AA12B3248B86D7B00B1A9EA76D61F9000A5F7AB |
| 20261005153834_AddCommunityContent.cs | A8381E63A3A3178DEC70E66167CBFA3DFDC6138391AE03F1191B33AE5005F07C |
| 20261005153834_AddCommunityContent.Designer.cs | AD2A17BF871220B919C7D0F61C64DF737301D27773CA50332EA3479215933CF3 |
| 20261005200225_AddCommunitySurveys.cs | C1D21667135513A93AD5B4D26AC36D6B42FD3D1A671B7537524A9B0D09F534D0 |
| 20261005200225_AddCommunitySurveys.Designer.cs | 7838E972DE236732625B0AAD00C5734D33B382B987CAC87C4B83EB4BC1B32CBA |
| 20261005203814_AddCommunityVoting.cs | 4BA3D01F7A5D952309DB7B7DA901677852ED569CD6991BC9AE2B1F249DF02509 |
| 20261005203814_AddCommunityVoting.Designer.cs | 11FB6AA7D4DF951D98FF6F5325E8C390497964412F7D433EA57AC0BC99CDAE89 |
