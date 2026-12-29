# BizConnect.CommunityEvent.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/community-event-service/BizConnect.CommunityEvent.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/BizConnect.CommunityEvent.IntegrationTests.csproj -c Release --logger "trx;LogFileName=community-event-service.trx"
```

## Phạm vi thật và giả

Giữ JWT validation, authentication handler, IAM gRPC client, authorization, mediator, tenant provisioner và EF Core thật. Fake HTTP transport trả gRPC protobuf frames cho IAM. Fake package/membership/Billing/venue key/notice audience và delivery; clock được điều khiển trong test. Worker timer được dừng; gọi bước dispatch thật bằng mediator. Project test pin EF Relational 8.0.18 để khớp Infrastructure.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- SecretBallot_HasNoVoterIdentity_AndDuplicateVoteIsRejected: cấu trúc bảng ballot không chứa identity; vote lần hai bị chặn.
- FullEvent_PutsNewRegistrationOnWaitlist: sự kiện đủ chỗ đưa đăng ký mới vào WAITLISTED.
- PaidEvent_HoldsSeatForFifteenMinutes: đăng ký trả phí giữ chỗ 900 giây.
- VenueCheckInDuringEvent_CreatesAttendance: QR đúng trong thời gian sự kiện lưu attendance.
- VenueCheckInBeforeEvent_IsRejected: trước sự kiện không được check-in.
- SentNotice_FreezesRecipientsDespiteLaterAudienceChange: recipient đã gửi không đổi khi directory đổi.
- NoticeReminderBeforeTwentyFourHours_IsRejected: trả NOTICE_REMINDER_TOO_SOON.
- FourthNoticeReminder_IsRejected: trả NOTICE_REMINDER_LIMIT.
- NoticeData_IsolatedBetweenAssociationSchemas: schema B không đọc notice của A.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
