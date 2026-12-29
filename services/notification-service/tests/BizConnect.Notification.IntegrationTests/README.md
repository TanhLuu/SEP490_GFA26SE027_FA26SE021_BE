# BizConnect.Notification.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/notification-service/BizConnect.Notification.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/notification-service/tests/BizConnect.Notification.IntegrationTests/BizConnect.Notification.IntegrationTests.csproj -c Release --logger "trx;LogFileName=notification-service.trx"
```

## Phạm vi thật và giả

RabbitMQ Testcontainers rabbitmq:4.3.4-management và worker NotificationBrokerWorker thật; publisher identity, envelope, ACK/DLQ và DB thật. Ba user test riêng biệt được tạo trong broker mới. SMTP/FCM/realtime là recording fakes; real NotificationAuthentication dùng fake trusted identity. DataProtection dùng ephemeral keys. Bước dispatch push được gọi qua mediator thật. Không có bảng inbox riêng: chống trùng dùng unique (source_service, source_event_id) và advisory transaction lock trên notification. Hàng đợi/DLQ được purge giữa test.

## Tenant scope khi gửi push

MobilePushQueue đặt TenantData.ForMessage ngay trong LoadTargetAsync, trước các truy vấn recipient/notification. Scope dùng AsyncLocal: giá trị đặt trong ClaimNextAsync không truyền ngược về caller sau await. TenantCommandGuard có sẵn cập nhật schema trên connection đang mở khi LoadTargetAsync đổi scope; outbox và device tokens vẫn ở public. Scope được khôi phục khi kết thúc lookup, kể cả khi caller đang thuộc tenant khác. Job cũ không có tenantId tiếp tục dùng scope của caller.

AssociationPushJob_DeliversItsStoredRecipientAndCommunityChannel kiểm tra FCM nhận đúng recipient và kênh bizconnect_community; job hoàn tất với PUBLISHED và LastError rỗng. Ca này chạy bình thường, không còn Skip. Hai ca bổ sung kiểm tra xử lý liên tiếp hai tenant trên cùng DbContext và payload cũ thiếu tenantId. Lượt kiểm chứng sau bản sửa: 9/9 integration và 43/43 unit, không fail/skip.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- ConsumedNotice_CreatesOnlySelectedRecipientsAndEligibleAndroidPushJob: broker thật tạo đúng recipient UNREAD; chỉ Android đủ điều kiện có push outbox, không SMTP.
- RedeliveredNotice_IsStoredAndPublishedOnce: gửi lại cùng producer/event qua broker; chỉ một notification, recipient, realtime publish và push job. Event marker sau replay chứng minh consumer đã xử lý replay.
- ConsumedMembershipEmail_UsesEmailChannelAndDoesNotResendOnReplay: broker email tạo EMAIL attempt SENT; SMTP giả nhận nội dung render thật một lần.
- ProducerCannotPublishAnotherServicesTopic_PoisonEventGoesToDlq: topic sai producer bị đưa vào DLQ, không notification.
- TwoAssociationSchemas_KeepTheirOwnNotificationRows: hai schema provision thật lưu dữ liệu độc lập.
- AccountInbox_DoesNotExposeAnotherAccountsAssociationNotification: HTTP inbox/account không đọc notification người khác.
- AssociationPushJob_DeliversItsStoredRecipientAndCommunityChannel: đọc đúng schema, gửi FCM đúng recipient/kênh và lưu PUBLISHED không lỗi.
- PushJobsForDifferentTenants_UseTheirOwnRecipientsAndRestoreScope: cùng queue/DbContext xử lý hai tenant, giữ đúng recipient/nội dung và khôi phục scope caller.
- LegacyPushJobWithoutTenant_UsesPublicRecipient: payload cũ không có tenantId vẫn gửi recipient trong public và dùng kênh bizconnect_activity.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
