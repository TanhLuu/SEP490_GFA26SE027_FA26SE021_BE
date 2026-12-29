# BizConnect.BillingPayment.IntegrationTests

Bộ test HTTP/database và 4 ca hợp đồng PayOS client không cần Docker. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Môi trường và lệnh chạy

Cần .NET 8 SDK và Docker Engine hỗ trợ Linux containers. Testcontainers tạo PostgreSQL riêng từ image `pgvector/pgvector:pg18`, tự xóa container sau khi chạy; không sử dụng database dev.

```powershell
dotnet test services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/BizConnect.BillingPayment.IntegrationTests.csproj -c Release --logger "trx;LogFileName=billing-integration.trx"
```

Chỉ chạy 4 ca PayOS client khi Docker chưa khả dụng:

```powershell
dotnet test services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/BizConnect.BillingPayment.IntegrationTests.csproj -c Release --filter FullyQualifiedName~PayOsClientContractTests
```

## Phạm vi thật và giả

| Thành phần | Cách kiểm chứng |
|---|---|
| HTTP, routing, authentication handler, MediatR, EF Core | Pipeline ứng dụng thật qua WebApplicationFactory. |
| PostgreSQL và migration | Container riêng; ứng dụng dùng role `billing_test_app` có `NOSUPERUSER NOBYPASSRLS`. |
| RLS | Truy vấn SQL không có điều kiện lọc tenant; kiểm tra role, ENABLE/FORCE RLS, chuyển scope trên cùng connection và từ chối ghi sang tenant khác. |
| PayOS client và chữ ký | Dùng `PayOsClient` thật. Chỉ HTTP transport và secret resolver là giả. Chữ ký fixture dùng chuỗi canonical độc lập; có vector cố định đã đối chiếu bằng Python hmac/hashlib. |
| IAM và activity guards | Giả các biên gọi service ngoài, giữ handler xác thực/phân quyền của Billing. |
| Worker nền, RabbitMQ và Redis | Không chạy trong test host; giữ OwnedDatabaseStartup để áp dụng migration. |

## Các nhóm kiểm thử

- **PayOsWebhookTests — 7 ca:** thanh toán thành công; chữ ký sai; payload bị sửa; chữ ký phản hồi provider sai; webhook gửi lại; hai webhook đồng thời; commit thất bại rồi retry.
- **InvoiceRlsTests — 3 ca:** RLS lọc dữ liệu trực tiếp; chặn chuyển hóa đơn sang tenant khác; phân quyền đọc hóa đơn qua HTTP.
- **PaymentIntentTests — 1 ca:** payout account không hoạt động trả đúng mã lỗi, không gọi provider và không tạo dữ liệu thanh toán.
- **PayOsClientContractTests — 4 ca:** vector chữ ký độc lập, payload bị sửa, đọc phản hồi đã ký và từ chối phản hồi giả mạo.

Các ca settlement kiểm tra invoice, payment intent, transaction, receipt, webhook, history và outbox. Ca rollback gây lỗi tại commit chứa outbox của hóa đơn; các lần save trước đó nếu bị commit riêng vẫn được phép hoàn tất, để phát hiện dữ liệu lưu dở dang.

Hai request đồng thời được giữ tại fake HTTP transport cho tới khi cả hai đã truy vấn provider. Dữ liệu cuối cùng phải có đúng một lần phân bổ tiền, một receipt, một transaction, một webhook và một outbox.

## Thêm test

Kế thừa `BillingIntegrationTestBase` cho ca cần PostgreSQL; collection dùng chung container và chạy tuần tự. Tạo database state bằng helper, gửi request qua `Client`, đọc lại bằng service scope mới. Đăng ký phản hồi provider qua `Factory.PayOsHandler.Paid(...)`.

Đây là kiểm thử tích hợp nội bộ Billing và hợp đồng adapter PayOS. Các kết nối IAM, PayOS live và giao nhận RabbitMQ giữa service cần bộ test riêng.
