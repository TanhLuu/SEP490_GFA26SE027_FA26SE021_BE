# Tự khởi tạo database khi chạy Backend

Áp dụng cho tám service .NET và AI, cả `dotnet run`/Uvicorn lẫn container trên VPS.
Gateway không có database riêng.

Khi khởi động, trước HTTP/gRPC và các worker nghiệp vụ:

1. Kết nối DB sở hữu trong `ConnectionStrings__DefaultConnection`.
2. Nếu DB chưa tồn tại, tạo DB với chủ sở hữu là tài khoản service.
3. Khóa migration trong PostgreSQL, áp các migration chưa chạy của bản code hiện tại.
4. Nâng cấp các schema hiệp hội đã đăng ký khi dùng chế độ Isolated, bằng provisioner hiện có.
5. Service có seed mặc định sẽ nạp **một lần**, lưu dấu hoàn tất trong cùng transaction với seed.
6. Chỉ khi hoàn tất mới khởi động API và worker.

Khởi động lại giữ dữ liệu đã có; không xóa/recreate DB. Migration mới có thể chủ động đổi/xóa cột
theo nội dung migration đã viết. Sửa model phải kèm migration được kiểm tra trong repo;
startup không tự sinh migration hoặc suy đoán cách đổi dữ liệu. Không tự downgrade khi chạy bản code cũ.
Seed không chạy lại khi cập nhật code hoặc khi quản trị viên sửa/xóa giá trị mặc định.
Startup service không tạo tài khoản SA, hiệp hội, doanh nghiệp, hóa đơn, provider AI mẫu hay dữ liệu demo.
Riêng Compose chính có job `ai-model-catalog-init` đăng ký provider Ollama và hai model khi danh mục AI trống;
job giữ nguyên danh mục đã có dữ liệu. Xem [hướng dẫn Compose](../../deploy/README.md).

## Cấu hình trên VPS

PostgreSQL phải đang chạy; máy chủ AI cần cài extension pgvector. Tài khoản service và các cấu hình
bảo mật/kết nối phải có trước. Compose hiện có dùng `deploy/postgres/init/01-create-databases.sql`
để tạo tài khoản và DB khi PostgreSQL khởi tạo volume mới. Script này vẫn hoạt động như trước;
service phát hiện DB đã có rồi chỉ áp migration và seed.

Mặc định `Database__AutoMigrate=true` cho mọi service. Có thể đặt `false` nếu một pipeline riêng đã
chịu trách nhiệm cập nhật cấu trúc. Seed một lần vẫn chạy khi mở service; DB phải sẵn sàng trong chế độ này.

Nếu tài khoản service không có `CREATEDB`, cung cấp thêm `ConnectionStrings__DatabaseAdmin`:

- .NET: Npgsql connection string của tài khoản khởi tạo, cùng host/cổng PostgreSQL với service.
- AI: URL `postgresql+asyncpg://...` của tài khoản khởi tạo trên cùng máy chủ.

Tài khoản khởi tạo cần quyền tạo DB và gán chủ sở hữu cho tài khoản service đã tồn tại.
AI còn dùng tài khoản này để cài pgvector trong DB nếu extension chưa có.
Truy vấn ứng dụng và migration thông thường vẫn dùng tài khoản service; tài khoản này cần sở hữu
các đối tượng do migration quản lý. Nếu không cấu hình DatabaseAdmin, hệ thống thử tạo DB bằng
tài khoản service. Thiếu quyền sẽ làm khởi động thất bại, thay vì báo sẵn sàng với cấu trúc thiếu.

Compose chuyển tiếp hai biến tùy chọn trong `deploy/.env.example`:

```dotenv
# Npgsql connection string dùng cho tám service .NET
DATABASE_ADMIN_CONNECTION=
# PostgreSQL asyncpg URL dùng cho AI
AI_DATABASE_ADMIN_URL=
```

Điền bằng secret của môi trường triển khai, không commit file `.env` thật.
Khi DB đã tồn tại, .NET không cần dùng tài khoản khởi tạo. AI chỉ dùng thêm nếu pgvector chưa được cài.

## Đồng thời và xử lý lỗi

Các tiến trình cùng tạo một DB sẽ chờ khóa trên database bảo trì `postgres`.
Migration dùng khóa riêng trong DB sở hữu, nên nhiều tiến trình không cùng áp một migration.
Kết nối giữ khóa không đi qua pool; đóng kết nối khi thành công, lỗi hoặc hủy sẽ nhả khóa.

Nếu migration hoặc cập nhật schema hiệp hội lỗi, startup thất bại trước khi nhận request.
Lần khởi động tiếp theo thử lại các migration chưa hoàn tất. Các migration được đánh dấu không dùng
transaction vẫn giữ đặc tính của chính migration đó; initializer không thay đổi nội dung migration.

Lệnh `system-seed` và `tools/seed-system.ps1` cũng khởi tạo DB/migration trước seed, nhưng không mở API
hoặc chạy worker. Seed từng service: [SYSTEM-SEEDS.md](SYSTEM-SEEDS.md).
