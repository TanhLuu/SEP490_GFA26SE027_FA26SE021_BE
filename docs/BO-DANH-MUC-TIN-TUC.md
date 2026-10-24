# Cập nhật tin tức không còn danh mục

Migration mới: **`20261024124929_RemoveNewsCategories`** của Community & Event.

Sau cập nhật, AA/Staff vẫn quản lý bài viết; Business Web/Mobile và trang subdomain vẫn đọc tin theo quyền hiện có. Không còn màn hình quản lý danh mục, bộ chọn khi soạn bài, cột danh mục hoặc bộ lọc theo danh mục. Tìm tiêu đề và lọc ngày đăng vẫn hoạt động.

## Thay đổi database

Migration xóa `articles.category_id`, khóa ngoại/index của cột và bảng riêng `content_categories`. Bài viết, nội dung, ảnh bìa, media, tệp, lượt đọc và lịch sử chỉnh sửa được giữ nguyên. JSON lịch sử cũ có trường `Category` vẫn đọc được, nhưng API mới không trả trường đó.

Migration cũ được giữ nguyên. Không xóa database, không chạy lại seed và không xóa bảng `__EFMigrationsHistory`. `Down` chỉ dựng lại cấu trúc danh mục rỗng, không khôi phục dữ liệu danh mục hoặc liên kết đã xóa.

## Teammate sau khi pull code

Cập nhật cả BE, FE Web và FE Mobile. Dừng Community & Event trước khi áp migration; sao lưu database `community_event_db` nếu cần giữ thông tin phân loại cũ. Dùng cấu hình local đã thiết lập theo [hướng dẫn backend lần đầu](CAU-HINH-BACKEND-LAN-DAU.md).

Chạy PowerShell tại thư mục gốc **BE**. Lệnh dưới dùng EF tool cục bộ đã cài ở mục 7 của hướng dẫn backend:

```powershell
$api = 'services/community-event-service/src/BizConnect.CommunityEvent.API'
$infra = 'services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure'
$raw = dotnet user-secrets list --json --project $api | Where-Object { $_ -notmatch '^\s*//' } | Out-String
if ($LASTEXITCODE -ne 0) { throw 'Không đọc được cấu hình Community & Event.' }
$connection = ($raw | ConvertFrom-Json).'ConnectionStrings:DefaultConnection'
if ([string]::IsNullOrWhiteSpace($connection)) { throw 'Thiếu connection string Community & Event.' }
$env:ConnectionStrings__DefaultConnection = $connection
try {
    & ./.artifacts/ef-local/dotnet-ef.exe database update --project $infra --startup-project $api --context CommunityEventDbContext
    if ($LASTEXITCODE -ne 0) { throw 'Migration dùng chung bị lỗi.' }
} finally {
    Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue
    $raw = $null
    $connection = $null
}

dotnet run --project $api --launch-profile https -- tenant-schemas upgrade
if ($LASTEXITCODE -ne 0) { throw 'Migration schema hiệp hội bị lỗi.' }
dotnet run --project $api --launch-profile https -- tenant-schemas status
if ($LASTEXITCODE -ne 0) { throw 'Không kiểm tra được schema hiệp hội.' }
```

Nếu đã dùng EF tool global, có thể thay `& ./.artifacts/ef-local/dotnet-ef.exe` bằng `dotnet ef`.

Community dùng cùng chuỗi migration cho schema `public` và các schema hiệp hội `t_<tenantId>`. Vì vậy **phải chạy cả `database update` và `tenant-schemas upgrade`** nếu máy đã có schema riêng; chỉ chạy lệnh đầu sẽ chưa xóa cột trong các hiệp hội cũ. Hiệp hội mới tự áp migration khi khởi tạo. Không cần chạy `tenant-schemas cutover` chỉ để bỏ danh mục.

Sau khi mọi schema READY đã được nâng cấp, khởi động Community & Event, tải lại Web và build/chạy Mobile bằng code mới. Nếu một schema vẫn FAILED hoặc chưa READY từ trước, xử lý việc khởi tạo schema đó trước khi sử dụng.

## Kiểm tra database

Truy vấn sau phải trả **0 dòng** sau khi nâng cấp toàn bộ schema đang sử dụng:

```sql
SELECT table_schema, table_name, column_name
FROM information_schema.columns
WHERE (table_schema = 'public' OR table_schema ~ '^t_[0-9a-f]{32}$')
  AND table_name = 'articles' AND column_name = 'category_id';

SELECT table_schema, table_name
FROM information_schema.tables
WHERE (table_schema = 'public' OR table_schema ~ '^t_[0-9a-f]{32}$')
  AND table_name = 'content_categories';
```
