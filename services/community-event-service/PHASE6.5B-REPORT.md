# Community & Event — Phase 6.5B report

Ngày xác minh: **2026-10-06**, Asia/Bangkok. Hoàn thành ONLY Phase 6.5B;
không tiếp tục 6.5C. Thay đổi chỉ trong `services/community-event-service/`.

Baseline Phase 6.5A: **104 Unit + 100 Integration = 204 PASS**.
Final: **110 Unit + 106 Integration = 216 PASS**, 0 failed, 0 skipped.
Đối chiếu tên từng test trong TRX Phase 6.5A với Phase 6.5B xác nhận
đủ **204 regression cases cũ vẫn tồn tại và PASS**; thêm **12 tests**.

## Báo cáo theo yêu cầu

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest 58 paths cuối báo cáo, so với SHA256 baseline đầu Phase 6.5B. Các phase trước vẫn trong working tree; không suy ra delta phase này từ toàn bộ git diff. |
| 2 | Voting Commands | 7: Create, Update, Open, Close, Cancel, PublishResults, CastVote. |
| 3 | Voting Queries | 6: Get, List, Available, Participation, Results, PublishedResults. |
| 4 | Event Commands | 7: Create, Update, Publish, Open, Close, Cancel, Complete. |
| 5 | Event Queries | GetEvent, GetEvents, GetAvailableEvents; giữ management/participant visibility và pagination. |
| 6 | Registration | RegisterForEventCommand, CancelEventRegistrationCommand; GetEventRegistrationsQuery, GetMyEventRegistrationQuery. |
| 7 | Billing Commands | HandleEventFeeInvoiceCreated, HandleEventFeePaymentVerified, HandleEventFeeInvoiceRejected, HandleEventFeePaymentFailed. Chỉ bốn notice kinds đã có. |
| 8 | Check-in Commands | IssueCheckInToken, RevokeCheckInToken, QrCheckIn, ManualCheckIn, SyncOfflineCheckIn. Issue dùng chung command cho owner/staff endpoints vốn đã tồn tại. |
| 9 | Attendance Queries | GetEventAttendanceQuery, GetMyAttendanceQuery, GetCheckInRegistrationsQuery. |
| 10 | Controllers | VotingSessionsController, EventsController, CheckInController chỉ inject ISender. Cùng bốn controllers Phase 6.5A: toàn bộ 7 business controllers đi qua MediatR. SystemController chỉ trả metadata, không orchestration. |
| 11 | Removed services | VotingService, EventService, CheckInService; xóa class EventFeeHandler khỏi EventFeeMessages.cs. Không facade chuyển tiếp hoặc duplicate business path. |
| 12 | Retained services | VotingAccess, EventAccess, CheckInAccess, boundary abstractions, repositories và domain/application policies vẫn dùng lại vì responsibility riêng. |
| 13 | Shared components | Tách CheckInAccess khỏi file service; AttendanceRecorder dùng chung QR/manual/offline; EventFeeInboxProcessor dùng chung envelope validation/Inbox transaction, còn business effect nằm trong từng Billing handler. Giữ VotingResultCalculator, CheckInSecrets, CheckInPolicy, EventFeeMessages. |
| 14 | Transactions | Không nested Send/handler calls. Open Voting, CastVote, paid registration, Billing Inbox + state, offline operation + Attendance vẫn mỗi use case một transaction. |
| 15 | Voting concurrency | Giữ root row lock; cast dùng atomic conditional participation update + Ballot insert; không identity trên Ballot. |
| 16 | Capacity | Đếm capacity bên trong Event lock; CONFIRMED và PENDING_PAYMENT giữ chỗ; full capacity tạo WAITLISTED như baseline. |
| 17 | Billing semantics | Invoice-created chỉ ghi BillingInvoiceId. Chỉ payment-verified matching invoice mới confirm; Inbox dedup + same-payload checks giữ nguyên. Failed/rejected không thêm transition/refund mới. |
| 18 | Attendance duplicates | Giữ unique(EventId, RegistrationId), Event root lock và InsertAttendanceAsync duplicate recovery của repository. Không pre-check-only protection. |
| 19 | Offline idempotency | Same ClientOperationId/payload trả receipt cũ; changed payload conflict; ACCEPTED/DUPLICATE/REJECTED persist như trước. New late sync sau EndsAt vẫn REJECTED. |
| 20 | Authorization | Handlers gọi existing access components; actor từ ICurrentActor. Route/body không trở thành trusted identity. Billing không có public ingress. |
| 21 | Pipeline/security | Reuse MediatR 12.5.0 setup một lần từ Phase 6.5A; không thêm package/behavior/retry/notification. Không request/response payload logging. DispatchProbe chỉ trong tests, ghi type name và token cancellation. |
| 22 | Cancellation | Mọi handler nhận CT, chuyển xuống access/boundaries/repositories; callbacks capture cùng CT. Controller Send và trusted integration test ingress truyền CT. Không CancellationToken.None trong production flows. |
| 23 | Tests added | 6 unit + 6 integration = 12, không tạo test riêng từng handler. |
| 24 | UnitTests | **110/110 PASS**, baseline 104 + 6. |
| 25 | IntegrationTests | **106/106 PASS**, baseline 100 + 6. |
| 26 | Restore/build | PASS; build **0 warnings / 0 errors**. |
| 27 | Format | dotnet format --verify-no-changes PASS; git diff --check PASS. |
| 28 | EF drift | PASS, No changes have been made to the model since the last migration. |
| 29 | Migration created? | **NO**; model/mappings/migrations/snapshot không đổi. Vẫn 24 business tables, 23 internal FKs. |
| 30 | API contract changed? | **NO**; full runtime OpenAPI fingerprint giữ nguyên, endpoints/DTOs/status semantics regression PASS. |
| 31 | Business behavior changed? | **NO**; lifecycle, authorization, concurrency strategy, privacy, capacity, paid flow và offline policy giữ nguyên. Results query bỏ SaveChanges để không flush unrelated writes, vẫn giữ snapshot root lock. |
| 32 | Remaining CQRS cleanup | Không còn business endpoint gọi old orchestration service. Production Billing transport/authenticated envelope mapping vẫn deferred từ baseline, không dựng connector giả. PostgreSQL concurrency chưa verify. Không làm 6.5C. |

## Commands và Queries

Mỗi use case có request/handler trong
`Application/{Voting,Events,CheckIn}/{Commands,Queries}/{UseCase}/`.
Tổng mới **39 request/handler pairs**; cùng Phase 6.5A là **63**.
Application không reference ASP.NET, API, EF implementation hoặc Infrastructure.

**Voting commands:** `CreateVotingSessionCommand`, `UpdateVotingSessionCommand`, `OpenVotingSessionCommand`, `CloseVotingSessionCommand`, `CancelVotingSessionCommand`, `PublishVotingResultsCommand`, `CastVoteCommand`.

**Voting queries:** `GetVotingSessionQuery`, `GetVotingSessionsQuery`, `GetAvailableVotingSessionsQuery`, `GetVotingParticipationQuery`, `GetVotingResultsQuery`, `GetPublishedVotingResultsQuery`.

**Event/registration commands:** `CreateEventCommand`, `UpdateEventCommand`, `PublishEventCommand`, `OpenEventCommand`, `CloseEventCommand`, `CancelEventCommand`, `CompleteEventCommand`, `RegisterForEventCommand`, `CancelEventRegistrationCommand`.

**Event/registration queries:** `GetEventQuery`, `GetEventsQuery`, `GetAvailableEventsQuery`, `GetMyEventRegistrationQuery`, `GetEventRegistrationsQuery`.

**Billing commands:** `HandleEventFeeInvoiceCreatedCommand`,
`HandleEventFeePaymentVerifiedCommand`, `HandleEventFeeInvoiceRejectedCommand`,
`HandleEventFeePaymentFailedCommand`.

**Check-in commands:** `IssueCheckInTokenCommand`, `RevokeCheckInTokenCommand`, `QrCheckInCommand`, `ManualCheckInCommand`, `SyncOfflineCheckInCommand`.

**Attendance/check-in queries:** `GetMyAttendanceQuery`, `GetEventAttendanceQuery`, `GetCheckInRegistrationsQuery`.

GetCheckInRegistrationsQuery Account/Company values là management search filters của
endpoint cũ; không dùng làm trusted operator/participant identity. Manual CheckedInByAccountId
vẫn từ ICurrentActor. Billing notice identities là integration contract yêu cầu authenticated
transport, không nhận từ public HTTP body.

## Transaction và privacy audit

**Voting:** management permission/feature gate trước eligibility call. Open kiểm tra DRAFT,
chụp cấu hình để phát hiện concurrent edit, resolve membership IDs ngoài transaction, loại
duplicate, rồi khóa root/recheck và lưu snapshot cùng OPEN. Repository vẫn tạo
VoteEligibility và VoteParticipation trong transaction đó. Cast resolve membership ngoài
transaction, sau đó khóa session, atomic update HasVoted/VotedAt với điều kiện chưa vote,
thêm Ballot rồi commit. Không thêm AccountId/CompanyId/MembershipId vào Ballot;
results không join identity với option. Participation chỉ có eligibility/HasVoted và public
questionnaire options, không selected option của membership.

**Voting results:** WithReadLockAsync dùng cùng root locking và aggregate reads với write
path, nhưng không gọi SaveChanges. Test xác nhận results không flush pending tracked
ContentCategory ngoài use case. Query bình thường không mutate domain, append Outbox
hoặc đổi status.

**Event/registration:** publish gọi Billing fee configuration trước transaction, khóa lại
và kiểm tra Version. Những transition khác vẫn same domain Transition rules. Schedule
giữ cùng aggregate update. Register resolve trusted context trước lock; eligibility,
registration-open, duplicate account, occupied count, insert và invoice-request Outbox đều
ở Event transaction. PUBLIC cần authenticated account + active company; MEMBERS_ONLY
cần thêm active membership đúng tenant; TARGETED fail closed. Free => CONFIRMED, không
BillingInvoiceId/Outbox invoice request; paid => PENDING_PAYMENT và reserve capacity.
Cancellation vẫn Version check, CANCELLED/CancelledAt, không hard delete/refund.

**Billing:** EventFeeInboxProcessor giữ envelope syntax validation, Event lock, Inbox
duplicate payload/context checks, registration/payment-required/identity correlation,
business callback và processed Inbox append cùng transaction. Mỗi command còn kiểm tra
notice.Kind khớp command type, tránh đưa InvoiceCreated vào PaymentVerified handler.
Invoice-created không confirm. Verified chỉ confirm matching persisted invoice; cancelled
registration/event không được hồi sinh. InvoiceRejected/PaymentFailed giữ policy hiện có.
Không có production broker consumer trước phase này nên không có transport adapter cũ để
đổi. Không thêm consumer giả hay public mark-paid endpoint. Future authenticated Billing
consumer phải deserialize/validate envelope, map sang EventFeeNotice + đúng command và
`ISender.Send(command, cancellationToken)`; MediatR không tự xác thực nguồn message.
EventFlowTests ingress helper hiện dispatch qua ISender thay cho EventFeeHandler.

**Check-in:** token issuance/revocation và Attendance operations vẫn Event root lock.
Token dùng secure random + hash-only persistence, plaintext chỉ trả receipt, endpoint
no-store vẫn nguyên. Qr hash/lookup/expiry/revoke/ownership/Event/registration/time checks
được giữ; AttendanceRecorder dùng domain Attendance.Create trước duplicate lookup và
repository insert. DB unique constraint/recovery giữ nguyên. Manual staff scope/permission
và trusted operator giữ nguyên. Offline normalizes client time như trước, kiểm tra prior
operation trước late-sync rules; attendance và operation cùng commit, duplicate không
thêm attendance, rejected giữ result và không attendance.

Không có handler inject ISender/IMediator hay handler khác; không trực tiếp gọi Handle
trong production orchestration. Không tạo handler inheritance, generic transaction/retry
behavior hoặc nested transactions mới.

## Test evidence

Sáu unit tests trong RemainingCqrsHandlerTests:

- OpenVoting: đúng sequence gate/read/eligibility/lock/snapshot/commit, distinct IDs,
  cancellation và wrong tenant denied.
- CastVote: resolved membership, một locked repository operation, repeated cast conflict,
  ballot schema không có identity.
- Register: free/paid/capacity, trusted account/company, paid Outbox cùng lock,
  pending giữ chỗ cho account kế tiếp.
- Billing: command-kind mismatch không thể confirm; invoice-created vẫn pending,
  verified confirm, Inbox duplicate không apply lần hai; cancellation.
- QR: hash lookup, token validation, một attendance và duplicate receipt, revoked denied.
- Offline: accepted operation/attendance cùng lock, same payload idempotent, changed
  payload conflict, old retry sau event end vẫn idempotent, new late request rejected.

Các memory doubles chỉ chứng minh application orchestration/lock scope; không được dùng
để claim database rollback/concurrency.

Sáu integration tests trong RemainingCqrsDispatchTests:

- Architecture cho cả 7 business controllers và 63 handlers; no ASP.NET/EF/API/Infra
  dependency trong Application, no old services, no handler-to-handler/nested sender.
- Voting HTTP dispatch, snapshot/participation/ballot persistence, duplicate vote conflict,
  results aggregation và query không flush tracked writes.
- Paid registration HTTP dispatch: injected failure sau Outbox INSERT rollback toàn bộ,
  retry tạo PENDING_PAYMENT và account khác WAITLISTED.
- Trusted Billing ISender dispatch: invoice-created != confirmed, failure sau Inbox INSERT
  rollback confirmation, verified retry + delivery duplicate giữ một effect.
- QR HTTP dispatch/no-store/hash-only persistence; manual retry giữ một Attendance.
- Offline HTTP dispatch: failure sau operation INSERT rollback Attendance, retries/conflict
  và late-sync semantics nguyên vẹn.

Boundary wrappers trong integration tests xác nhận eligibility, participant resolution và
fee configuration không có DB CurrentTransaction. Existing regression còn cover schema,
privacy, authorization, optimistic versions và relational races trên test provider.
CqrsDispatchTests cũ chỉ đổi filter architecture count sang Content/Survey (24 pairs)
đúng phạm vi Phase 6.5A; test architecture mới cover toàn bộ 63. Không xóa baseline test.

Runtime OpenAPI SHA256 không đổi:
`8DC883C46025AA5EBFF921EA3CC48D0A72A05FF88ABFF01E9B78FDCA44366011`.
Không sửa DTO HTTP, routes, verbs, cache attributes hoặc exception middleware.

Lệnh đã chạy từ workspace root:

```powershell
dotnet restore services/community-event-service/BizConnect.CommunityEvent.sln
dotnet build services/community-event-service/BizConnect.CommunityEvent.sln --no-restore
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln --no-build --no-restore --logger "trx;LogFilePrefix=phase65b"
dotnet format services/community-event-service/BizConnect.CommunityEvent.sln --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure --startup-project services/community-event-service/src/BizConnect.CommunityEvent.API --no-build
```

TRX (generated/ignored): UnitTests/TestResults/phase65b_net8.0_20261006201425.trx;
IntegrationTests/TestResults/phase65b_net8.0_20261006201519.trx.
EF host báo thiếu JWT config rồi dùng design-time factory; exit 0, không model drift.
Không hard-code DB credentials hoặc thay startup security để kiểm chứng.
85 baseline files thuộc Domain, mappings/migrations, DbContext, Content/Survey production,
EventRepository/CheckInRepository, Program và project files giữ nguyên SHA256.
Schema regression xác nhận **24 business tables / 23 internal FKs**, không cross-database FK.

**PostgreSQL concurrency: NOT_VERIFIED**, đúng phạm vi yêu cầu. Relational tests chạy
SQLite; Npgsql model/drift verification không mở live PostgreSQL connection.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Voting controllers dùng ISender? | CÓ |
| Event controllers dùng ISender? | CÓ |
| Check-in controllers dùng ISender? | CÓ |
| Commands/Queries/Handlers nằm Application? | CÓ |
| Application phụ thuộc ASP.NET? | KHÔNG |
| Open Voting bị chia thành nhiều Commands làm mất transaction? | KHÔNG |
| Cast Participation + Ballot vẫn atomic? | CÓ |
| Ballot bị thêm identity? | KHÔNG |
| Paid registration PENDING_PAYMENT trước verified payment? | CÓ |
| PENDING_PAYMENT vẫn giữ chỗ? | CÓ |
| Invoice-created confirm registration? | KHÔNG |
| Trusted verified-payment handler mới confirm paid registration? | CÓ |
| QR plaintext bị log/persist? | KHÔNG |
| Attendance unique invariant giữ nguyên? | CÓ |
| Offline ClientOperationId idempotency giữ nguyên? | CÓ |
| Đổi late-sync policy? | KHÔNG |
| Tạo migration? | KHÔNG |
| Đổi schema? | KHÔNG |
| Đổi API contract? | KHÔNG |
| Đổi business rules? | KHÔNG |

## Files changed

Paths tương đối từ `services/community-event-service/`.

### Added

- `PHASE6.5B-REPORT.md`
- `src/BizConnect.CommunityEvent.Application/CheckIn/AttendanceRecorder.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/CheckInAccess.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/IssueCheckInToken/IssueCheckInTokenCommand.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/ManualCheckIn/ManualCheckInCommand.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/QrCheckIn/QrCheckInCommand.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/RevokeCheckInToken/RevokeCheckInTokenCommand.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Commands/SyncOfflineCheckIn/SyncOfflineCheckInCommand.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Queries/GetCheckInRegistrations/GetCheckInRegistrationsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Queries/GetEventAttendance/GetEventAttendanceQuery.cs`
- `src/BizConnect.CommunityEvent.Application/CheckIn/Queries/GetMyAttendance/GetMyAttendanceQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CancelEvent/CancelEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CancelEventRegistration/CancelEventRegistrationCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CloseEvent/CloseEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CompleteEvent/CompleteEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/CreateEvent/CreateEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/HandleEventFeeInvoiceCreated/HandleEventFeeInvoiceCreatedCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/HandleEventFeeInvoiceRejected/HandleEventFeeInvoiceRejectedCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/HandleEventFeePaymentFailed/HandleEventFeePaymentFailedCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/HandleEventFeePaymentVerified/HandleEventFeePaymentVerifiedCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/OpenEvent/OpenEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/PublishEvent/PublishEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/RegisterForEvent/RegisterForEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Commands/UpdateEvent/UpdateEventCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Events/EventFeeInboxProcessor.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Queries/GetAvailableEvents/GetAvailableEventsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Queries/GetEvent/GetEventQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Queries/GetEventRegistrations/GetEventRegistrationsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Queries/GetEvents/GetEventsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Events/Queries/GetMyEventRegistration/GetMyEventRegistrationQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/CancelVotingSession/CancelVotingSessionCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/CastVote/CastVoteCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/CloseVotingSession/CloseVotingSessionCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/CreateVotingSession/CreateVotingSessionCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/OpenVotingSession/OpenVotingSessionCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/PublishVotingResults/PublishVotingResultsCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Commands/UpdateVotingSession/UpdateVotingSessionCommand.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetAvailableVotingSessions/GetAvailableVotingSessionsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetPublishedVotingResults/GetPublishedVotingResultsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetVotingParticipation/GetVotingParticipationQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetVotingResults/GetVotingResultsQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetVotingSession/GetVotingSessionQuery.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/Queries/GetVotingSessions/GetVotingSessionsQuery.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/RemainingCqrsDispatchTests.cs`
- `tests/BizConnect.CommunityEvent.UnitTests/RemainingCqrsHandlerTests.cs`

### Modified

- `README.md`
- `src/BizConnect.CommunityEvent.API/Controllers/CheckInController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/EventsController.cs`
- `src/BizConnect.CommunityEvent.API/Controllers/VotingSessionsController.cs`
- `src/BizConnect.CommunityEvent.Application/DependencyInjection.cs`
- `src/BizConnect.CommunityEvent.Application/Events/EventFeeMessages.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/VotingContracts.cs`
- `src/BizConnect.CommunityEvent.Infrastructure/Persistence/VotingRepository.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/CqrsDispatchTests.cs`
- `tests/BizConnect.CommunityEvent.IntegrationTests/EventFlowTests.cs`

### Removed

- `src/BizConnect.CommunityEvent.Application/CheckIn/CheckInService.cs`
- `src/BizConnect.CommunityEvent.Application/Events/EventService.cs`
- `src/BizConnect.CommunityEvent.Application/Voting/VotingService.cs`
