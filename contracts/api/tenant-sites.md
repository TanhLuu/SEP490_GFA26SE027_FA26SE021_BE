# Cổng riêng của hiệp hội (subdomain)

Mỗi hiệp hội có thể có một nhãn DNS (`hoabinh`) để mở `https://hoabinh.<miền gốc>`. Cổng chỉ thay đổi trang đăng nhập
và lựa chọn mặc định; mọi quyền vẫn do IAM xác định như trước.

## Dữ liệu (Platform, `platform_tenant_db`)

- `tenants.subdomain` (nullable, unique, CHECK nhãn DNS chữ thường 3–63 ký tự). Migration `TenantSubdomain`.
- Nhãn dành riêng: cấu hình `TenantSites:ReservedSubdomains` (appsettings Platform), không nằm trong code.

## API

| Ai | Phương thức | Đường dẫn |
|---|---|---|
| Ẩn danh | GET | `/api/public/tenant-sites/{subdomain}` → `{ tenantId, subdomain, displayName, shortName, primaryColor, secondaryColor }`. Chỉ hiệp hội ACTIVE; nhãn sai, dành riêng, không tồn tại hay hiệp hội không hoạt động đều trả 404 giống nhau. Cache 60 giây. |
| SA | GET | `/api/admin/tenants/{tenantId}/site` → `{ tenantId, tenantCode, subdomain, version }` |
| SA | PUT | `/api/admin/tenants/{tenantId}/site` body `{ subdomain, expectedVersion }` (`subdomain` rỗng/null = gỡ). 400 nhãn không hợp lệ hoặc dành riêng, 409 trùng hoặc phiên bản cũ. |

## Web

- `VITE_TENANT_BASE_DOMAINS` (phân tách bằng dấu phẩy), ví dụ `localhost` khi chạy local, `bizconnect.vn` khi lên production.
  Chỉ đúng một nhãn trước miền gốc mới là cổng; miền gốc và tên nhiều cấp là trang chung.
- Trang đăng nhập hiện tên hiệp hội; nhãn không tồn tại hiện cảnh báo và vẫn cho đăng nhập.
- Doanh nghiệp (BO) là hội viên của hiệp hội đó thì cộng đồng mặc định mở hiệp hội này (lựa chọn trong tab vẫn ưu tiên).
- AA của hiệp hội khác mở cổng này: hiện cảnh báo, không đổi phạm vi đăng nhập.
- SA gán subdomain ở trang chi tiết hiệp hội (panel "Cổng riêng của hiệp hội").
- Local: Chrome/Edge tự phân giải `*.localhost`, ví dụ `http://hoabinh.localhost:5173`; Vite proxy giữ mọi API cùng origin.

## Gateway (khi Web và Gateway khác origin)

`Cors:AllowedSubdomainOrigins`: danh sách origin chính xác; mọi subdomain một cấp cùng scheme và cổng được chấp nhận
(`https://bizconnect.vn` → `https://hoabinh.bizconnect.vn`). Không chấp nhận chuỗi wildcard.

## Production

Cần DNS wildcard `*.bizconnect.vn` và chứng chỉ TLS wildcard trỏ tới Web.

## Trang giới thiệu (landing) của hiệp hội

Mở `/` trên cổng riêng thì hiện trang của hiệp hội; địa chỉ chính vẫn là trang giới thiệu BizConnect.

| Phần | Nguồn dữ liệu (ẩn danh, chỉ dữ liệu công khai) |
|---|---|
| Đầu trang, giới thiệu, liên hệ | Platform `GET /api/public/tenant-sites/{subdomain}`: thêm `description`, `websiteUrl`, `contactEmail`, `contactPhone`, `addressText`, `landing` |
| Gói hội viên & hạn mức, số hội viên, hội viên tiêu biểu | Company `GET /api/public/tenants/{tenantId}/landing?featuredLimit=` (gói ACTIVE + quyền lợi của version hiện hành; số membership ACTIVE; chỉ doanh nghiệp có hồ sơ PROFILE = PUBLIC; tối đa 24) |
| Sự kiện sắp tới, tin tức | Community `GET /api/public/tenants/{tenantId}/landing?events=&articles=` (chỉ `Visibility = PUBLIC`; sự kiện PUBLISHED/OPEN/CLOSED chưa kết thúc; bài PUBLISHED; tối đa 12) |
| Quy trình gia nhập | Mô tả quy trình trên giao diện |

Cài đặt landing (Platform, bảng `tenant_landing_settings`, migration `TenantLandingSettings`):

- AA: `GET/PUT /api/tenants/{tenantId}/landing` (quyền `TENANT_BRANDING_READ/UPDATE`), body `{ expectedVersion, tagline, showMemberCount, showPackages, showEvents, showNews, showFeaturedMembers }`;
  `expectedVersion: null` ở lần lưu đầu. Web: trang Nhận diện thương hiệu, panel "Trang giới thiệu của hiệp hội".
- Chưa lưu thì dùng `TenantSites:LandingDefaults` (appsettings Platform). Cờ chỉ điều khiển hiển thị; các API công khai vốn chỉ trả dữ liệu được phép công khai.
- Doanh nghiệp đã đăng nhập mở "Đăng ký hội viên" từ cổng: hiệp hội của cổng được chọn sẵn.
