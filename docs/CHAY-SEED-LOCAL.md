# Chạy dữ liệu seed local

Máy cần có **.NET SDK 8**, PostgreSQL ở `localhost:5432`, đủ 9 database đã apply migration và Python `.venv` của AI. Nếu mới clone, làm theo [cấu hình lần đầu](CAU-HINH-BACKEND-LAN-DAU.md).

## 1. Chọn repo và nhập mật khẩu DB

Mở PowerShell, dán đoạn dưới. Nhập đường dẫn Backend trên máy mình, không kèm dấu ngoặc kép:

```powershell
$repo = (Resolve-Path -LiteralPath (Read-Host 'Duong dan thu muc Backend')).Path
Set-Location -LiteralPath $repo
$env:BIZCONNECT_ENVIRONMENT = 'Development'
$pgPassword = Read-Host 'Mat khau PostgreSQL user postgres' -AsSecureString
$env:BIZCONNECT_LOCAL_PG_PASSWORD = [System.Net.NetworkCredential]::new('', $pgPassword).Password
```

## 2. Chạy seed

```powershell
& .\services\ai-service\.venv\Scripts\python.exe .\tools\development\seed_local_complete.py --apply
```

Hiện **`APPLIED`** và lệnh kết thúc không lỗi là đã lưu seed. Kết quả nằm ở `.artifacts/local-full-seed/report.json`.

- Seed vào **9 database local**, schema `public`; không tạo bảng hoặc migration.
- Giữ tài khoản/mật khẩu hiện có và cấu hình thật; chỉ xóa seed cũ được nhận diện chính xác.
- Không gửi email hoặc gọi nhà cung cấp thanh toán/AI thật.
- Tài khoản mẫu **mới tạo** dùng mật khẩu `TestPass123!`; không dùng mật khẩu này trên server.
- Nếu hiện **`PARTIAL COMMIT`**, chỉ một phần DB đã lưu; không coi seed đã hoàn tất.

Muốn chạy thử, bỏ `--apply`. Script vẫn thực hiện INSERT/DELETE trong transaction rồi rollback, không phải kiểm tra chỉ đọc.

## 3. Kiểm tra DB (tùy chọn)

Chạy trong cùng PowerShell, trước khi dọn biến mật khẩu:

```powershell
& .\services\ai-service\.venv\Scripts\python.exe .\tools\development\inspect_local_seed.py
```

File này **chỉ đọc DB**, đếm bản ghi và kiểm tra cấu trúc. Kết quả: `.artifacts/local-full-seed/schema.json`.

## 4. Dọn biến mật khẩu khi xong

Thực hiện cả khi chạy seed bị lỗi:

```powershell
Remove-Item Env:BIZCONNECT_LOCAL_PG_PASSWORD -ErrorAction SilentlyContinue
Remove-Item Env:BIZCONNECT_ENVIRONMENT -ErrorAction SilentlyContinue
$pgPassword.Dispose()
Remove-Variable pgPassword
```

Nếu lỗi thiếu bảng/cột: kiểm tra migration của đúng service. Nếu lỗi đăng nhập PostgreSQL: kiểm tra mật khẩu của user `postgres` trên máy mình. Không cần chạy `inspect_local_seed.py` trước khi seed.
