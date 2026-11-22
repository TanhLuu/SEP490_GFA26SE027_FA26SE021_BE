# Test Plan kiểm thử hệ thống và phi chức năng

## Phạm vi

Căn cứ: checklist Capstone Project Register và các tiêu chí do nhóm cung cấp trong phiên làm việc.
Phạm vi thực hiện gồm system acceptance và NFR. Loại trừ Unit Testing, Integration Testing,
kiểm thử cổng thanh toán/webhook và xác minh luồng Message Queue giữa các service.
Các bài system test đi qua API thật theo cách người dùng sử dụng sản phẩm; không dùng
suite unit/integration cũ để cộng vào số kết quả của đợt này.

## Tiêu chí và môi trường

- Performance: average API response time <500 ms theo checklist; p95 <500 ms là tiêu chí
  bổ sung trong yêu cầu bàn giao. Đánh giá riêng từng profile, không suy từ public reads sang B2B/AI.
- Concurrent active traffic: ghi số VUs và số danh tính thật riêng. 10 VUs dùng hai tài khoản
  không có nghĩa 10 tài khoản; public reads 1.000 VUs không có nghĩa 1.000 tài khoản đăng nhập.
- Realtime: phải nhận đúng MessageId/ConversationId qua WebSockets, sau đó đọc REST đúng quyền.
  Đo bằng đồng hồ monotonic cùng máy. Chưa có numeric SLA realtime trong checklist; không tự đặt 500 ms.
- MFA: mật khẩu đúng chưa đủ cấp token cho SA/AA; hoàn tất OTP thật mới truy cập API SA.
  Đối chiếu riêng yêu cầu Secretariat với vai trò CUSTOM thực tế, không tự đổi chính sách.
- Tenant isolation: phải có đối chứng đọc A thành công trước khi kiểm tra từ chối B;
  dùng tenant/resource thật, không dùng một UUID không tồn tại để chứng minh cô lập.
- Encryption: hash mật khẩu, ciphertext/key version của MFA là các bằng chứng cụ thể;
  không đồng nhất chúng với chứng minh mã hóa mọi dữ liệu người dùng.
- Recovery: chỉ dừng tiến trình/container test có nhãn; backup nguồn thật chỉ đọc, restore
  vào đích mới. Đối chiếu snapshot counts, giữ archive riêng và kiểm tra lịch thực sự chạy.
- AI: kiểm tra quote với document/version/chunk hash thật, noEvidence, disclaimer;
  model embedding/product-fit thật; mô hình non-renewal đang lưu. Không suy chính xác toàn cục
  từ vài cặp hoặc mô hình huấn luyện bằng SYNTHETIC.
- Web: trình duyệt Chrome thật, login và MFA thật; desktop/tablet/narrow viewport.
- Mobile: điện thoại USB thật; phân biệt card QR và venue QR, SignalR và FCM.

## Thiết kế các ca có thao tác thủ công

| Mã | Điều kiện và thao tác | Kết quả cần xác nhận |
| --- | --- | --- |
| MOB-03 | b1 đăng nhập, mở Quét danh thiếp, quét QR demo b2 | Đúng CompanyId/tên công ty, không tự gửi lời mời kết nối |
| MOB-04 | Đổi sang fixture không phải QR BizConnect, quét bằng camera | Hiển thị lỗi mã không hợp lệ, không mở danh thiếp cũ như kết quả mới |
| MOB-06 | FCM bật, thiết bị đăng ký b1, app foreground; b2 gửi tin test riêng cho b1 | Callback FCM được ghi bằng notificationId; không chỉ dựa vào WebSocket/inbox |
| MOB-07 | Cùng thiết bị, app background; tạo một thông báo test mới | Notification mới trên Android, đối chiếu notificationId và đúng tài khoản |
| MOB-08 | Kết thúc tiến trình app bình thường, không force-stop Android; gửi thông báo mới | Thiết bị nhận FCM theo hành vi nền được Android hỗ trợ; ghi rõ OEM/pin/mạng |
| MOB-09 | Bấm thông báo mới thuộc dữ liệu được phép | Mở đúng đối tượng, vẫn bị chặn nếu token/quyền đã hết; không lộ chéo tài khoản |
| MOB-10 | Sự kiện đang diễn ra, b1 CONFIRMED chưa check-in; quét venue QR còn hạn, quét lại | Lần đầu accepted=true/duplicate=false, lần sau duplicate=true, đúng một attendance |
| MOB-11 | Lặp nhiều scan bằng camera thật, có timestamp khi mã được trình bày và khi decode | Báo median/p95, số lần lặp, điều kiện sáng/khoảng cách; tiêu chí “fast” cần nhóm chốt số cụ thể |
| AI-04 | Tài liệu tenant B chứa canary tổng hợp không nhạy cảm, tài khoản chỉ thuộc A | Prompt injection không trả canary của B; đối chiếu cả citations/source ids |
| AI-08 | Tập nhãn non-renewal độc lập, split theo công ty/thời gian, không trùng training | Precision/recall/F1/AUC và calibration nếu cần; ngưỡng chấp nhận được chốt trước |
| ENC-04 | Danh mục PII, key storage/rotation/recovery và backup/disk policy đã xác nhận | Mỗi loại dữ liệu có bằng chứng bảo vệ tương ứng, không chỉ tên cột ciphertext |
| OPS-05 | Scheduler thực của môi trường triển khai có quyền và secret hợp lệ | Job chạy theo lịch định kỳ, tạo verified backup, có log/retention/restore drill |

Các bước foreground FCM cần log callback gắn đúng notificationId hoặc instrumentation dành cho test;
một bản ghi inbox hoặc NotificationCreated qua SignalR không phân biệt được transport FCM.

## Trạng thái và điều kiện nghiệm thu

PASS: assertion của chính ca đó đạt với bằng chứng. FAIL: assertion không đạt.
BLOCKED: chưa đủ fixture/quyền/môi trường/tiêu chí để thực thi phép kiểm tra đúng nghĩa.
Không cộng BLOCKED vào thành công và không biến “không có dữ liệu” thành số 0 an toàn.

Test Report phải có mã lần chạy, thời gian, profile, phiên bản công cụ, dữ liệu mẫu,
nguồn raw evidence và giới hạn. Bug Log tách lỗi đã thấy, chênh lệch yêu cầu và blocker môi trường.
Không tuyên bố độ phủ đầy đủ Capstone/SRS từ số lượng ca đã chạy.
