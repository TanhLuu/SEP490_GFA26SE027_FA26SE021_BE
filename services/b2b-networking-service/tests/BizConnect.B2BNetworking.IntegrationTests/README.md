# BizConnect.B2BNetworking.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/b2b-networking-service/BizConnect.B2BNetworking.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/BizConnect.B2BNetworking.IntegrationTests.csproj -c Release --logger "trx;LogFileName=b2b-networking-service.trx"
```

## Phạm vi thật và giả

Giữ IamAuthentication, IamUserAuthority, JWT validation và IAM gRPC client thật; chỉ fake HTTP gRPC transport. Company/package/member-benefit và AI là biên fake. AI fake ghi nhận lời gọi rồi ném lỗi; MatchingAvailability là bản in-process có sẵn. Company/membership projections, networking stores, transactions, maintenance, matching và outbox đều thật. RLS kiểm tra trên BusinessNeedScope vì BusinessNeed là post toàn cục và không có TenantId.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- ConnectionRetryWithin15Minutes_IsRejectedWithoutWrites: trả CONNECTION_RETRY_COOLDOWN; giữ status/version, không history/outbox; release benefit reservation.
- ConnectionRetryAfter15Minutes_PersistsHistoryAndOutbox: retry thành PENDING, tăng version, lưu history và outbox.
- MessageOver10000Characters_IsRejectedWithoutMessageOrOutbox: 10001 ký tự bị từ chối trước lookup conversation.
- MoreThanFiveFiles_IsRejectedWithoutAttachmentOrOutbox: multipart 6 files bị từ chối trước lưu attachment.
- AiFailure_UsesKeywordRankingAndPersistsBasicRecommendations: gọi AI rồi lỗi 503; basic ranking chọn post cùng từ khóa, loại post không liên quan và lưu basic1 state.
- LifecycleMaintenance_ClosesExpiredPostsAndQueuesQuotaRelease: bước maintenance của worker đóng post hết hạn; giữ post còn hạn và ghi release outbox cùng transaction.
- RlsScopeSwitch_OnlyReadsCurrentTenantWithoutSqlFilter: SQL không WHERE tenant, đổi A/B trên cùng connection; role không superuser/BYPASSRLS và ENABLE/FORCE RLS.
- RlsScope_RejectsMovingScopeToAnotherTenant: WITH CHECK chặn UPDATE tenant, dữ liệu giữ nguyên.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
