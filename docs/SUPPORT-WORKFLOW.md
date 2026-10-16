# Luồng hỗ trợ Hiệp hội – Super Admin

## Cách sử dụng

1. AA vào **Hỗ trợ**, nhập vấn đề và gửi yêu cầu. Sau khi gửi, mở chi tiết để trao đổi, thêm ảnh.
2. SA vào **Hỗ trợ**, chọn **Tiếp nhận**; yêu cầu chuyển sang **Đang xử lý**.
3. Nếu cần thông tin, SA chọn **Yêu cầu bổ sung** và viết câu hỏi. Trạng thái là **Chờ hiệp hội phản hồi**. Khi AA trả lời, yêu cầu tự trở lại **Đang xử lý**.
4. SA nhập kết quả và đánh dấu **Đã giải quyết**. Không được đánh dấu nếu chưa có nội dung kết quả.
5. Trong 7 ngày tiếp theo, AA chọn **Đã giải quyết được** để đóng, hoặc viết vấn đề còn lại rồi chọn **Vẫn còn vấn đề** để SA xử lý tiếp.
6. Ngày thứ 5, hệ thống nhắc AA một lần. Hết 7 ngày chưa phản hồi, hệ thống tự đóng; ghi rõ **Không phản hồi**, không coi đây là AA xác nhận hài lòng.

Worker kiểm tra lịch nhắc/tự đóng mỗi 5 phút. Mỗi lần SA giải quyết lại sẽ bắt đầu thời hạn 7 ngày mới. Sau khi đã đóng, nếu phát sinh vấn đề tiếp thì tạo yêu cầu mới.

AA có thể hủy yêu cầu khi chưa được tiếp nhận. Quyền đọc/gửi vẫn kiểm tra bằng quyền IAM của hiệp hội. Không có role “kỹ thuật” mới.

## Những gì đã thay đổi

- Web AA và SA có lịch sử trao đổi, kết quả, hạn xác nhận, phản hồi và tải ảnh.
- Mỗi phản hồi tối đa 3 ảnh PNG/JPEG/WebP, mỗi ảnh tối đa 2 MiB. Ảnh chưa gửi chỉ người tải lên đọc được; ảnh bỏ dở dọn sau một ngày.
- Bỏ nút SA đóng yêu cầu và giao diện cấp/thu hồi quyền hỗ trợ. API và dữ liệu cấp quyền cũ vẫn giữ để tương thích, không xóa lịch sử.
- Thêm thông báo trong ứng dụng cho phía nhận; lịch sử và thông báo chờ gửi được lưu cùng giao dịch DB. Không gửi email trong luồng này.
- Gửi lại cùng mã yêu cầu và nội dung không tạo phản hồi trùng. Nếu dữ liệu đã thay đổi, Web yêu cầu cập nhật trước khi gửi tiếp.

## API

Service: Platform Tenant; Gateway prefix `/platform-tenant`.

| Phía | Đường dẫn gốc |
| --- | --- |
| SA | `/api/admin/support-requests/{requestId}` |
| AA | `/api/tenants/{tenantId}/support-requests/{requestId}` |

- Cả hai: GET/POST `/messages`, POST `/attachments`, GET `/attachments/{attachmentId}/download`.
- SA: POST `/start`, `/request-info`, `/resolve`. `/close` đã gỡ.
- AA: POST `/reopen`, `/confirm`; API tạo, xem, hủy yêu cầu giữ nguyên.
- Phản hồi: `{clientRequestId, version, body, attachmentIds?}`. Xác nhận: `{clientRequestId, version}`.
- GET messages: phân trang, `pageSize` 1–50, mặc định 20; mới nhất trước.
- IAM thêm API nội bộ `/api/internal/platform-tenant/support-recipients`, chỉ nhận danh tính dịch vụ Platform, có kiểm tra tenant đã ký.
- Notification thêm topic `SUPPORT_UPDATED`, chỉ nhận từ Platform bằng credential riêng.

Contract chi tiết: `contracts/api/platform-tenant.openapi.json`; Web: `contracts/openapi/support-workflow.md`.

## Database

Đã áp migration `20261015060859_SupportConversationWorkflow` vào `platform_tenant_db` local:

- Thêm bảng `support_messages`, `support_attachments`.
- Thêm 7 cột vào `support_requests`: `resolution_text`, `auto_close_at`, `reminder_sent_at`, `closed_at`, `closed_by_account_id`, `closure_reason`, `version`.
- Thêm trạng thái `WAITING_FOR_AA`; giữ các trạng thái cũ.
- Yêu cầu cũ đã giải quyết nhưng chưa có kết quả được chuyển lại đang xử lý và ghi lịch sử chuyển đổi. Không tự đóng các yêu cầu đó.
- Hai yêu cầu CLOSED cũ tại local được giữ nguyên. Không reset dữ liệu.
- EF xác nhận model không có thay đổi đang chờ so với migration mới nhất.

## Cấu hình và chạy

Local hiện tại đã bổ sung credential riêng Platform → Notification trong user-secrets, không lưu khóa vào repo. Cần khởi động lại **Platform Tenant, IAM và Notification**, rồi tải lại Web.

Máy teammate chạy lại `deploy/local-dev/Configure-LocalDevelopment.ps1` để Bootstrap cấp cấu hình. Trên môi trường khác cần:

- Platform: `NotificationSupport:BaseUrl`, `AllowedAuthority`, `KeyId`, `Credential`.
- Notification: `PlatformInternalNotification:Credentials:<KeyId>` khớp credential Platform.
- Giữ cấu hình RSA Platform → IAM đang dùng; API nhận danh sách người nhận dùng cùng trust này.
- Worker mặc định bật; có thể tắt bằng `SupportWorkflow:Enabled=false`.

## Kết quả kiểm tra ngày 15/10/2026

- Web: typecheck, eslint, production build đều qua; 366/366 test qua, trong đó 7 test mới cho hỗ trợ. Vite còn cảnh báo dung lượng chunk chung; build thành công.
- Platform: build Release qua; 10/10 test máy trạng thái qua. Chỉ chạy nhóm test thuần này, không chạy toàn integration suite tạo DB.
- PostgreSQL thật: 15 kiểm tra repository qua, gồm chống trùng, version, riêng tư ảnh, nhắc một lần, mở lại, tự đóng, outbox và ngăn khác tenant. Toàn bộ dữ liệu thử rollback, số bản ghi cũ không đổi.
- IAM: build và 50/50 unit test qua. Truy vấn người nhận SA/AA trên DB thật qua trong giao dịch chỉ đọc; tenant sai và loại người nhận sai bị từ chối.
- Notification: build và 30/30 unit test qua; kiểm tra producer đúng/sai cho thông báo hỗ trợ.
- Bootstrap: build qua.

Chưa chạy thử toàn luồng qua trình duyệt và Gateway sau khi restart, chưa kiểm chứng việc nhận chuông thông báo thực tế giữa hai tài khoản. Kiểm tra DB ở trên không gửi thông báo thật. Chưa commit/push.
