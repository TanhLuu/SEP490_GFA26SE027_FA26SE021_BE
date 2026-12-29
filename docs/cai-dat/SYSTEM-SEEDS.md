# Seed dữ liệu nền

Mỗi service có **một bộ seed riêng** trong `src/BizConnect.<Service>.Infrastructure/Persistence/Seeding/`.
Seed chỉ ghi database do service đó sở hữu. Đây là dữ liệu nền, không tạo hiệp hội, doanh nghiệp,
hội viên, hóa đơn, giao dịch, SMTP, khóa PayOS hay model/provider AI mẫu.

Chạy `dotnet run` bình thường: service tự tạo DB còn thiếu, áp migration chưa chạy, rồi nạp seed
trước các worker nghiệp vụ. Danh mục do quản trị viên quản lý chỉ nạp **trong lần khởi tạo đầu tiên**;
vai trò/quyền IAM và mẫu email hệ thống được **đối chiếu mỗi lần khởi động** (xem bên dưới). Không cần chạy seed demo.
Cấu hình PostgreSQL, quyền tạo DB và VPS: [DATABASE-STARTUP.md](DATABASE-STARTUP.md).

Nếu cần nạp trước khi mở API, chạy từ thư mục BE:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/seed-system.ps1
```

Chạy riêng một service, ví dụ:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/seed-system.ps1 -Service company-membership
```

Script gọi lệnh `system-seed` của từng API, sử dụng cấu hình và user-secrets của chính service đó.
Chế độ này khởi tạo DB/migration trước seed, không mở HTTP listener hoặc chạy hosted workers nghiệp vụ.
`-NoBuild` chỉ dùng khi đã build đúng phiên bản; mặc định script build trước khi chạy.
Lệnh này cũng bỏ qua danh mục đã khởi tạo, giống lúc khởi động bình thường; IAM và Notification vẫn được đối chiếu.

| Service | Bộ seed | Nội dung |
|---|---|---|
| IAM | `AuthorizationSeeder.cs` | Vai trò hệ thống, quyền và mapping chuẩn; tài khoản SA vẫn tạo bằng bootstrap riêng |
| Platform–Tenant | `PlatformTenantSeed.cs` | Các tính năng và hạn mức đã được hệ thống hỗ trợ |
| Company–Membership | `CompanyMembershipSeed.cs` | 24 ngành nghề, hai loại giấy tờ, chính sách AI mặc định |
| B2B | `B2BNetworkingSeed.cs` | Đơn vị tính/quy đổi và 47 danh mục sản phẩm |
| Notification | `NotificationSeedService.cs` | Mẫu email từ `reference-catalog.json` cùng thư mục; kích hoạt nội dung mặc định khi phù hợp |
| Insights–Audit | `InsightsAuditSeedService.cs` | Chỉ số báo cáo và lịch đánh giá mặc định |

Billing, Community và AI hiện không có danh mục DB nền cần nạp; không tạo seed rỗng cho các service này.
AI dùng cấu hình sử dụng mặc định trong code cho tới khi SA lưu cấu hình. Dữ liệu demo vẫn nằm riêng ở
`tools/development/demo_seed/` và chỉ chạy khi được yêu cầu.

Có hai loại seed:

| Loại | Service | Cách chạy |
|---|---|---|
| Danh mục khởi tạo, sau đó SA quản lý (ngành nghề, giấy tờ, đơn vị tính, danh mục sản phẩm, tính năng/hạn mức, chỉ số) | Platform–Tenant, Company–Membership, B2B, Insights–Audit | **Một lần**, theo dấu `__SystemSeed`; không thêm lại mục SA đã xóa |
| Vai trò hệ thống và quyền IAM do code quyết định | IAM | **Mỗi lần khởi động**: thêm vai trò/quyền còn thiếu, cập nhật tên và mô tả, gỡ quyền cũ của `BUSINESS_OWNER`; mapping bất thường của vai trò hệ thống khác thì báo lỗi |
| Mẫu email hệ thống | Notification | **Mỗi lần khởi động**: thêm mẫu/phiên bản còn thiếu, chỉ nâng nội dung mặc định chưa bị sửa; giữ nội dung SA tùy chỉnh và mẫu SA đã tắt |

Với loại chạy một lần, mỗi DB lưu một dấu hoàn tất trong `public."__SystemSeed"`. Đây là metadata khởi tạo, không phải
danh mục nghiệp vụ; phần SQL quản lý dấu này nằm trong `building-blocks/Persistence/SystemSeedState.cs`.
Seed và dấu hoàn tất được commit trong cùng transaction, dưới khóa chống chạy đồng thời.
Nếu nạp lỗi, transaction rollback và lần khởi động sau sẽ thử lại. Khi đã hoàn tất, mọi lần chạy sau
chỉ kiểm tra dấu này: không sửa, không thêm lại dòng đã xóa, không tự nạp danh mục mới khi cập nhật code.
IAM và Notification không dùng dấu này, vì bản code mới có thể thêm quyền hoặc mẫu email mà DB cũ phải nhận được.

Với DB cũ chưa có dấu hoàn tất, lần đầu chỉ bổ sung các giá trị nền còn thiếu, giữ cấu hình quản trị
đã có; IAM chuẩn hóa định nghĩa SYSTEM theo catalog, Notification chỉ nâng nội dung mặc định chưa bị sửa.
Không tự tạo SA, hiệp hội, doanh nghiệp hoặc dữ liệu demo. Không có cờ `ReferenceSeed`/`AuthorizationSeed`
để bật/tắt các seed này.

Migration chỉ tạo/chuyển đổi cấu trúc và bảo toàn dữ liệu nghiệp vụ cũ. Các đoạn tương thích quyền của gói
đã bán hoặc phân loại hồ sơ đã tồn tại không được thay bằng việc nạp lại seed. Không xóa lịch sử migration
trong database; snapshot lịch sử là metadata, không phải đường khởi tạo hiện hành.
