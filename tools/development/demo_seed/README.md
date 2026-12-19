# Bộ seed dữ liệu demo BizConnect

Tạo bộ dữ liệu demo đầy đủ **qua API thật của hệ thống đang chạy**, nên dữ liệu được mã hóa đúng khóa của máy chạy seed.

Bộ seed tạo:
- **30 hiệp hội** aa1–aa30. Hiệp hội 1 là Hiệp hội Doanh nghiệp Quận Tân Bình (`tanbinh`), hiệp hội 2 là Hiệp hội Doanh nghiệp Hòa Bình (`hoabinh`). Mỗi hiệp hội có:
  - 4 gói hội viên giá 2.000 đ,
  - tài khoản nhận tiền PayOS,
  - 5 nhân sự `aaNc1`–`aaNc5` với 5 vai trò khác nhau.
- **105 doanh nghiệp** `b1`–`b105@gmail.com`, đều có hồ sơ đã duyệt (riêng b23 để chờ SA duyệt) và bài BUY/SELL.
- **Hội viên** cho các hiệp hội. Hiệp hội 1 và 2 có đủ các trường hợp: đơn chờ duyệt, đơn đã rút, đơn bị từ chối, lời mời, chờ đóng phí, đình chỉ, đã hủy, sắp hết hạn.
- **Nội dung:**
  - tin tức, thông báo, sự kiện (có vé thu phí),
  - khảo sát, biểu quyết,
  - kết nối B2B kèm hội thoại và lịch hẹn,
  - yêu cầu hỗ trợ, tài liệu trợ lý AI.

Mật khẩu chung cho mọi tài khoản tạo ra: **Test@12345**. Danh sách tài khoản được ghi vào `TAI_KHOAN_DEMO.md` sau khi chạy xong.

> Hướng dẫn từng bước để chạy trên máy khác: [docs/CHAY-SEED-DEMO.md](../../../docs/CHAY-SEED-DEMO.md).

## Yêu cầu

- Các service, Gateway, PostgreSQL và RabbitMQ đang chạy trên **DB mới** và đã chạy migration.
- Seed nền tự nạp một lần khi khởi động service sau migration; cũng có thể nạp trước bằng `powershell -NoProfile -ExecutionPolicy Bypass -File tools/seed-system.ps1`. Demo chỉ sử dụng danh mục hệ thống, không tạo lại ngành nghề, đơn vị tính hoặc định nghĩa tính năng/hạn mức.
- Super Admin tạo theo cách cũ: bootstrap theo [SUPER-ADMIN-BOOTSTRAP.md](../../../docs/SUPER-ADMIN-BOOTSTRAP.md) (mục 10 của tài liệu cấu hình lần đầu), rồi cài MFA. Bộ seed không tạo SA.
- .NET 8 SDK, để build 2 công cụ phụ trong `tools/`:
  - `hasher`: băm mật khẩu bằng chính `AccountPasswordHasher` của IAM.
  - `rewrap`: chép khóa PayOS của tài khoản nhận tiền sang các hiệp hội khác, dùng `MerchantCipher` của Billing và user-secrets của máy.
- Python 3.12 có `httpx`, `asyncpg`, `pillow`. Có thể dùng `services/ai-service/.venv`.
- Tùy chọn: Ollama chạy model chat và model nhúng cho trợ lý AI.

## Biến môi trường

| Biến | Ý nghĩa |
|---|---|
| `SEED_SA_EMAIL`, `SEED_SA_PASSWORD` | Super Admin của máy chạy seed (thiếu thì sẽ hỏi). Mã MFA luôn được hỏi khi chạy. |
| `SEED_GATEWAY` | Mặc định `https://localhost:5000` |
| `SEED_PG_HOST`, `SEED_PG_PORT`, `SEED_PG_USER`, `SEED_PG_PASSWORD` | Mặc định `127.0.0.1`, `5432`, `postgres`, `12345` |
| `SEED_PAYOS_CLIENT_ID`, `SEED_PAYOS_API_KEY`, `SEED_PAYOS_CHECKSUM_KEY`, `SEED_BANK_BIN`, `SEED_BANK_NAME`, `SEED_ACCOUNT_NUMBER`, `SEED_ACCOUNT_HOLDER` | Tài khoản PayOS test, dùng làm tài khoản nhận tiền của nền tảng và của mọi hiệp hội |
| `SEED_SMTP_USERNAME`, `SEED_SMTP_PASSWORD`, `SEED_SMTP_FROM_EMAIL`, `SEED_SMTP_FROM_NAME`, `SEED_SMTP_HOST`, `SEED_SMTP_PORT` | SMTP được cấu hình và bật ở bước cuối. Mặc định host `smtp.gmail.com:587` |
| `SEED_OLLAMA_URL`, `SEED_CHAT_MODEL`, `SEED_EMBED_MODEL` | Mặc định `http://localhost:11434/v1`, `qwen2.5:3b`, `qwen3-embedding:0.6b` |

**Khóa PayOS** đã được lưu sẵn trong `secrets.local.json` (tài khoản PayOS test đang dùng). Bộ seed tự đọc file này khi không đặt biến `SEED_PAYOS_*`.
File này nằm trong `.gitignore`, nên **không được commit**. Muốn chạy seed trên máy khác thì chép file này sang bằng tay (qua kênh riêng, không gửi lên GitHub).
Mật khẩu SMTP và mật khẩu SA không được lưu: chỉ truyền qua biến môi trường hoặc nhập lúc chạy.

## Chạy

```powershell
cd tools/development/demo_seed
$env:SEED_SA_EMAIL = "sa@example.com"
# đặt thêm SEED_PAYOS_* và SEED_SMTP_* nếu muốn
..\..\..\services\ai-service\.venv\Scripts\python.exe seed_demo.py check   # kiểm tra trước
..\..\..\services\ai-service\.venv\Scripts\python.exe seed_demo.py all
```

Có thể chạy từng bước: `catalog businesses associations memberships content b2b extras finalize renewal_history`.
Bước `renewal_history` chỉ ghi DB, không cần SA; có thể chạy riêng trên DB đã có dữ liệu demo (seed đợt nào cũng được): `python renewal_history.py check` để kiểm tra điều kiện (bảng Insights, gói theo tháng, số hội viên) mà không ghi gì, rồi `python renewal_history.py`. Đặt `$env:PYTHONIOENCODING="utf-8"` nếu console báo lỗi tiếng Việt.

- **Chạy lại an toàn:** mục nào xong rồi sẽ được bỏ qua. Tiến độ lưu trong `.seed_state/state.json`.
- **Thời gian:** khoảng 2–3 giờ. IAM giới hạn mỗi IP 10 lần đăng nhập, 30 lần refresh và 5 lần MFA mỗi phút; bộ seed tự giãn nhịp dưới các giới hạn này. Trong lúc seed chạy, đăng nhập trên trình duyệt có thể tạm bị chặn vì dùng chung IP.
- **Mã MFA của SA được hỏi:** lúc bắt đầu, khi lưu tài khoản nhận tiền của nền tảng, và khi phiên SA hết hạn.

## Những gì bộ seed ghi trực tiếp vào DB

Các bước dưới đây trong thực tế cần một hệ thống bên ngoài, nên bộ seed ghi trực tiếp, đúng như code của service sẽ ghi:

- **Xác minh email:** tương đương nhập đúng mã gửi qua email.
- **Mật khẩu Test@12345** cho AA và nhân sự: thay mật khẩu tạm vốn được gửi qua email.
- **Kết quả "PayOS đã thu tiền":** hóa đơn PAID, giao dịch, biên lai và sự kiện `billing.invoice.status_changed.v1`. Mã đơn có chữ cái nên worker đối soát không hỏi PayOS. Phần kích hoạt gói phía sau vẫn do code thật xử lý.
- **Chép tài khoản nhận tiền** của hiệp hội 1 sang 29 hiệp hội còn lại, mã hóa lại bằng công cụ `rewrap`.
- **Lùi kỳ hội viên** của 4 doanh nghiệp để tạo trường hợp "sắp hết hạn".
- **Lịch sử gia hạn mô phỏng** (`renewal_history`) tạo các kỳ gói tháng đã qua và quan sát hoạt động trước khi hết hạn. Mỗi quan sát có cờ demo để nguồn huấn luyện `OBSERVED` loại ra. Bước này tôn trọng lựa chọn chia sẻ dữ liệu của hiệp hội và gắn lại nhãn cho các quan sát do phiên bản cũ sinh.
- Trên DB đã seed, chạy `python renewal_history.py mark-demo` để đếm các quan sát cũ cần gắn nhãn. Sau khi kiểm tra số lượng, dùng `python renewal_history.py mark-demo --apply` trên đúng DB demo để cập nhật nhãn. Lệnh này nhận diện các dòng do script sinh bằng ID xác định và chỉ cập nhật trường mô phỏng trong JSON.

## Sửa dữ liệu của bộ seed cũ

Bộ seed cũ (tháng 10) để lại 2 chỗ sai mà luồng hiện tại không tạo ra:
- **Doanh nghiệp b1–b20** (gồm 4 tài khoản email nhóm): chỉ được xác minh công ty, không có hồ sơ đăng ký, nên báo *cần Super Admin duyệt hồ sơ* khi gia nhập hiệp hội.
- **Hiệp hội Doanh nghiệp Quận Tân Bình**: đang hoạt động nhưng chưa có hồ sơ pháp lý được duyệt, nên không hiện *Đã xác minh*.

`deploy/demo-snapshot/repair_legacy_data.sh` bổ sung các bản ghi còn thiếu (hồ sơ đã duyệt, lịch sử, giấy tờ sẵn có). Script chạy lại nhiều lần không tạo trùng. **Job `demo-restore` tự chạy script sau mỗi lần khôi phục**, nên `docker compose up -d` trên máy mới hay server cũ đều có dữ liệu đã sửa. Chạy tay khi cần:

```bash
bash deploy/demo-snapshot/repair_legacy_data.sh --local --dry-run   # máy phát triển: chỉ liệt kê
bash deploy/demo-snapshot/repair_legacy_data.sh --local             # máy phát triển: ghi
bash deploy/demo-snapshot/repair_legacy_data.sh --server            # server, tại gốc repo BE
```

Tài khoản đã tự tạo thêm một hồ sơ khác được liệt kê ở mục *Skipped* và phải xử lý riêng.

## Lưu ý

- **SMTP được tắt trong suốt quá trình seed**, nên không email nào được gửi. Các địa chỉ `aaN@gmail.com`, `bN@gmail.com` là hộp thư Gmail thật của người khác: sau khi bật lại SMTP, tránh dùng chức năng gửi email tới chúng.
- **MFA của AA:** bộ seed tạm cài MFA để thao tác thay AA, rồi gỡ ở bước `finalize`. Lần đăng nhập đầu, AA sẽ được yêu cầu tự cài MFA.
- **File tạm:** token và khóa TOTP tạm nằm trong `%LOCALAPPDATA%\Temp\bizconnect-seed` và được xóa ở bước `finalize`.

Model AI được chuẩn bị trong cấu hình triển khai. Seed catalog chỉ tạo quyền lợi và lượt sử dụng, không tạo/sửa model, provider hoặc số suất.
