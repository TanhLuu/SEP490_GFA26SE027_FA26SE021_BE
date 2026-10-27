# SQL chờ duyệt — enum và dọn DB, 27/10/2026

**Chưa áp vào DB ứng dụng. Không backup, không commit/push.** `manifest.json` ghi DB, schema và migration đầu vào đã đọc thực tế. Script sinh từ bản build Release mới, không dùng `--no-build`. Dừng nếu migration đầu vào hoặc số dòng cần xóa thay đổi so với kết quả rà soát.

## Thay đổi cần duyệt

- Platform: CHECK cho enum; xóa đúng các tin `LEGACY_ACCESS`/`LEGACY_METADATA` theo lựa chọn của người dùng (hiện 3 tin, không có tệp phụ thuộc); chuyển tệp yêu cầu thay đổi và hỗ trợ sang kho riêng.
- Company: CHECK định dạng tài liệu `NULL/TXT/PDF/DOCX/DOC`, cho public và hai schema hiệp hội.
- B2B: CHECK các cột enum, giữ nguyên chuỗi và tên cột.
- Insights: CHECK `rationale_source` chỉ nhận `AI/RULES/NULL`.
- Community: chuyển tệp bài viết sang kho riêng, public và hai schema hiệp hội. Riêng đổi enum không cần migration.
- Notification: chuyển tham chiếu danh mục sang mã, bỏ bảng topic/provider; CHECK mã theo danh mục code. Xóa dữ liệu gắn **đúng mã** `DEMO_COMMUNITY_ACTIVITY` theo lựa chọn người dùng: hiện 4 thông báo public, 4 thông báo ở `t_b40289785aa95815b9eab247f4d583f3`, 1 mẫu + 1 phiên bản mẫu đã kích hoạt, 4 tùy chọn; xóa bản ghi người nhận/lượt gửi phụ thuộc trước. Migration tạm tắt đúng trigger bảo vệ phiên bản mẫu trong transaction để xóa phiên bản demo, rồi bật lại; các mẫu khác giữ nguyên.
- AI: tám index khóa ngoại trong public và từng schema READY; cập nhật revision Alembic tương ứng.

SQL không xóa thêm bản sao public hay schema AI giả: Claude đã thực hiện những bước đó trước khi Codex tiếp quản. Không đụng danh mục do admin quản lý hoặc các bảng quyền/tính năng đã hoãn.

## Trình tự triển khai sau khi duyệt SQL

1. Tạm dừng ghi/upload tại Platform và Community; giữ nguyên DB nguồn và byte cũ cho đến khi xác minh xong. Không khởi động API bản mới với schema cũ.
2. Chọn thư mục bền vững, riêng tư cho từng service; cấp quyền tài khoản chạy service. Đặt `PrivateFileStorage__RootPath` tới đúng thư mục đó cho cả lệnh chuyển dữ liệu và runtime sau triển khai. Với nhiều instance, phải dùng cùng kho/chung volume. Production không có cấu hình này sẽ từ chối đọc/ghi tệp.
3. Áp **chỉ** `00-prepare-private-files-platform.sql` vào `platform_tenant_db`, và `00-prepare-private-files-community.sql` vào `community_event_db`. Hai script chỉ thêm cột nullable; giữ `content`.
4. Chạy các lệnh dưới đây bằng cấu hình kết nối/quyền hiện có, trong thư mục gốc repo. Không truyền mật khẩu trên dòng lệnh. Các lệnh này chỉ sao chép và xác minh; không tự áp migration hoặc chạy worker:

   ```powershell
   dotnet run -c Release --no-launch-profile --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- private-files copy
   dotnet run -c Release --no-launch-profile --project services/platform-tenant-service/src/BizConnect.PlatformTenant.API -- private-files verify
   dotnet run -c Release --no-launch-profile --project services/community-event-service/src/BizConnect.CommunityEvent.API -- private-files copy
   dotnet run -c Release --no-launch-profile --project services/community-event-service/src/BizConnect.CommunityEvent.API -- private-files verify
   ```

   Community phải dùng chế độ Isolated đang chạy thực tế để lặp qua public và mọi tenant READY. Mỗi tệp được đối chiếu SHA-256 và kích thước; chạy lại `copy` được. Nếu thiếu/hỏng tệp, dừng; chưa được chạy bước DROP.
5. Áp từng script `<service>-public.sql` vào đúng DB trong manifest, sau đó script schema hiệp hội của service đó. Với Notification **bắt buộc public trước**, vì bước public chuyển tham chiếu cho các schema đăng ký trước khi bỏ bảng topic dùng chung. Giữ nguyên `SET search_path` trong script.
6. Platform/Community chỉ được áp script cuối sau bước 4 thành công. Migration khóa bảng và kiểm tra metadata so với byte nguồn trước DROP `content`. Không có tự động dựng lại byte khi downgrade; dữ liệu demo/tin lịch sử đã xóa không thể phục hồi bằng Down.
7. AI: áp `ai-indexes-public.sql` và `ai-indexes-association.sql` vào `ai_db`, kiểm tra revision trước khi chạy. Sau các script schema, chạy `tenant-schemas upgrade` theo công cụ hiện có của Company/Community/Notification để đồng bộ registry; AI đồng bộ registry bằng công cụ tenant schema hiện có. Không tạo schema mới từ danh sách suy đoán.
8. Triển khai/khởi động lại service với cùng kho tệp đã xác minh; kiểm tra tải tệp qua API bằng đúng người có quyền, JSON enum vẫn là chuỗi, luồng nghiệp vụ và trạng thái readiness.

## Dọn inbox/outbox

Worker đã đăng ký ở tám service .NET nhưng **mặc định tắt**. Bật bằng `IntegrationRetention__Enabled=true` sau khi chốt triển khai. Mặc định outbox `PUBLISHED` quá 7 ngày, inbox `PROCESSED` quá 30 ngày, tối đa 500 dòng/lô × 10 lô/bảng/lượt, mỗi 60 phút. Không xóa PENDING/FAILED/PROCESSING hoặc dòng thiếu mốc hoàn tất; chạy theo từng schema READY ở chế độ Isolated.

**Insights giữ toàn bộ inbox** vì đây là nguồn bằng chứng audit và dùng để kiểm tra quyền riêng tư khi truy vấn B2B. Không áp quy tắc 30 ngày vào inbox của Insights.

## Bằng chứng

Log/TRX/XML và kiểm tra chỉ đọc ở `.artifacts/enum-completion-20261027/`. `application-audit-final.json` đối chiếu migration ứng dụng và các CHECK mới; `additional-check-values.json` ghi loại tài liệu và mã thông báo trước chuyển đổi. Kết quả test cuối được cập nhật trong `plans/trang-thai-song-song.md` của workspace.
