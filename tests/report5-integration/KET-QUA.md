# Kết quả rà soát và triển khai Integration — 29/10/2026

**Đã rà đủ 195 ca dự kiến. Đợt triển khai đầu chạy 46/46 test qua, 0 lỗi, 0 bỏ qua.**

Source ở worktree `E:\Project\SEP490\integration-work-20261029`, nhánh `codex/integration-tests-20261029`, dựa trên commit `c9f3f9ca8e2af2a093792666cdd7e86383287b1b`. Repo chính đang có Unit được viết song song nên không ghi đè/copy vào đó; không commit/push.

## Kế hoạch sau lọc

- 195 dòng gốc được đối chiếu một-một trong `audit-195.md/json`; không có dòng bị bỏ quên hoặc gán hai nhóm.
- Còn **122 kịch bản Integration**, gộp 193 dòng có ràng buộc thật. Hai dòng còn lại chuyển đúng tầng FE/E2E: notification deep link và browser return sau thanh toán.
- Không bỏ cả ca hỗn hợp chỉ vì Unit có tên giống. Bỏ hai tập biến thể thuần Unit ở QR/time window và policy validation; vẫn giữ phần HTTP/DB, version và side effect.
- 122 là kịch bản kế hoạch sau gộp, không phải 122 test đã chạy hoặc cam kết quota cứng. Một workflow có thể cần hơn một phép kiểm ở các ranh giới khác nhau.
- Theo assertion hiện có: **15 kịch bản đủ bằng chứng, 12 mới kiểm một phần, 95 chưa triển khai**. 46 test bao gồm cả kiểm tra nền CHECK/FK/unique/HTTP; không lấy 46 chia 122 để suy coverage.
- Giữ nguyên phạm vi **295 Unit đang triển khai**; không sửa hoặc chạy lại Unit trong lượt này.

## Kết quả thực thi

| Suite | Qua | Lỗi | Bỏ qua |
|---|---:|---:|---:|
| BizConnect.IAM.IntegrationTests | 5 | 0 | 0 |
| BizConnect.PlatformTenant.IntegrationTests | 6 | 0 | 0 |
| BizConnect.CompanyMembership.IntegrationTests | 5 | 0 | 0 |
| BizConnect.BillingPayment.IntegrationTests | 11 | 0 | 0 |
| BizConnect.CommunityEvent.IntegrationTests | 4 | 0 | 0 |
| BizConnect.B2BNetworking.IntegrationTests | 4 | 0 | 0 |
| BizConnect.Notification.IntegrationTests | 3 | 0 | 0 |
| BizConnect.InsightsAudit.IntegrationTests | 3 | 0 | 0 |
| BizConnect.Gateway.IntegrationTests | 2 | 0 | 0 |
| AI.IntegrationTests | 3 | 0 | 0 |
| **Tổng** | **46** | **0** | **0** |

## Các rủi ro đã kiểm thực tế

- IAM: login/JWT thật; refresh đồng thời chỉ một child và commit thu hồi khi phát hiện reuse; JWT cũ bị chặn sau logout/revoke.
- Billing: actual PayOsClient xác minh HMAC qua HTTP transport fixture; webhook tranh provider refresh và replay chỉ một transaction/allocation/receipt/outbox; sai chữ ký/số tiền/đơn không quyết toán; cùng bank transaction không trả hai invoice; provider timeout không thành PAID; lỗi outbox rollback toàn bộ và retry phục hồi được.
- Company: consumer handler/store trên PostgreSQL, concurrent delivery/replay/VOID cũ không tạo thêm kỳ hoặc lùi trạng thái; sự kiện sai tenant/payer ghi FAILED và không cấp quyền lợi.
- Community: stale editor không ghi đè; hai lượt bỏ phiếu chỉ một participation/ballot và ballot không nối định danh cử tri.
- B2B: cặp kết nối song song chỉ một bản ghi; xóa lịch sử phía A không xóa bên B, tin mới vẫn hiện; receipt unique.
- Support: reply replay/version conflict; resolve/reopen; lỗi outbox rollback request/version/message/event.
- Notification: actual store dedupe producer event, recipient ownership, read-all cutoff không đánh dấu tin đến sau.
- AI: actual admission lock/partial unique index với claim đồng thời, fingerprint conflict và tenant partition; full-text retrieval loại evidence ngừng/hết hạn/tenant khác; RS256 caller/tenant qua FastAPI thật.
- Gateway: Ocelot thật tới Kestrel local, loại authority headers; internal/encoded/grpc/OPTIONS bị chặn trước proxy.
- CHECK/FK/unique và RLS đọc invoice được kiểm trên PostgreSQL thật, RLS dùng role NOSUPERUSER NOBYPASSRLS.

## Phần chưa được coi là đã kiểm xong

Checkout create/recovery, merchant config/secret masking, AA/NS/SA authorization matrix đầy đủ, private-file access, event capacity/waitlist/payment consumer, quota admission, broker socket/ACK, job lease, cache/realtime và stream-abort còn trong kế hoạch. Test anonymous 401 không thay thế test sai role 403. Unique inbox không thay thế consumer/aggregate replay. Admission AI không thay thế kiểm usage reservation. Read-all cutoff hiện chưa ép cạnh tranh hai connection.

Consumer Company được gọi qua trusted handler port với Billing read fixture, chưa chạy RabbitMQ. PayOS/FCM/SMTP/model bên ngoài không bị gọi. Không chạy FE/E2E hoặc bộ Unit 295, không tuyên bố chúng pass từ kết quả Integration.

## Cô lập và tái chạy

Runner `tests/report5-integration/run.ps1` tạo PostgreSQL18+pgvector riêng, cổng loopback ngẫu nhiên, không mount dữ liệu chương trình; chạy migration cũ chỉ trong DB tạm. B2B/Insights giữ tên DB mà DI bắt buộc nhưng trong cluster kiểm thử riêng. Fixture chỉ drop DB chính nó tạo được; runner chỉ xóa container có đúng nhãn ownership/run ID. Container kiểm thử đã được dọn sau lượt chạy.

Code sản phẩm/migration/DB chương trình không bị sửa. Các lỗi phát sinh khi dựng test fixture và runner đã sửa trong test code; kết quả chấp nhận nằm tại `accepted-run`, không dùng các log thử trước để tính pass cuối cùng.

Repo chính có file Unit Platform đặt trong thư mục IntegrationTests; file đó thuộc công việc Unit đang làm dở và không được copy vào worktree này hoặc tính vào 46 Integration. Cần giữ phân loại khi ghép công việc sau này.

Bằng chứng: `accepted-run/summary.json`, 9 TRX + AI JUnit; `verification.json` đối chiếu đủ 46 ID và hash source; `implemented-tests.json` chỉ tới file/dòng và các ca gốc liên quan. `git diff --check` qua, thay đổi tracked chỉ nằm trong project Integration.
