# Insights & Audit — báo cáo cập nhật 11/10/2026

## Kết quả và giới hạn

Đã sửa Backend/Web, kiểm tra build/focused tests và chạy đồng bộ thật qua S2S trên stack local. Chỉ ghi projection vào Insights; không sửa dữ liệu nghiệp vụ tại nguồn. Lịch đồng bộ đã cấu hình trong user-secrets local và có hiệu lực khi Insights nạp bản build mới. Không sửa Mobile hoặc schema.

## Thay đổi Backend

- Báo cáo MEMBERSHIP, EVENT_AND_COMMUNICATION, TRADE_PROMOTION, PAYMENT là thống kê cơ bản: vẫn kiểm tra role, permission và tenant nhưng không yêu cầu ADVANCED_ANALYTICS.
- ENGAGEMENT, danh sách rủi ro và phân tích lại vẫn yêu cầu ADVANCED_ANALYTICS. Tải tệp ENGAGEMENT kiểm tra lại quyền lợi này từ loại báo cáo đã lưu trong job.
- Xuất báo cáo/nhật ký, tra cứu trạng thái và tải tệp vẫn yêu cầu REPORT_EXPORT ở tenant. Đọc audit không bị chặn theo gói. API admin không phụ thuộc gói tenant.
- Không ghi AUDIT_SEARCH cho tìm kiếm thông thường cấp nền tảng; vẫn ghi SA tra cứu audit trong scope tenant. Bằng chứng xuất dữ liệu và các sự kiện nghiệp vụ giữ nguyên.
- Yêu cầu xuất báo cáo không có dữ liệu bị từ chối ngay với 409 REPORT_DATA_UNAVAILABLE, trước khi tạo job. Worker vẫn kiểm tra dữ liệu lần nữa khi xử lý.
- Worker xuất ghi JobId và mã lỗi an toàn vào log; không ghi payload, token hay exception body.
- Snapshot có nhãn bắt đầu LOCAL DEMO - được loại khỏi kết quả báo cáo và xuất báo cáo. Hai snapshot demo trước đó không bị xóa khỏi DB.
- Thêm OwnerSyncWorker, mặc định tắt; dùng lại OwnerProjectionSync với RS256, allowlist nguồn, tenant isolation, kiểm tra contract, chống replay và REST fallback có giới hạn.

## Thay đổi Web

- SA hiển thị PLATFORM và tổng hợp MEMBERSHIP, EVENT_AND_COMMUNICATION, TRADE_PROMOTION từ snapshot tenant đã đồng bộ. Không hiển thị PAYMENT ở SA vì chưa có nguồn thống kê riêng phí nền tảng.
- Bỏ thông báo kỹ thuật PLATFORM AGGREGATION CONTRACT GAP khỏi giao diện.
- Hiển thị capturedAt cũ nhất trong các dòng đóng góp để dữ liệu mới không che nguồn cũ. Tổng hợp trả aggregationScope=SYNCED_TENANTS và sourceTenantCount; UI ghi rõ chưa bảo đảm bao phủ mọi hiệp hội.
- Hiển thị lý do rõ ràng khi Backend trả REPORT_DATA_UNAVAILABLE.
- Audit có cột Kết quả và Chi tiết riêng. Hành động đóng/mở hiệp hội, kết quả và loại người thực hiện dùng nhãn tiếng Việt; mã gốc và scope nằm trong chi tiết. Nút Xem sự kiện cùng mã vẫn là bộ lọc correlation, không phải API chi tiết mới. Bộ lọc UUID/chính xác nằm trong Bộ lọc nâng cao.
- Mô tả tài chính ghi rõ tiền thu thành công chưa trừ hoàn tiền/điều chỉnh, không gọi là doanh thu thuần.

## Nguồn dữ liệu đã đối chiếu trong source

| Nguồn | Snapshot / evidence | Phạm vi |
|---|---|---|
| Platform | Hiệp hội/kỳ đăng ký hoạt động; tenant-history | PLATFORM và tenant |
| IAM | outbox evidence | PLATFORM và tenant theo contract nguồn |
| Company | Hội viên; membership-history | Tenant |
| Community | Sự kiện/nội dung/đăng ký/điểm danh/khảo sát; event-created, attendance | Tenant |
| B2B | Nhu cầu/cơ hội/kết nối/lịch hẹn/kết quả; connection-history, meeting-history | Tenant |
| Billing | Hóa đơn và tiền thu; invoice-history | Tenant |
| AI | Điểm/rủi ro gắn kết qua analyzer hiện có | Tenant + Company |

OwnerProjectionSync chỉ chấp nhận scope PLATFORM cho Platform/IAM. Billing source yêu cầu tenant; không giả định tenant=null là doanh thu phí nền tảng. Nhánh báo cáo admin mới tổng hợp snapshot tenant ngay trong Insights, không mở rộng quyền đọc DB service nguồn. Chỉ lấy dimension NONE, chọn gauge mới nhất mỗi tenant, cộng flow theo kỳ. Không cộng cả tổng và phân nhóm tier. Số hội viên là số quan hệ hội viên trong hiệp hội, không phải số doanh nghiệp duy nhất. Không so sánh kỳ trước khi chưa có cơ chế xác nhận cùng phạm vi tenant.

Thêm TENANTS_TOTAL tại Platform và EVENT_TOTAL tại Community; đây là mã chỉ số mới trong catalog, không phải table/column hoặc API endpoint mới. Catalog có 20 định nghĩa thay vì 18. Hai nguồn phải nạp build mới để trả các chỉ số bổ sung; lần xác minh S2S đã dùng các chỉ số có trên process đang chạy.

## Cấu hình lịch đồng bộ mới

Các key thuộc Insights Service:

- OwnerSync:Schedule:Enabled = true để bật (mặc định false).
- OwnerSync:Schedule:IntervalSeconds = 900 (tối thiểu 60).
- OwnerSync:Schedule:LookbackDays = 2 (1..31, gồm ngày UTC hiện tại).
- OwnerSync:Schedule:MaxPages = 100 (1..10000).
- OwnerSync:Schedule:TenantIds = danh sách UUID tenant được vận hành cho phép đồng bộ; không tự dò bằng cách đọc DB service khác.

Cần các cấu hình OwnerSync hiện có: Issuer, KeyId, PrivateKeyPath, BaseUrl/AllowedAuthority của từng nguồn và trust tương ứng tại nguồn. HTTP local chỉ khi cấu hình cho phép và Development. Không đưa private key vào tài liệu hoặc git.

Worker chạy tuần tự, lỗi một nguồn không bỏ qua các nguồn khác; lần sau thử lại. Snapshot theo ngày có thể ghi lại idempotent; evidence scan bị giới hạn trang và không báo hoàn tất nếu còn cursor. Chỉ số trạng thái hiện tại không được dựng ngược lịch sử từ trạng thái hôm nay.

## Audit Outbox

Trong source Insights, OutboxMessage chỉ có entity, DbSet, mapping/index/constraint, migration và readiness kiểm tra bảng. Chưa thấy publisher, worker phát hoặc code Add vào DbSet này. Kênh IAM outbox trong OwnerProjectionSync là nguồn IAM, không phải Outbox của Insights.

Giữ bảng hiện tại: chưa xác nhận mọi phụ thuộc vận hành ngoài repo. DB local có 0 bản ghi Outbox. Chưa có migration xóa bảng. ReportExportJob và AuditExportJob giữ riêng.

## Kiểm chứng

| Kiểm tra | Kết quả |
|---|---|
| Insights UnitTests Release | 12 passed, 0 failed |
| GrpcReconciliationTests (không cần DB) | 4 passed, 0 failed |
| Insights solution Release | 0 errors, 0 warnings |
| Web insights.test.tsx | 10 passed, 0 failed |
| Web TypeScript + production build | PASS; cảnh báo bundle >500 kB |
| Scoped ESLint | PASS |
| Git diff whitespace check | PASS |
| PostgreSQL integration suite | Chưa chạy: fixture yêu cầu isolated DB và tự migrate; không dùng DB người dùng cho suite này |
| Đồng bộ Platform | PASS: 2 snapshots thật, 22 evidence |
| Đồng bộ Company/Community/B2B/Billing | PASS cho 2 tenant: tương ứng 4/5/5/2 snapshot mỗi tenant; 0 evidence mới |
| Đọc báo cáo thật bằng ReportingStore | PASS trong transaction READ ONLY; 2 hiệp hội ACTIVE, 2 kỳ ACTIVE, 3 quan hệ hội viên ACTIVE, 1 nội dung xuất bản |
| Render dữ liệu thật | 12 lượt PASS: 4 nhóm báo cáo × CSV/XLSX/PDF; không ghi file/DB trong bước đọc này |
| Schema model | HasPendingModelChanges=False; giữ 8 bảng nghiệp vụ |
| Export job HTTP/download qua Web | Chưa thực hiện E2E sau build mới |

Test mới bảo vệ: export thiếu dữ liệu không tạo job; audit search thường không tạo log phụ; SA xem audit tenant vẫn lưu dấu vết. Test package tiếp tục kiểm tra tenant isolation, entitlement engagement và export.

## Phần chưa hoàn tất ở mức vận hành

1. Insights, Platform và Community đang chạy cần nạp build mới. Worker lịch mới chưa được quan sát qua nhiều chu kỳ trên process thật; danh sách tenant đồng bộ cấu hình rõ trong user-secrets, không tự mở quyền cho tenant mới.
2. Tổng hợp hội viên/sự kiện/B2B đã triển khai cho tenant có snapshot; báo cáo riêng phí nền tảng chưa triển khai.
3. Chi tiết lỗi job FAILED cũ chưa có trường lưu trong DB; lỗi mới có log an toàn, thiếu dữ liệu được báo ngay khi yêu cầu.
4. Worker lịch mới đã build nhưng chưa được kiểm chứng chạy nhiều chu kỳ với các service thật.

Không tuyên bố bao phủ mọi tenant hoặc mọi hành động nghiệp vụ. 0 evidence ở nguồn nghĩa là không có bản ghi trong kênh đã đọc, không chứng minh mọi loại sự kiện đã được instrument đầy đủ.

## Quy tắc BA/SRS và ma trận quyền lợi cập nhật

| Yêu cầu | SA | AA / CUSTOM Staff có permission | Quyền lợi gói |
|---|---|---|---|
| Nhật ký kiểm toán | Scope nền tảng; có thể truy cập scope tenant theo quyền | Chỉ đúng tenant | Đọc là cơ bản |
| Báo cáo hội viên/sự kiện/B2B/thanh toán tenant | Tổng hợp các nhóm đã có nguồn; chưa có tài chính nền tảng | Chỉ đúng tenant và permission đọc tương ứng | Cơ bản |
| Engagement / phân tích lại | Qua scope tenant được phép | Chỉ đúng tenant | ADVANCED_ANALYTICS; AI giữ kiểm tra vận hành/entitlement riêng hiện có |
| Xuất báo cáo cơ bản | Permission xuất + permission đọc | Permission xuất + permission đọc | REPORT_EXPORT |
| Xuất engagement | Scope tenant được phép | Đúng tenant | REPORT_EXPORT + ADVANCED_ANALYTICS |
| Xuất audit | Permission audit + xuất | Đúng tenant | REPORT_EXPORT |

Đây là bản cập nhật yêu cầu để đưa vào BA/SRS. Không chỉnh sửa các file Word/Excel tài liệu cá nhân nằm ngoài repository trong task này.
