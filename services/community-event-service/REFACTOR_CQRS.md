# CommunityEvent: bàn giao refactor CQRS và cấu trúc thư mục

Ngày kiểm tra: 03/11/2026. Thực hiện trực tiếp trên nhánh `feature/capstone-completion` theo yêu cầu. Đợt CQRS/cấu trúc bắt đầu từ `7ad85739` và được chốt tại `b4f5b3a9`; đợt đồng bộ entity tiếp tục từ commit này. Các commit chỉ chứa CommunityEvent, không gom thay đổi của service khác.

## 1. Cấu trúc sau refactor

```text
API/
  Controllers/                     HTTP → ISender
  GrpcServices/                    gRPC → ISender
  Errors/                          ánh xạ exception
  Security/                        xác thực và thiết lập bảo mật

Application/
  Abstractions/Messaging/          ICommand, IQuery, marker request nội bộ
  Behaviors/                       PackageAccessBehavior
  Common/                          actor, phân quyền, phân trang, port tên người tham gia
  Features/Announcements/          điều phối gửi thông báo và thử lại
  Features/CheckIn/                điểm danh
  Features/Content/                bài viết, file, bản sửa, lượt đọc
  Features/Events/                 sự kiện, đăng ký, danh sách chờ, phí sự kiện
  Features/Insights/               truy vấn số liệu và bằng chứng
  Features/Maintenance/            xử lý nền theo tenant
  Features/PublicLanding/          dữ liệu trang công khai
  Features/Surveys/                khảo sát
  Features/Voting/                 biểu quyết
  IntegrationEvents/              hợp đồng sự kiện, inbox/outbox, unit of work
  DependencyInjection.cs          MediatR và pipeline behavior

Domain/
  Entities/                       25 entity, mỗi entity một file, không lồng theo nghiệp vụ
  Enums/                          trạng thái và chuyển đổi enum
  Exceptions/                     5 exception nghiệp vụ
  Rules/                          24 file quy tắc theo entity và hỗ trợ
  ValueObjects/                   11 file kiểu giá trị, đầu vào, cấu hình

Infrastructure/
  Persistence/Stores/             EF/SQL, khóa, transaction, CAS, lưu dữ liệu
  Persistence/Configurations/     ánh xạ EF
  Persistence/Migrations/         migration và snapshot hiện có
  External/                       HTTP, billing, notification, directory, khóa QR
  Messaging/                      worker, broker và bộ thực thi theo scope
  DependencyInjection.cs          đăng ký port, adapter, persistence, worker
```

Mỗi use case nằm tại `Features/<Feature>/Commands|Queries/<UseCase>/`, request và handler ở hai file riêng. `Contracts.cs` chứa DTO và port của feature; quy tắc dùng lại nằm trong lớp thuần hoặc use case dùng lại có handler thật.

**Lưu ý Domain:** 25 entity đã được làm phẳng và không còn method nghiệp vụ. Entity giữ thuộc tính dữ liệu, giá trị mặc định, quan hệ và constructor khởi tạo dữ liệu cần thiết. Tổng cộng 61 hàm tạo/kiểm tra/cập nhật trạng thái đã chuyển sang Rules. Collection giữ backing field và getter hiện có để bảo toàn EF mapping; field được mở ở mức `internal` để Rules cùng assembly cập nhật. Namespace CLR của entity vẫn giữ tên hiện có, ví dụ `Domain.Events`, nhằm tránh thay đổi model EF. Các kiểu ngoài entity có namespace theo thư mục. Kiểm tra EF xác nhận không có thay đổi so với migration cuối.

## 2. Các thay đổi chính và trách nhiệm từng tầng

- Entity chỉ giữ dữ liệu. Các lớp `ArticleRules`, `EventRules`, `EventRegistrationRules`, `SurveyRules`, `VotingSessionRules` và Rules của entity con giữ logic trước đây của entity. Handler gọi trực tiếp Rules và store; không có lớp bọc forwarding hoặc extension method giả dạng hành vi entity.
- Ví dụ `event.EnsureRegistrationOpen(now)` thành `EventRules.EnsureRegistrationOpen(event, now)`; `EventRegistration.Create(...)` thành `EventRegistrationRules.Create(...)`. Mỗi trong 61 thân hàm được đối chiếu cú pháp sau khi đổi receiver/call site; không thay đổi điều kiện, mã lỗi hoặc thứ tự thao tác.
- Đổi Application `EventRules` thành `EventAccessRules`, Application `SurveyRules` thành `SurveyWorkflowRules` để phân biệt phân quyền/điều phối với quy tắc Domain cùng tên. Rules là lớp static không phụ thuộc DB, HTTP hoặc DI.
- Bỏ 10 lớp điều phối nghiệp vụ được inject: `AttendanceRecorder`, `CheckInAccess`, `ContentPreparation`, `ArticleReadAccess`, `SurveyAudienceValidation`, `SurveyAccess`, `VotingAccess`, `EventAccess`, `EventDraftCreator`, `EventFeeInboxProcessor`. Logic thực thi chuyển vào handler; test dùng adapter nội bộ để gọi handler tương ứng.
- Bỏ các dispatcher nghiệp vụ trong Infrastructure. Worker giữ lịch chạy, scope, tenant và logging; xử lý nghiệp vụ gửi qua MediatR. Client bên ngoài chỉ giao tiếp với hệ thống đích.
- Chuyển kiểm tra quota sự kiện, điều kiện danh sách chờ, quyền file, tạo revision, tính kết quả khảo sát/biểu quyết, trạng thái thông báo và quyết định thử lại vào Application/Domain.
- Store giữ truy vấn, persistence, khóa và transaction. Query không gọi thao tác lưu. Controller không inject store hoặc client cụ thể.
- Các handler chỉ nhận interface hoặc `TimeProvider`; không còn handler chỉ chuyển tiếp vào một business service được inject. Application DI chỉ đăng ký MediatR và behavior.
- Các thao tác dùng lại có request/handler thật: đọc bài viết và quyền đọc, xác định người tham gia sự kiện, quyền xem khảo sát, membership biểu quyết, ghi attendance và ballot.
- Request nội bộ được đánh dấu `IInternalCommunityRequest`. Behavior bỏ qua kiểm tra gói ở bước nội bộ, giữ nguyên kiểm tra tại use case công khai, tránh áp thêm điều kiện người dùng cho worker hoặc kiểm tra lặp khi handler gọi handler.
- Xóa API store không còn được sử dụng, `.gitkeep` và thư mục source/test rỗng. Không tạo thư mục cho use case chưa có code.

### Port được chia theo trách nhiệm

| Nhóm | Port |
| --- | --- |
| Sự kiện | `IEventStore`, `IEventMutationStore`, `IEventRegistrationStore`, `IEventInboxStore` |
| Bài viết | `IContentStore`, `IArticleFileStore`, `IArticleRevisionStore`, `IArticleReadStore`, `IArticleUploadMaintenanceStore` |
| Khảo sát | `ISurveyStore`, `ISurveyResultStore` |
| Biểu quyết | `IVotingStore`, `IVotingBallotStore`, `IVotingResultStore` |
| Đọc số liệu | `IInsightsStore`, `IEngagementSignalStore`, `IPublicLandingStore` |
| Xử lý nền | `IAnnouncementDeliveryStore`, `IAnnouncementObjectStore`, `ICommunityMaintenanceStore`, `IOutboxStore` |

Không interface Application nào vượt 10 method trong lần rà soát này. Một implementation EF có thể thực hiện nhiều port nhỏ để dùng chung DbContext/transaction.

### Các hành vi cần giữ khi sửa tiếp

1. Đăng ký sự kiện: giữ khóa tenant khi kiểm quota; khóa root sự kiện, promote danh sách chờ trước thao tác, ghi thông báo và flush, promote lại rồi commit. Chỉ gọi Billing sau khi đăng ký và outbox đã commit.
2. Biểu quyết: xác minh eligibility, tạo ballot theo quy tắc Domain, CAS đánh dấu đã bỏ phiếu rồi lưu ballot trong cùng transaction. Không gắn danh tính người bỏ phiếu vào ballot ẩn danh.
3. Inbox phí sự kiện: replay cùng payload không làm thay đổi version; cùng event ID nhưng payload khác bị từ chối. Giữ scope riêng của bước nhận kết quả Billing.
4. Thông báo: giữ điều kiện chọn SQL, khóa hàng, thời điểm thử lại và batch ID xác định. Lookup article/survey/voting dùng `IAnnouncementObjectStore` với truy vấn detached như trước.
5. Kết quả khảo sát: giữ phân biệt dữ liệu lịch sử không xác định với số 0 và các điều kiện ẩn danh.

## 3. Kiểm thử và bằng chứng

Thư mục bằng chứng của bản entity cuối: `E:/Project/SEP490/outputs/cqrs-community-domain-20261103/`. Bằng chứng của đợt CQRS trước nằm tại `outputs/cqrs-community-20261103/`.

| Kiểm tra bản cuối | Kết quả | Bằng chứng |
| --- | --- | --- |
| Build Release API và các tầng phụ thuộc | Thành công | log test/build; assembly Release |
| Unit test CommunityEvent | 185/185 đạt, 0 bỏ qua | `unit/community-unit.trx` |
| Integration test CommunityEvent trên PostgreSQL 18 tạm | 4/4 đạt, 0 bỏ qua | `integration/community-integration.trx` |
| Kiểm tra bổ sung PostgreSQL | 6/6 đạt: 5 tình huống handler, 1 tình huống persistence aggregate | `smoke/results.json`, `smoke/run.log` |
| Request → handler và dependency | 94 request / 94 binding; không thiếu, trùng hoặc phụ thuộc lớp cụ thể | `request-audit.json` |
| EF `has-pending-model-changes` | Không có thay đổi model | `ef-model.log` |
| Metadata Report5 | Giữ 185 UnitCase cùng ID/Pre/Input/Return/Exception/Log; giữ ID integration | `invariants.json` |
| Hợp đồng và cấu trúc | 86 record giữ cấu trúc dữ liệu; 25 entity giữ namespace, thuộc tính, initializer và quan hệ; không còn method nghiệp vụ | `invariants.json` |
| Bảo toàn logic đã chuyển | 61/61 thân hàm tương đương sau khi chuyển receiver/call site sang Rules | `method-equivalence.json` |
| Phạm vi đợt entity | API, Infrastructure, migration và snapshot không đổi | `invariants.json`, manifest hash trước/sau |

Sáu kiểm tra bổ sung trên DB thật:

1. 10 yêu cầu tạo sự kiện đồng thời với quota 2: chỉ 2 yêu cầu được nhận.
2. Hủy đăng ký: promote đúng thứ tự chờ và lưu thông báo lifecycle trong transaction.
3. Maintenance qua MediatR dưới actor hệ thống: không đòi gói của người dùng cuối.
4. Inbox thanh toán: replay cùng payload và từ chối cùng ID khác payload.
5. Broker lỗi rồi hồi phục: lưu retry, phát lại với batch ID cũ, không gửi tiếp khi đã published.
6. Lưu và đọc lại media bài viết, audience/question/option khảo sát, câu trả lời ẩn danh với option khóa ghép và lịch sự kiện; kiểm tra EF xóa media khi thay collection. Tình huống này kiểm tra Rules và EF persistence trực tiếp.

Các kiểm tra bổ sung ở `outputs` không được tính vào 185 UnitCase hoặc 4 integration case của Report5. Test hiện có đã chuyển từ gọi entity sang Rules/handler với cùng kỳ vọng; metadata và số ca giữ nguyên. Không dùng số test đạt để khẳng định phần trăm coverage.

Lệnh unit test có thể chạy lại từ repository:

```powershell
dotnet test services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/BizConnect.CommunityEvent.UnitTests.csproj -c Release
```

Runner `outputs/cqrs-community-domain-20261103/run-isolated.ps1 -RunSmoke` dựng PostgreSQL tạm từ image có sẵn, chạy integration và kiểm tra bổ sung, rồi xóa container cùng anonymous volume trong `finally`. Kết quả lần cuối xác nhận đã dọn fixture. Runner không chạy hay thay đổi database ứng dụng.

## 4. Giới hạn và bàn giao

- Không sửa file chung `building-blocks`, `tests/shared`, gateway, contracts hoặc cấu hình repository. Không sửa IAM, InsightsAudit, B2B hay bốn service đã refactor trước.
- Trong lúc thực hiện, manifest phát hiện các service khác đang được sửa đồng thời từ bên ngoài phạm vi công việc này. Giữ nguyên các thay đổi đó; không khẳng định toàn working tree ngoài CommunityEvent bất biến. Danh sách quan sát được lưu trong `invariants.json`.
- Không sửa/thêm migration; không seed, reset hay truy cập dữ liệu nghiệp vụ đang dùng. Không khởi động toàn bộ ứng dụng, merge hoặc push.
- Build/test từng có cảnh báo EF1002 tại `building-blocks/Tenancy/TenantSchemas.cs:330`; file này không được sửa. Công cụ EF có sẵn là 8.0.11, runtime là 8.0.18. Khi kiểm model, host không có IAM RSA/HTTPS nên EF dùng design-time factory và trả kết quả không đổi model.
- Chưa chạy toàn bộ suite của repository hoặc kiểm thử Web/Mobile xuyên service. Claude cần chạy suite chung sau khi hoàn tất phần của các service khác; không suy diễn kết quả CommunityEvent thành kết quả toàn hệ thống.
- Commit CQRS: `b4f5b3a9`. Đợt entity dùng subject `refactor(community-event): move entity behavior into rules`; lấy hash bằng `git log -1 -- services/community-event-service`. Commit theo phạm vi đường dẫn CommunityEvent, giữ phần staged/unstaged của service khác.
