# Phân loại và định tuyến hỗ trợ theo trách nhiệm

Gateway prefix `/platform-tenant`. Loại vấn đề là ENUM trong BE; không có bảng danh mục hay API CRUD.

## Ba luồng cố định

`AA_TO_SA`, `BUSINESS_TO_AA`, `BUSINESS_TO_SA` được suy ra từ người gửi và người nhận, không nhận channel từ client.
Mỗi yêu cầu có một người nhận cố định. Hội viên/hội phí thuộc AA; SA không có màn hình chẩn đoán hội viên qua hỗ trợ.
Nếu AA gặp lỗi nền tảng trong lúc xử lý, AA tạo yêu cầu riêng gửi SA. Yêu cầu ban đầu vẫn do AA giải quyết.

| Category | Luồng | Đối tượng liên quan |
|---|---|---|
| ACCOUNT_ACCESS | AA_TO_SA, BUSINESS_TO_SA | Tài khoản người gửi, BE tự xác định |
| ASSOCIATION_PROFILE | AA_TO_SA | Hiệp hội người gửi, BE tự xác định |
| PLATFORM_SUBSCRIPTION | AA_TO_SA | Kỳ đăng ký gói BizConnect của hiệp hội |
| PLATFORM_SUBSCRIPTION_PAYMENT | AA_TO_SA | Hóa đơn PLATFORM_SUBSCRIPTION, hiệp hội trả BizConnect |
| COMPANY_PROFILE, COMPANY_REGISTRATION | BUSINESS_TO_SA | Doanh nghiệp người gửi, BE tự xác định |
| MEMBERSHIP_APPLICATION | BUSINESS_TO_AA | Đơn gia nhập của doanh nghiệp tới hiệp hội nhận |
| MEMBERSHIP_RENEWAL, MEMBERSHIP_BENEFIT | BUSINESS_TO_AA | Hồ sơ hội viên của doanh nghiệp tại hiệp hội nhận |
| MEMBERSHIP_FEE_PAYMENT | BUSINESS_TO_AA | Hóa đơn MEMBERSHIP_FEE, doanh nghiệp trả hiệp hội nhận |
| ASSOCIATION_EVENT | BUSINESS_TO_AA | Sự kiện có thể truy cập của hiệp hội nhận |
| EVENT_FEE_PAYMENT | BUSINESS_TO_AA | Hóa đơn EVENT_FEE, doanh nghiệp trả hiệp hội nhận |
| PLATFORM_TECHNICAL, PLATFORM_OTHER | AA_TO_SA, BUSINESS_TO_SA | Mô tả/ngữ cảnh, không gắn một đối tượng tùy ý |
| ASSOCIATION_TECHNICAL, ASSOCIATION_OTHER | BUSINESS_TO_AA | Mô tả/ngữ cảnh, không gắn một đối tượng tùy ý |

## API cho người gửi

Base AA: `/api/tenants/{tenantId}/support-requests`.
Base Business: `/api/companies/{companyId}/support-requests`.

- GET `{base}/options`: `[{code,label,channel,objectType}]`, lọc theo actor được IAM xác minh.
- GET `{base}/targets?category=...&recipientTenantId=...&page=1`: `{items:[{id,label}],page,hasMore}`.
  `recipientTenantId` chỉ có ở Business → AA; mỗi trang đọc tối đa 50 bản ghi từ service nghiệp vụ.
  Trang đã lọc có thể rỗng nhưng `hasMore=true`; tiếp tục phân trang nếu cần.
- POST `{base}`: `{category,subject,description,recipientTenantId?,relatedObjectId?,sourceScreen?,occurredAt?}`.
  `category` phải là tên ENUM chính xác, phân biệt hoa/thường; không nhận số hoặc chuỗi tự do.
  Nếu không xác định được bản ghi, cho phép `relatedObjectId=null` để vẫn gửi được hỗ trợ.
  Tài khoản/hồ sơ người gửi được tự gắn; không được thay bằng mã của người khác.
  `sourceScreen` tối đa 200 ký tự, chỉ phục vụ hiển thị, không dùng làm URL điều hướng.
  `occurredAt` là thời điểm người gửi cung cấp, tùy chọn; không thay cho thời điểm tạo yêu cầu trên server.

Luồng giao diện: chọn loại → BE xác định bên chịu trách nhiệm → chọn hiệp hội nếu là B → AA → chọn bản ghi → nhập nội dung.
Đổi loại hoặc hiệp hội phải bỏ bản ghi đã chọn. FE lấy danh sách loại từ BE, không tự tạo danh mục khác.
Chọn bản ghi từ màn hình nghiệp vụ vẫn phải được BE kiểm tra lại khi tạo.

## API cho người nhận

- SA GET `/api/admin/support-requests/options`: danh sách loại thuộc trách nhiệm SA.
- SA GET `/api/admin/support-requests/page?category=...&search=...&status=...&channel=...&page=1&pageSize=20`.
  Bộ lọc được áp dụng trước đếm/phân trang; SA chỉ nhận AA_TO_SA hoặc BUSINESS_TO_SA.
- SA GET `/api/admin/support-requests/{requestId}/context`.
- AA GET `/api/tenants/{tenantId}/support-inbox/{requestId}/context`.

Context trả `{channel,categoryLabel,relatedObjectId,sourceScreen,occurredAt,actions:[{code,label,objectId,tenantId}]}`.
Action là mã cố định; không nhận URL do người gửi nhập. Web mở trang nghiệp vụ trong tab mới để giữ yêu cầu hỗ trợ.

| Action | Nơi mở trên Web |
|---|---|
| ADMIN_ACCOUNT | `/admin/accounts/{objectId}` |
| ADMIN_TENANT | `/admin/tenants/{objectId}` |
| ADMIN_COMPANY | `/admin/companies/{objectId}` |
| ADMIN_COMPANY_REGISTRATION | `/admin/companies/{objectId}?tab=associations#registration`, mở đúng phần hồ sơ đăng ký |
| ADMIN_SUBSCRIPTION | `/admin/tenants/{tenantId}?tab=billing&subscriptionId={objectId}` |
| ADMIN_INVOICE | `/admin/finance/invoices/{objectId}`, chỉ hóa đơn gói BizConnect từ AA |
| ASSOCIATION_INVOICE | `/association/billing/invoices/{objectId}` |
| ASSOCIATION_APPLICATION | `/association/membership-applications/{objectId}` |
| ASSOCIATION_MEMBERSHIP | `/association/memberships/{objectId}` |
| ASSOCIATION_EVENT | `/association/community/events/{objectId}` |

Chi tiết kỳ đăng ký cho SA: GET `/api/admin/tenants/{tenantId}/subscriptions/{subscriptionId}`; chỉ SUPER_ADMIN.
Đích mở vẫn kiểm tra quyền nghiệp vụ hiện tại. Có quyền đọc hỗ trợ không tự tạo thêm quyền tài khoản, tài chính, hội viên hay sự kiện.
403/404/lỗi dependency khi đọc context không ngăn người nhận xem nội dung và trao đổi trong yêu cầu.

## Xác minh và cấu hình

BE xác minh live IAM, quan hệ doanh nghiệp–hiệp hội và chủ sở hữu bản ghi, đúng tenant, đúng payer/payee/sourceType hóa đơn.
Lookup liên service dùng bearer của người đang thao tác, không dùng danh tính máy có quyền cao hơn.
Các root HTTPS server cấu hình: `PlatformIntegration:CompanyBaseUrl`, `BillingBaseUrl`, `CommunityBaseUrl`.
HTTP client không redirect, không cookie, timeout 10 giây và giới hạn response 1 MB. Không có địa chỉ upstream do client truyền vào.

## Dữ liệu và tương thích

`SupportRequest.Category` là enum C#, lưu tên vào cột category hiện có. Channel và loại đối tượng được suy ra, không thêm cột trùng.
Thêm ba cột dùng thực tế: `related_object_id`, `source_screen`, `occurred_at`.
Migration chuẩn hóa phân loại cũ, giữ nguyên người nhận/trạng thái/phiên bản/lịch sử; giữ phân loại gốc trong mô tả khi đổi mã.
Yêu cầu cũ không rõ nghiệp vụ dùng OTHER của luồng đang có; không tự chuyển người nhận và không cấp quyền mới.
DB check constraint chặn category không phù hợp với luồng, kể cả khi ghi ngoài API.
Response danh sách/chi tiết có thêm `channel,categoryLabel`; chi tiết có ba trường ngữ cảnh.
Luồng hội thoại, ảnh đính kèm, nhắc ngày 5 và tự đóng ngày 7 giữ nguyên.
