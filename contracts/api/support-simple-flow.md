# Support đơn giản cho Business, AA và SA

Gateway prefix `/platform-tenant`. Yêu cầu có một nơi nhận cố định. Business chọn BizConnect hoặc hiệp hội liên quan; AA/nhân viên có quyền gửi mặc định tới BizConnect. Hộp thư Business → hiệp hội dành cho AA và nhân viên được cấp quyền hỗ trợ. SA chỉ xử lý yêu cầu gửi BizConnect.

## Tạo yêu cầu

- AA: `POST /api/tenants/{tenantId}/support-requests`.
- Business: `POST /api/companies/{companyId}/support-requests`.
- Body: `{subject, description, recipientTenantId?:uuid|null}`. Null gửi BizConnect. AA không được đặt recipientTenantId.
- Subject bắt buộc, tối đa 200 ký tự; description bắt buộc, tối đa 8.000 ký tự.
- Business lấy nơi nhận qua `GET /api/companies/{companyId}/support-requests/recipients`. BE kiểm tra live IAM, chủ doanh nghiệp và quan hệ với hiệp hội ACTIVE/SUSPENDED. Gửi BizConnect không phụ thuộc lookup quan hệ hiệp hội.
- Không còn category, relatedObjectId, sourceScreen hoặc occurredAt. Các nút Báo vấn đề chỉ gợi ý hiệp hội, không truyền mã nghiệp vụ.

### Ảnh đính kèm khi tạo yêu cầu

Business và AA có thể chọn tối đa 3 ảnh PNG, JPG/JPEG hoặc WebP, mỗi ảnh tối đa 2 MB ngay trong form gửi yêu cầu. Không bắt buộc đính kèm ảnh.

- Có ảnh: `POST /api/companies/{companyId}/support-requests/with-files` hoặc `POST /api/tenants/{tenantId}/support-requests/with-files`, dùng multipart/form-data với subject, description, recipientTenantId (nếu gửi hiệp hội) và trường files lặp lại cho mỗi ảnh. Giới hạn toàn request 7 MiB.
- Không có ảnh: tiếp tục dùng POST JSON hiện tại. Không gửi dữ liệu ảnh trong JSON.
- Backend kiểm tra số lượng, dung lượng, MIME và chữ ký nội dung ảnh. File PDF và nội dung giả mạo ảnh bị từ chối.
- Yêu cầu, message CREATED, ảnh và outbox được lưu cùng transaction. Ảnh gắn vào message CREATED, đọc qua API messages và tải bằng API attachments hiện có, với quyền đọc yêu cầu tương ứng.
- Dùng bảng support_attachments hiện có, không thêm cột/bảng hay yêu cầu migration mới cho phần gửi ảnh này. Web hỗ trợ Business/AA; Mobile hỗ trợ Business.
- Ảnh trong lịch sử trao đổi hiển thị dạng thu nhỏ. Web bấm ảnh để mở cửa sổ có nút phóng to/thu nhỏ; Mobile chạm ảnh để mở toàn màn hình, kéo và phóng to bằng hai ngón tay. Client lấy bytes qua API attachments có xác thực hiện có rồi hiển thị trong bộ nhớ, không mở hộp thoại lưu file. Web hủy request đang chờ và giải phóng blob URL khi rời yêu cầu; Mobile giữ bytes trong widget của yêu cầu. API phân quyền và cấu trúc DB giữ nguyên.

## Ba trạng thái

`OPEN` (Chờ xử lý) → `IN_PROGRESS` (Đang xử lý) → `RESOLVED` (Đã giải quyết).

Người gửi trả lời khi OPEN không tự tiếp nhận yêu cầu. Phản hồi đầu tiên của bên nhận tự chuyển OPEN → IN_PROGRESS. Bên nhận được đánh dấu đã giải quyết bất cứ lúc nào khi yêu cầu chưa kết thúc; kết quả kèm theo không bắt buộc.

Hai bên trả lời lần lượt: gửi xong thì chờ bên kia phản hồi rồi mới gửi tiếp.

RESOLVED là kết thúc: không trả lời thêm và không mở lại. Nếu vẫn cần hỗ trợ, người gửi tạo yêu cầu mới.

Khi yêu cầu vừa thay đổi ở phía bên kia (409), Web tự tải nội dung mới nhất và giữ nguyên phần đang soạn để người dùng đọc lại rồi gửi.

Không có bước tiếp nhận riêng, chờ bổ sung, hủy, xác nhận đóng, nhắc xác nhận hoặc tự đóng theo thời gian. Không phân công/chuyển tiếp yêu cầu. AA cần SA hỗ trợ thì tạo yêu cầu khác và trả lời Business tại yêu cầu ban đầu.

## API trao đổi

Base người gửi: `/api/tenants/{tenantId}/support-requests/{id}` hoặc `/api/companies/{companyId}/support-requests/{id}`.
Base SA: `/api/admin/support-requests/{id}`.
Base AA nhận Business: `/api/tenants/{tenantId}/support-inbox/{id}`.

- GET chi tiết và `/messages?page=1&pageSize=20` giữ nguyên phân trang và kiểm tra quyền.
- POST `/messages`: cả hai bên; POST `/resolve`: chỉ bên nhận.
- Body thao tác: `{clientRequestId, version, body, attachmentIds?}`. Nội dung tối đa 8.000 ký tự, bắt buộc khi gửi `/messages`, không bắt buộc khi `/resolve`; tối đa 3 ảnh.
- Cùng clientRequestId và nội dung trả kết quả hiện có; đổi nội dung cùng mã hoặc version cũ trả 409. Quyền người gửi/bên nhận luôn được kiểm tra trước khi thao tác.
- Upload/download ảnh PNG/JPEG/WebP tối đa 2 MB giữ API `/attachments` và `/attachments/{attachmentId}/download`. Ảnh chưa gắn chỉ người upload được đọc; ảnh đã gắn chỉ các bên có quyền đọc yêu cầu được truy cập. Dọn ảnh chưa dùng sau một ngày không thay đổi trạng thái yêu cầu.
- Mỗi thay đổi ghi lịch sử và outbox cùng transaction. Thông báo cập nhật trong ứng dụng không chép nội dung riêng tư.

SA danh sách: GET `/api/admin/support-requests/page?search=&status=&channel=&page=1&pageSize=20`. Chỉ có AA_TO_SA/BUSINESS_TO_SA. AA nhận: GET `/api/tenants/{tenantId}/support-inbox`. Business danh sách và AA danh sách đã gửi giữ API hiện có. Response chi tiết gồm id, người gửi/nơi nhận, subject, description, status, createdAt, resolvedAt, resolutionText, version và channel suy ra; không có trường phân loại, ngữ cảnh hoặc cấp quyền hỗ trợ.

Danh sách SA, danh sách AA đã gửi, hộp thư AA nhận và danh sách Business đều có `lastAuthorRole` (AA/SA/BUSINESS, bỏ qua dòng SYSTEM) và `lastMessageAt` của tin trả lời mới nhất; cả hai null khi chưa có trả lời.

AA/nhân viên dùng TENANT_SUPPORT_READ và TENANT_SUPPORT_CREATE. Hộp thư Business cũng dùng hai quyền này; SA không đọc thư riêng Business → AA. Mobile chỉ hỗ trợ Business. Các thao tác hỗ trợ không tự cấp quyền hoặc thay đổi dữ liệu hội viên/hóa đơn.

## API và dữ liệu đã bỏ

Loại bỏ `/options`, `/targets`, `/{id}/context`, `/start`, `/request-info`, `/confirm`, `/cancel`, `/reopen`, `/access-grants` cùng DTO/service/lookup/UI cũ. Không còn quyền TENANT_SUPPORT_CANCEL trong catalog đang dùng. Khi IAM khởi động, AuthorizationSeeder xóa quyền này cùng các mapping role/permission_scope cũ trong transaction; các quyền còn lại được giữ nguyên.

Migration `20261026145800_SimplifySupportWorkflow` của Platform Tenant:

- Bỏ bảng support_access_grants và 9 cột support_requests: category, related_object_id, source_screen, occurred_at, auto_close_at, reminder_sent_at, closed_at, closed_by_account_id, closure_reason; bỏ constraint/index cũ và thêm constraint 3 trạng thái.
- Trước khi bỏ, lưu thông tin cũ vào message SYSTEM LEGACY_METADATA/LEGACY_ACCESS (chia đoạn nếu cần). Giữ toàn bộ yêu cầu, mô tả, người gửi/nơi nhận, message và ảnh cũ.
- WAITING_FOR_AA → IN_PROGRESS; CLOSED/CANCELLED → RESOLVED. Lịch sử ghi rõ trạng thái/lý do cũ; yêu cầu từng hủy không bị tuyên bố đã khắc phục mà có kết quả giải thích rằng đã hủy theo luồng cũ.
- Tăng version để client cũ không ghi đè; ngừng gửi outbox nhắc/tự đóng còn chờ. Không gửi thông báo mới cho các dòng lưu lịch sử của migration.
- Down bị chặn vì không thể khôi phục an toàn luồng cũ từ cấu trúc mới; muốn quay lại phải dùng backup trước migration.

Migration chạy trong database Platform Tenant dùng chung; không cần tenant-schemas cutover/upgrade cho thay đổi Support này. Cập nhật đồng thời BE, Web và Mobile rồi restart Platform Tenant và IAM.
