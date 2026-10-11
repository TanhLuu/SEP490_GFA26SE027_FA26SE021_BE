# Insights: sửa nhật ký và diễn đạt trên Web Super Admin

Ngày kiểm tra: 11/10/2026. Phạm vi: Insights & Audit Backend và feature Insights Web; không sửa Mobile hoặc nghiệp vụ đóng hiệp hội.

## Nguyên nhân log đóng hiệp hội không xuất hiện

`ReportingStore.AuditQuery(null, ...)` từng lọc `TenantId == null`. Route SA truyền scope null, nhưng Platform ghi tenant-history với ID hiệp hội. Vì vậy lịch sử đóng/mở tồn tại ở nguồn nhưng bị loại khỏi kết quả của SA. Lịch đồng bộ nền còn có độ trễ; thao tác tại nguồn và projection trong Insights không cùng transaction.

## Backend đã sửa

- SA có INSIGHTS_AUDIT_READ đọc cả audit nền tảng và tenant. AA/CUSTOM Staff vẫn phải có quyền và đúng tenant; tenant route chỉ đọc tenant đó. Kiểm tra quyền diễn ra trước đồng bộ hay đọc store.
- Khi SA tải nhật ký, adapter S2S có sẵn lấy tenant-history từ Platform rồi truy vấn Insights. Không tạo API ingest/sync public. Gộp request trong 5 giây, giới hạn đồng bộ 8 giây; replay không tạo bản ghi trùng. Lỗi nguồn không xóa hay thay bằng nhật ký giả.
- Response phân trang bổ sung `synchronization.status` UPDATED / UNAVAILABLE / NOT_CONFIGURED và `lastSynchronizedAt`. Đây chỉ là độ mới của lịch sử hiệp hội từ Platform; không bảo đảm mọi service đồng bộ xong.
- Audit export SA dùng cùng phạm vi; quyền xuất, người yêu cầu, phạm vi job, thời hạn và checksum vẫn được kiểm tra.
- Tìm kiếm thông thường của SA không ghi AUDIT_SEARCH. SA dùng route tenant cụ thể vẫn có dấu vết truy cập đặc quyền. Log lịch sử cũ giữ nguyên.
- Gỡ GET `/api/system/info` của Insights: chỉ trả metadata “Running”, không có caller Web và không phải readiness. `/health/live`, `/health/ready`, `/health` giữ nguyên.
- Không xóa API báo cáo/xuất tệp đang dùng. Chặn tổ hợp sai bằng 400 REPORT_NOT_SUPPORTED_IN_SCOPE: SA không dùng PAYMENT/ENGAGEMENT; tenant không dùng PLATFORM. Báo cáo thanh toán và engagement của tenant vẫn có.

## API còn lại

Hai prefix: `/api/admin/insights` và `/api/insights/tenants/{tenantId}`. Mỗi prefix có:

| Method | Suffix | Tác dụng |
|---|---|---|
| GET | /audit | Tìm nhật ký trong phạm vi đã được cấp quyền |
| GET | /reports/{code} | Đọc báo cáo hợp lệ trong scope |
| POST | /report-exports | Tạo yêu cầu xuất báo cáo |
| POST | /audit-exports | Tạo yêu cầu xuất nhật ký CSV |
| GET | /report-exports/{id} | Theo dõi job báo cáo của người yêu cầu |
| GET | /audit-exports/{id} | Theo dõi job nhật ký của người yêu cầu |
| GET | /report-exports/{id}/download | Tải báo cáo READY còn hạn sau kiểm tra quyền/toàn vẹn |
| GET | /audit-exports/{id}/download | Tải nhật ký READY còn hạn sau kiểm tra quyền/toàn vẹn |

Tenant thêm GET `/engagement` và POST `/engagement/{companyId}/analyze`. Tổng 18 HTTP controller operations, chưa tính health. SA dùng PLATFORM/MEMBERSHIP/EVENT_AND_COMMUNICATION/TRADE_PROMOTION; AA/Staff có quyền dùng các báo cáo tenant và engagement theo gói. BUSINESS_OWNER không có màn Insights riêng.

## Web đã sửa

- `/admin/insights`: giải thích đúng số nền tảng và tổng hợp từ các hiệp hội đã đồng bộ; thêm Tải lại số liệu. Không gọi tổng này là đầy đủ mọi hiệp hội hoặc số doanh nghiệp duy nhất.
- `/admin/insights/audit`: giải thích đúng phạm vi SA; thêm Tải lại nhật ký và trạng thái đồng bộ Platform. Lỗi đồng bộ hiện cảnh báo, dữ liệu cũ vẫn xem được.
- Tách rõ cột Kết quả/Chi tiết, Việt hóa các hành động lifecycle đã xác định. Chi tiết có scope, ID hiệp hội/tài nguyên/người thực hiện, mã hành động và thời điểm đồng bộ; không bịa tên người hay hiệp hội khi DTO chỉ có ID.
- Bộ lọc cơ bản: khoảng ngày, nhóm, kết quả. Các mã chính xác/UUID nằm trong Bộ lọc nâng cao. Giải thích correlation liên kết bản ghi cùng request khi nguồn có ghi mã; không dùng nó như mã hiệp hội.
- MEMBERSHIP_CREATED đổi thành “Quan hệ hội viên tạo trong kỳ”: có thể gồm quan hệ chưa ACTIVE, không gọi nhầm là hội viên đã được kích hoạt.
- Giữ quyền theo IAM, Gateway prefix, scope và API tải file hiện tại. Không redesign phần Web khác.

## Kiểm chứng

| Kiểm tra | Kết quả |
|---|---|
| Insights unit | 21 passed, 0 failed, 0 skipped |
| Focused gRPC/refresh | 6 passed, 0 failed, 0 skipped; không cần DB test |
| Web Insights | 11 passed, 0 failed |
| Web typecheck/scoped ESLint | PASS |
| Web production build | PASS; cảnh báo bundle >500 kB hiện có |
| Insights Release | PASS, 0 errors, 0 warnings |
| PostgreSQL thật, transaction READ ONLY | SA thấy 5 bản ghi Tenant_CLOSED; hai tenant trả đúng scope, 45/20 bản ghi tại thời điểm kiểm tra |
| Báo cáo/render thật | 4 nhóm SA có dữ liệu; 12 lượt CSV/XLSX/PDF render PASS; không chứng minh HTTP export E2E |
| Đồng bộ adapter thật | UPDATED qua trust/config local hiện có; không ghi dữ liệu nghiệp vụ ở nguồn |
| Runtime sau user restart | live/ready 200; Swagger 18 paths, không còn /api/system/info, có synchronization trong AuditEventPageResult |
| Schema | HasPendingModelChanges=False; không thêm/xóa bảng/cột, không migration; giữ Outbox |

Không chạy suite PostgreSQL tạo fixture/migration trên DB người dùng, không browser/manual E2E, không commit/push. Các thay đổi local từ task khác được giữ riêng.

Để kiểm tra trên Web: mở Nhật ký kiểm toán của SA, chọn khoảng ngày chứa thao tác đóng/mở, xóa bộ lọc correlation cũ nếu có, bấm Tải lại nhật ký. Khi nguồn lỗi, giao diện báo rõ; lần tải lại trong vòng 5 giây có thể dùng kết quả đồng bộ gần nhất.
