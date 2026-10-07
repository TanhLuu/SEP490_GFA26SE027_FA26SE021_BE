# Community & Event — Phase 6 report

Ngày xác minh: **2026-10-06**, Asia/Bangkok. Hoàn thành QR check-in, Attendance và offline
sync; dừng tại Phase 6. Chỉ sửa `services/community-event-service/`, không sửa contracts
hoặc service khác. Baseline đầu phase: **173 tests, 21 tables, 18 internal FKs**.

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest cuối báo cáo so với SHA256 baseline đầu Phase 6. Git working tree vẫn chứa thay đổi Phase 1–5 chưa commit. |
| 2 | 3 entities mới | CheckInToken, Attendance, OfflineCheckInOperation. |
| 3 | Generation/hash | CSPRNG 32 bytes/256-bit; purpose prefix ceci1. + hex; SHA-256 trên decoded random bytes. Persist bytea hash, không plaintext. |
| 4 | Lifecycle | Issue/reissue trả secret một lần, no-store. Reissue revoke predecessors và insert token mới cùng Event transaction. Expiry mặc định EndsAt inclusive; revoke không delete/overwrite history. |
| 5 | QR discrepancy | Registration-scoped token; không Event-level shared QR/table thứ 25. EVENT_QR_MODEL_DECISION_REQUIRED còn mở. |
| 6 | Registration eligibility | CONFIRMED-only; không pending/cancelled/waitlisted/rejected Attendance. Không sửa enum. |
| 7 | Time policy | Online/manual trong [StartsAt, EndsAt], không grace. Event PUBLISHED/OPEN/CLOSED được xét; DRAFT/CANCELLED/COMPLETED deny. |
| 8 | QR flow | Auth trước; validate format -> hash -> indexed lookup -> token/registration/Event/window under Event lock -> Attendance QR. Staff hoặc authenticated owner; token không thay identity. |
| 9 | Manual | Staff CHECKIN permission, đúng tenant; CheckedInByAccountId=current actor. Body không thể spoof operator. QR/OFFLINE_SYNC để null. |
| 10 | Duplicate/concurrency | Event root row lock + unique(EventId, RegistrationId). Duplicate hợp lệ trả original time và duplicate=true. Savepoint recovery chỉ cho đúng Attendance unique constraint. |
| 11 | Offline model | ClientOperationId PK, EventId, RegistrationId, DeviceId, ClientCheckedInAt, server ReceivedAt, Result. Không extra actor/hash/raw payload fields. Single operation/request. |
| 12 | Offline idempotency | Same ID + semantic same payload trả persisted result; changed payload 409. Operation không overwrite. Global PK collision guard; no second Attendance. |
| 13 | Offline time | Accepted ClientCheckedInAt -> Attendance.CheckedInAt; ReceivedAt=server UTC. UTC microsecond normalization để phù hợp PostgreSQL. Không coi client clock là strong trusted time. |
| 14 | Late sync | Conservative reject new operation sau EndsAt/COMPLETED; không unlimited late acceptance. Retry hợp lệ của operation cũ vẫn trả original result. |
| 15 | Cross-method | QR/manual/offline chung lock và unique guard; winner giữ method/time, request sau duplicate nếu vẫn hợp lệ. Không xóa Attendance khi Event cancel. |
| 16 | TENANT/UNIT | AssociationAdmin baseline; CUSTOM TENANT + CHECKIN hoặc ATTENDANCE_READ. UNIT-only management fail closed vì chưa có Event unit owner. BusinessOwner không manual/offline. |
| 17 | Privacy | Management attendance private; participant chỉ own status/token. QR không authentication/company proof. Không contact enrichment, token/hash trong DTO danh sách hoặc Inbox/Outbox/log. |
| 18 | API | 9 operations, bảng bên dưới. Swagger runtime verified; không có repository OpenAPI snapshot riêng. |
| 19 | Migration | **20261006073916_AddCommunityEventCheckIn**; chỉ ba tables mới và checks/indexes/FKs. Không sửa migrations cũ hoặc Event/Registration columns. |
| 20 | Table count | **24**, không tính __EFMigrationsHistory. Không table thứ 25. Model/migration và relational schema verified; PostgreSQL apply chưa verify. |
| 21 | FK count | **5 mới / 23 tổng**; mọi FK nội bộ, delete RESTRICT cho check-in history. |
| 22 | Unit tests added | **8** flow tests. |
| 23 | Integration tests added | **10** flow tests. |
| 24 | Tổng tests mới | **18**, đúng khoảng 15–20. |
| 25 | Final UnitTests | **97/97 PASS** = 89 existing + 8 mới; 0 failed/skipped. |
| 26 | Final IntegrationTests | **94/94 PASS** = 84 existing + 10 mới; 0 failed/skipped. Existing **173**, final **191** tests. |
| 27 | Build/format | Restore/build/format verify PASS, build **0 errors / 0 warnings**; whitespace audit ở cuối verification. |
| 28 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 29 | PostgreSQL | REAL_APPLY, CHECKIN_CONCURRENCY, OFFLINE_IDEMPOTENCY đều NOT_VERIFIED. SQLite không được dùng để claim PostgreSQL PASS. |
| 30 | Performance | QR_PERFORMANCE_ACCEPTANCE = NOT_VERIFIED. Không benchmark/load/p95 claim. |
| 31 | Decisions | Giữ toàn bộ Phase 1–5; QR model, active-token cardinality, time window, offline timestamp và late-sync decisions/policies được ghi rõ. |
| 32 | Deferred | PostgreSQL real apply/races; load/performance; approved late-sync/skew/shared-QR policy; export; AI planning, B2B networking, Notification transport và analytics. Không triển khai phase sau. |

## Token model và authorization

Token gắn RegistrationId; schema không có Event-level QR. Client render QR từ secret
issue response. Prefix case-sensitive, hex decode case-insensitive; không trim whitespace.
Input đúng 70 ký tự, decoded thành 32 bytes rồi SHA-256. Không BCrypt/password hashing
vì secret high-entropy, không phải user password. Hash binary equality có unique index.

Ứng dụng revoke prior unrevoked tokens khi issue/reissue dưới Event lock; lịch sử có
thể có nhiều token. Không unique RegistrationId hoặc filtered index. Issuance trước
StartsAt được phép nếu CONFIRMED/Event eligible và chưa quá EndsAt; default expiry là
EndsAt inclusive. Không có GET secret, không persistence plaintext hoặc secret Outbox.
Participant reissue không replay secret cũ; lost issuance response được xử lý bằng reissue.

JWT authentication/tenant authorization độc lập với QR. Participant chỉ issue/scan own
local AccountId+CompanyId registration; Business khác giữ token cũng không được xem
profile hoặc check-in hộ. Staff có CHECKIN đúng tenant có thể scan/issue/manual/offline.
Manual operator lấy current actor. QR/OFFLINE_SYNC không persist staff ID vì canonical
field dành manual. DeviceId không là credential. Không gọi Company/Billing trong core
path; CONFIRMED registration + validated authentication context là baseline, không đánh
giá lại live membership/company bên ngoài.

Policy đăng ký: **CHECKIN_REGISTRATION_STATUS_POLICY = CONFIRMED_ONLY**. Event PUBLISHED,
OPEN hoặc CLOSED và server time trong [StartsAt, EndsAt] mới cho Attendance. CLOSED là
đóng registration, không đồng nghĩa đóng check-in. CANCELLED/COMPLETED không cho mới;
cancel không delete Attendance/token history. Unknown/revoked/expired token cùng generic
403, malformed format generic 400, không trả token thuộc registration nào.

## Transactions và concurrency

Tái sử dụng Event row FOR UPDATE của Phase 5 để tuần tự hóa issuance/revoke/QR/manual/
offline với Event/Registration cancellation. Không giữ transaction qua network call.
Attendance unique(event_id, registration_id) là final guard, không chỉ application check.

InsertAttendance có savepoint. Chỉ nhận diện đúng PostgreSQL 23505 + constraint
ux_attendances_event_registration, hoặc SQLite unique chính xác hai cột. Khi race unique,
rollback failed insert, detach candidate và đọc winner. Không catch mọi DbUpdateException
thành duplicate. Integration test bypass pre-check để chứng minh actual unique recovery;
lỗi database không liên quan vẫn đi qua error mapping bình thường.

Duplicate hợp lệ trả accepted=true/duplicate=true và CheckedInAt của row đầu. Validation
vẫn xảy ra trước duplicate lookup: expired/revoked token hoặc cancelled Event không
được coi là request hợp lệ chỉ vì Attendance cũ tồn tại. Winner giữ method/operator/time,
không đổi theo request thua cuộc. PostgreSQL race thực tế còn chưa chạy.

Offline Attendance INSERT và Operation INSERT chung outer transaction. ACCEPTED thêm
một Attendance; DUPLICATE chỉ thêm Operation; REJECTED không thêm Attendance. Fault sau
Operation INSERT rollback cả Attendance đã insert trước đó. ClientOperationId PK cùng
semantic comparison bảo vệ retries; exact PK collision map conflict, không overwrite
operation hoặc giả Attendance duplicate.

## Offline semantics và giới hạn schema

API single-operation, không batch không giới hạn. Semantic payload gồm EventId,
RegistrationId, DeviceId nguyên văn và ClientCheckedInAt UTC chuẩn hóa microseconds.
Same operation trả Result/ReceivedAt đã persist, kể cả retry nhiều ngày sau. Khác payload
409; không sửa original row. Structural invalid input vẫn có thể bị reject 400 trước
idempotency lookup, không overwrite history.

**OFFLINE_ATTENDANCE_TIMESTAMP_POLICY**: accepted client timestamp trở thành
Attendance.CheckedInAt; ReceivedAt từ server. Cả client timestamp và server receipt
phải nằm trong Event period hiện tại. Client timestamp không phải bằng chứng thời gian
mạnh. Không có clock-skew setting nên không invent tolerance; future-relative-to-receipt
nhưng vẫn trong Event period chưa bị skew-reject riêng. Microsecond normalization tránh
retry khác nhau chỉ do PostgreSQL timestamp precision/offset representation.

**OFFLINE_LATE_SYNC_DECISION_REQUIRED**: không accept new operation sau EndsAt hoặc
COMPLETED cho tới khi có bounded authoritative late policy. New late operation được
persist REJECTED nếu references/input còn representable; prior-operation retries vẫn
idempotent. Không invent retention/expiry worker.

REJECTED được lưu cho pending/ineligible registration, cancelled/completed Event,
client/server time ngoài window, whitespace device hoặc wrong Event relation tới một
registration tồn tại cùng tenant. Wrong relation chỉ nằm trên REJECTED operation, không
Attendance. Missing/cross-tenant Registration trả 404, không persist FK tới private hoặc
không tồn tại record. Empty IDs/null/oversized device trả 400 vì schema không thể lưu an
toàn; không thêm dead-letter/raw-payload table. Device tối đa 150 ký tự, không persist
staff identity hoặc raw sensitive reason.

## API và privacy

Base `/api/tenants/{tenantId}/events/{eventId}`:

| Method | Suffix | Access |
| --- | --- | --- |
| POST | /registrations/me/checkin-token | Authenticated own registration; no-store receipt |
| POST | /registrations/{registrationId}/checkin-token | CHECKIN staff issuance/reissue |
| POST | /registrations/{registrationId}/checkin-tokens/{tokenId}/revoke | CHECKIN staff, tenant/resource relation |
| POST | /check-in/qr | Token only; staff or authenticated owner |
| POST | /registrations/{registrationId}/check-in/manual | CHECKIN staff; current actor ID |
| POST | /check-in/offline-sync | CHECKIN staff; one operation |
| GET | /attendance | ATTENDANCE_READ; page/method filter |
| GET | /attendance/registrations | ATTENDANCE_READ; registration/check-in state |
| GET | /registrations/me/attendance | Own status only |

Role/permission foundation giữ nguyên: same-tenant Admin baseline; CUSTOM TENANT explicit
permission; UNIT-only fail closed. Không dùng DeviceId hoặc token thay authentication.
Management registration/check-in-state dùng SQL LEFT JOIN/filter/count/offset/limit với
status, checkedIn, accountId, companyId. Page mặc định 1/20, tối đa 100. Không load toàn
bảng rồi paginate memory, không expose private contacts/token/hash/EF entities.

Không có lightweight streaming export/rate-limiter convention trong service để reuse;
export deferred, không thêm ExportPackage/object-storage giả; không dựng distributed
rate limiter riêng. Security/performance verification production còn là công việc sau.

## Verification

Đã chạy từ thư mục service:

```powershell
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-build --logger 'console;verbosity=minimal' --logger 'trx;LogFilePrefix=phase6' --results-directory TestResults
dotnet format BizConnect.CommunityEvent.sln --no-restore --verify-no-changes
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
```

Tất cả PASS; build 0 warnings/errors; 97 unit + 94 integration; không failed/skipped;
no EF drift. Local ignored TRX: phase6_net8.0_20261006144701.trx (unit),
phase6_net8.0_20261006144724.trx (integration). Whitespace audit: PASS (exit 0).

EF CLI không lấy host do thiếu JWT config rồi dùng design-time factory thành công,
exit 0. Không mở/apply PostgreSQL. Các migration Phase 1–5 giữ nguyên SHA256.

POSTGRESQL_REAL_APPLY = **NOT_VERIFIED**

POSTGRESQL_CHECKIN_CONCURRENCY = **NOT_VERIFIED**

POSTGRESQL_OFFLINE_IDEMPOTENCY = **NOT_VERIFIED**

QR_PERFORMANCE_ACCEPTANCE = **NOT_VERIFIED**

Regular SQLite tests là characterization, không phải PostgreSQL race/load acceptance.

8 unit flow: token lifecycle; security/format; eligibility; invalid QR lifetime; methods/
relation/operator; staff/ownership; offline semantic retry; timestamps/completion.
10 integration flow: issuance/rotation/ownership; QR + private lists; invalid tokens;
QR concurrency + actual unique recovery; manual auth/operator; cross-method race/cancel;
offline atomic rollback; concurrent semantic retry/conflict; duplicate/rejected policy;
schema/migration/OpenAPI. Duplicate/unknown-token persistence được chứng minh ở relational
layer, không thêm mock tests mô phỏng lại DB constraints.

Các test cũ giữ business assertions; inventory Phase 1–5 lọc CheckIn namespace/migration
mới, assertion cấm endpoint tương lai chuyển sang AI. Không đổi Survey/Voting/Event
business semantics để phục vụ CheckIn. Không sửa migration lịch sử.

## Decisions và deferred

Giữ toàn bộ Phase 1–5 decisions. Phase 6 ghi:

- EVENT_QR_MODEL_DECISION_REQUIRED.
- ACTIVE_CHECKIN_TOKEN_CARDINALITY_DECISION_REQUIRED.
- CHECKIN_TIME_WINDOW_DECISION_REQUIRED.
- CHECKIN_REGISTRATION_STATUS_POLICY = CONFIRMED_ONLY.
- OFFLINE_ATTENDANCE_TIMESTAMP_POLICY như trên.
- OFFLINE_LATE_SYNC_DECISION_REQUIRED.

Không tự thêm schema để đóng các khoảng trống. PostgreSQL full-24-table apply, real races,
load acceptance, approved late sync/skew/shared QR, export và production transports còn
deferred. Không triển khai AI Event Planning hoặc phase tiếp theo.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Query database service khác? | **KHÔNG**. |
| Cross-database FK? | **KHÔNG**. |
| Đúng 24 business tables? | **CÓ**, model/migration/relational schema; PostgreSQL apply chưa verify. |
| Tạo table thứ 25? | **KHÔNG**. |
| Persist token plaintext? | **KHÔNG**. |
| TokenHash unique? | **CÓ**, database unique index. |
| QR token là authentication identity? | **KHÔNG**; JWT/authz độc lập. |
| Dùng chung Business QR/Event QR? | **KHÔNG**. |
| Hai Attendance hợp lệ cho cùng registration/Event? | Expected **KHÔNG**; local unique/races PASS, PostgreSQL NOT_VERIFIED. |
| Manual ghi authenticated staff AccountId? | **CÓ**, không body actor. |
| ClientOperationId chặn retry duplicate? | **CÓ**, PK + semantic comparison. |
| Offline accepted operation và Attendance cùng transaction? | **CÓ**, failure rollback đã test. |
| Same ID khác payload là valid retry? | **KHÔNG**, conflict/reject, không overwrite. |
| Claim PostgreSQL concurrency PASS chưa chạy thật? | **KHÔNG**. |
| Implement AI Event Planning sớm? | **KHÔNG**. |
| Khoảng 15–20 tests mới? | **CÓ**, đúng **18**, tổng cuối **191**. |

## Phase 6 file manifest

| Status | Path relative to services/community-event-service |
| --- | --- |
| Added | PHASE6-REPORT.md |
| Modified | README.md |
| Added | src/BizConnect.CommunityEvent.API/Controllers/CheckInController.cs |
| Added | src/BizConnect.CommunityEvent.Application/CheckIn/CheckInContracts.cs |
| Added | src/BizConnect.CommunityEvent.Application/CheckIn/CheckInService.cs |
| Modified | src/BizConnect.CommunityEvent.Application/DependencyInjection.cs |
| Added | src/BizConnect.CommunityEvent.Domain/CheckIn/CheckInModels.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/CheckInRepository.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/CheckInConfigurations.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/EventRepository.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261006073916_AddCommunityEventCheckIn.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261006073916_AddCommunityEventCheckIn.Designer.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs |
| Added | tests/BizConnect.CommunityEvent.IntegrationTests/CheckInFlowTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentPersistenceTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/EventFlowTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/SurveyFlowTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs |
| Added | tests/BizConnect.CommunityEvent.UnitTests/CheckInTests.cs |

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
| 20261006065644_AddCommunityEvents.cs | D16839733D805303E71072891BBFE9896F558011AE9C31827AC7FD23046696D5 |
| 20261006065644_AddCommunityEvents.Designer.cs | 33A23C098ACC23E2454B2C9F07CF332C6777AC29B62C813FF6C208C26E02677C |
