# Tài khoản BizConnect local

Cập nhật ngày 13/10/2026. Danh sách email và role bên dưới đã được đối chiếu bằng truy vấn chỉ đọc trong `iam_db` local.

## Tài khoản từ bộ seed Development

Mật khẩu mặc định của tài khoản **được tạo mới bởi seed**: `TestPass123!`.

| Role hiện tại | Email đăng nhập | Mật khẩu seed | Hiệp hội / doanh nghiệp |
|---|---|---|---|
| ASSOCIATION_ADMIN | za.9z.1230@gmail.com | TestPass123! | Hiệp hội Doanh nghiệp Hòa Bình |
| BUSINESS_OWNER | luutanh12@gmail.com | TestPass123! | Doanh nghiệp Minh Phát |
| BUSINESS_OWNER | tongion@gmail.com | TestPass123! | Doanh nghiệp An Việt |
| CUSTOM — HOABINH_OPERATIONS | staff.hoabinh@example.test | TestPass123! | Nhân sự vận hành Hiệp hội Hòa Bình |
| BUSINESS_OWNER | owner.logistics@example.test | TestPass123! | Logistics Đông Nam |
| BUSINESS_OWNER | owner.software@example.test | TestPass123! | Công nghệ Thiên Minh |
| Chưa được gán role | business.pending@example.test | TestPass123! | Hồ sơ doanh nghiệp đang chờ SA duyệt |

Nguồn: `tools/development/seed_local_complete.py`, biến `ACCOUNTS` và `PASSWORD`.

Seed không ghi đè mật khẩu của tài khoản đã tồn tại. Nếu mật khẩu đã được đổi sau khi seed, mật khẩu trong bảng này không còn áp dụng. Chưa thử login trong lần lập tài liệu này.

## Tài khoản khác đang tồn tại

| Role hiện tại | Email đăng nhập | Mật khẩu |
|---|---|---|
| SUPER_ADMIN | tienanhhaha@gmail.com | UNKNOWN — mật khẩu do người vận hành nhập khi bootstrap |
| Chưa được gán role | ltienanh1124@gmail.com | UNKNOWN — không thuộc bộ seed hiện tại |

Không suy ra được mật khẩu plaintext từ hash trong DB. Tài liệu này không reset hoặc thay đổi mật khẩu, role hay trạng thái tài khoản.

## Lưu ý sử dụng

- Các địa chỉ `example.test` chỉ phục vụ dữ liệu thử, không nhận email thực tế.
- Tài khoản chưa có role chỉ được dùng trong phạm vi onboarding được Backend cho phép.
- SUPER_ADMIN có thể phải hoàn tất MFA theo cơ chế IAM hiện tại.
- Mật khẩu seed chỉ dùng cho local Development, không dùng trên Production.
- Hướng dẫn tạo Super Admin lần đầu: [SUPER-ADMIN-BOOTSTRAP.md](update/SUPER-ADMIN-BOOTSTRAP.md).
