# BizConnect.InsightsAudit.IntegrationTests

Bộ kiểm thử cho hành vi hiện có trong service. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Yêu cầu và chạy

Cần .NET 8 SDK và Docker Engine chạy Linux containers. Testcontainers tự tạo PostgreSQL riêng từ pgvector/pgvector:pg18, port ngẫu nhiên và role integration_app NOSUPERUSER NOBYPASSRLS. Không cần demo data hoặc hệ thống Compose đang chạy.

Từ root backend:

```powershell
dotnet test services/insights-audit-service/BizConnect.InsightsAudit.sln -c Release
```

Chỉ chạy project integration và lưu kết quả:

```powershell
dotnet test services/insights-audit-service/tests/BizConnect.InsightsAudit.IntegrationTests/BizConnect.InsightsAudit.IntegrationTests.csproj -c Release --logger "trx;LogFileName=insights-audit-service.trx"
```

## Phạm vi thật và giả

Giữ authentication handler, IAM JWT validator/IamUserAuthority/gRPC client, authorization, SQL stores, export processing/rendering và checksum thật. Fake HTTP transport của IAM, package service và file storage in-memory. Export renderer vẫn thật; test đọc ZIP/XML XLSX. Trigger append-only audit bật khi chạy app; dọn test dùng replica chỉ tại admin connection container. Không dùng RabbitMQ vì không kiểm tra publish/consume.

Mỗi collection có container riêng; test trong cùng collection chạy tuần tự và dọn dữ liệu trước mỗi ca. Mỗi host/fake được tạo lại cho ca đó. Các project có thể chạy song song vì không dùng port cố định hay tài nguyên chung ngoài Docker. Fixture chỉ dọn container do nó tạo.

## Các ca

- StaffWithoutExportPermission_IsForbiddenAndCreatesNoJob: thiếu INSIGHTS_EXPORT trả 403, không job/audit.
- NonExcelExport_IsRejectedWithoutJob(CSV): trả FORMAT_NOT_SUPPORTED, không job.
- NonExcelExport_IsRejectedWithoutJob(PDF): trả FORMAT_NOT_SUPPORTED, không job.
- ExcelExport_ProcessesRealRowsAndDownloadsValidWorkbook: queue HTTP, process mediator thật, job READY, tải XLSX hợp lệ/checksum và ô B6 bằng 7, không số liệu tenant khác.
- Report_ReadsOnlyCallersTenantMetrics: HTTP trả metric chỉ của tenant caller.
- StaffRequestingAnotherTenantReport_IsForbidden: tenant khác trả 403.
- ExportJob_IsVisibleOnlyToRequestingAccount: account khác cùng tenant không thấy job/list.
- RlsConnectionScope_OnlyReadsCurrentTenantWithoutWhereClause: SQL không tenant filter, scope A/B và role/RLS flags thật.
- RlsConnectionScope_RejectsMovingSnapshotToAnotherTenant: UPDATE sang tenant khác bị PostgreSQL chặn.

## Thêm ca

Đặt test hành vi dưới Features/<Feature>. Dùng collection/fixture hiện có, seed dữ liệu hợp lệ theo migration và luật handler; gửi request qua WebApplicationFactory hoặc mediator cho bước worker. Đọc lại trạng thái bằng scope mới/AsNoTracking hoặc SQL để kiểm tra side effects. Fake chỉ biên service ngoài. Nếu phát hiện bug product, giữ code test, ghi Skip và mô tả expected/actual; không sửa product trong bộ test này.
