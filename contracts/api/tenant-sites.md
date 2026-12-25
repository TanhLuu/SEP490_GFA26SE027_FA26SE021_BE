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
| SA | GET | `/api/admin/tenants/{tenantId}/site` → `{ tenantId, tenantCode, subdomain, version, shortName, suggestedSubdomain, canManageSubdomain }` |
| SA | PUT | `/api/admin/tenants/{tenantId}/site` body `{ subdomain, expectedVersion }` (`subdomain` rỗng/null = gỡ). 400 nhãn không hợp lệ hoặc dành riêng; 409 chưa đủ điều kiện khởi tạo/hoạt động, trùng nhãn hoặc phiên bản cũ. |

`canManageSubdomain` chỉ true khi Tenant ACTIVE, `provisionedAt` và `activatedAt` đã có giá trị.
SA chỉ được gán, đổi hoặc gỡ subdomain khi đủ điều kiện này. Backend kiểm tra lại trước khi lưu,
bao gồm kiểm tra phiên bản chống thay đổi trạng thái đồng thời. GET vẫn đọc được cấu hình nhưng
không trả gợi ý subdomain khi chưa đủ điều kiện. Không tự gán subdomain trong quá trình khởi tạo.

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

## Nút về trang chủ của tài khoản hiệp hội

- GET `/api/associations/{tenantId}/colors` bổ sung `subdomain` nullable bên cạnh tên và màu công khai. Giữ nguyên yêu cầu đăng nhập và chỉ trả hiệp hội ACTIVE; không cấp quyền thao tác hiệp hội.
- Nút “Về Trang chủ” trong menu quản trị/nhân sự lấy tenant từ phạm vi TENANT do IAM xác nhận, dùng subdomain đã gán để về cổng của hiệp hội đó, kể cả đang mở miền chung hoặc cổng hiệp hội khác.
- Giữ miền gốc tương ứng với host hiện tại, giao thức và cổng. Nếu đã ở đúng cổng thì điều hướng `/` trong ứng dụng. Khi chưa có subdomain hoặc không tải được thông tin, về trang chung.
- Không thêm token vào URL hoặc chuyển phiên đăng nhập giữa các origin. Không đổi bảng/cột; không cần migration. Triển khai lại Platform cùng Web để nhận trường mới.

## Trang giới thiệu (landing) của hiệp hội

Mở `/` trên cổng riêng thì hiện trang của hiệp hội; địa chỉ chính vẫn là trang giới thiệu BizConnect.

| Phần | Nguồn dữ liệu (ẩn danh, chỉ dữ liệu công khai) |
|---|---|
| Đầu trang, giới thiệu, liên hệ | Platform `GET /api/public/tenant-sites/{subdomain}`: thêm `description`, `contactEmail`, `contactPhone`, `addressText`, `landing` |
| Gói hội viên & hạn mức, số hội viên, hội viên tiêu biểu | Company `GET /api/public/tenants/{tenantId}/landing?featuredLimit=` (gói ACTIVE + quyền lợi của version hiện hành; số membership ACTIVE; chỉ doanh nghiệp có hồ sơ PROFILE = PUBLIC; tối đa 24) |
| Sự kiện sắp tới, tin tức | Community `GET /api/public/tenants/{tenantId}/landing?events=&articles=` (chỉ `Visibility = PUBLIC`; sự kiện PUBLISHED/OPEN/CLOSED chưa kết thúc; bài PUBLISHED; tối đa 12) |
| Quy trình gia nhập | Mô tả quy trình trên giao diện |

Cài đặt landing (Platform, bảng `tenant_landing_settings`, migration `TenantLandingSettings`):

- AA: `GET/PUT /api/tenants/{tenantId}/landing` (quyền `TENANT_BRANDING_READ/UPDATE`), body `{ expectedVersion, tagline, showMemberCount, showPackages, showEvents, showNews, showFeaturedMembers }`;
  `expectedVersion: null` ở lần lưu đầu. Web: Hiệp hội → Hồ sơ & trang giới thiệu, tab "Trang giới thiệu".
- Như hồ sơ và nhận diện thương hiệu: đọc và lưu cần gói nền tảng đang hiệu lực (403), lưu cần hiệp hội đang hoạt động (409).
  Hiệp hội tạm đình chỉ chỉ đọc.
- Chưa lưu thì dùng `TenantSites:LandingDefaults` (appsettings Platform). Cờ chỉ điều khiển hiển thị; các API công khai vốn chỉ trả dữ liệu được phép công khai.
- Doanh nghiệp đã đăng nhập mở "Đăng ký hội viên" từ cổng: hiệp hội của cổng được chọn sẵn.
## Giá ưu đãi gói trên trang công khai

Company `GET /api/public/tenants/{tenantId}/landing` giữ `packages[].price` là giá gốc và bổ sung `promotion` nullable, dùng chung quy tắc với danh sách gói và khi mua:
`{promotionId,name,discountType,discountValue,maxDiscountAmount,endsAt,remainingRedemptions,newPurchaseDiscount,renewalDiscount}`.
Hai trường discount là số tiền được giảm, không phải giá cuối; null nghĩa là không áp dụng cho loại mua đó.
Chỉ trả ưu đãi đang chạy và còn lượt; ưu đãi chưa bắt đầu, hết hạn, kết thúc sớm hoặc hết lượt trả null.
Web hiển thị giá mua mới = price - newPurchaseDiscount, gạch giá gốc; ưu đãi chỉ gia hạn giữ nguyên giá mua mới và ghi riêng giá gia hạn.
API trả Cache-Control no-store để tải lại trang không giữ giá hoặc lượt ưu đãi cũ. Giá và ưu đãi được kiểm tra lại khi tạo lượt mua; trang công khai không giữ chỗ ưu đãi.
Không đổi bảng/cột và không cần migration.
