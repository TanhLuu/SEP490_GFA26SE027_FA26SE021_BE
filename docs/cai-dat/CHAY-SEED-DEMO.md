# Chạy bộ seed dữ liệu demo trên máy khác

Hướng dẫn tạo bộ dữ liệu demo đầy đủ trên máy của bạn, bằng bộ seed trong `tools/development/demo_seed`. Bộ seed gọi **API thật** của hệ thống đang chạy, nên mọi dữ liệu được mã hóa bằng khóa của chính máy bạn.

Sau khi chạy xong, máy bạn có:

- **30 hiệp hội** (`aa1@gmail.com` … `aa30@gmail.com`). Mỗi hiệp hội có 4 gói hội viên giá 2.000 đ, tài khoản nhận tiền PayOS và 5 nhân sự `aaNc1` … `aaNc5` với 5 vai trò khác nhau.
- **105 doanh nghiệp** (`b1@gmail.com` … `b105@gmail.com`), có hồ sơ đã duyệt và bài mua/bán.
- **Hội viên, nội dung và các trường hợp để thử:** đơn chờ duyệt, lời mời, chờ đóng phí, đình chỉ, sắp hết hạn; sự kiện, khảo sát, biểu quyết, kết nối B2B, yêu cầu hỗ trợ.

Mật khẩu chung của mọi tài khoản được tạo: **`Test@12345`**.

> Bộ seed **không tạo Super Admin**. SA vẫn tạo theo cách cũ (bước 2).

---

## 1. Máy cần có sẵn

Làm xong [CAU-HINH-BACKEND-LAN-DAU.md](CAU-HINH-BACKEND-LAN-DAU.md) tới hết mục 11. Cụ thể:

- [ ] Docker đang chạy PostgreSQL (`postgres-pgvector`), Redis, RabbitMQ; tùy chọn có Ollama.
- [ ] Đủ 9 database và **đã áp migration**. Nên dùng DB mới, chưa có dữ liệu demo.
- [ ] Khóa mã hóa đã đặt trong user-secrets (mục 5), gồm cả `CredentialEncryption` của Billing.
- [ ] Cả 8 service .NET, AI service và Gateway đều đang chạy. Mở `https://localhost:5000/iam/health` thấy `200`.
- [ ] Đã cài .NET SDK 8 và có môi trường Python của AI: `services/ai-service/.venv`, đã có sẵn `httpx`, `asyncpg`, `pillow`.
- [ ] Nếu muốn trợ lý AI trả lời được: Ollama đã pull model `qwen2.5:3b` và `qwen3-embedding:0.6b` (mục 3.5).

## 2. Tạo Super Admin (cách cũ)

1. Làm theo **mục 10** của tài liệu cấu hình lần đầu, hoặc theo [SUPER-ADMIN-BOOTSTRAP.md](SUPER-ADMIN-BOOTSTRAP.md).
2. Mở Web (`http://localhost:5173`) và đăng nhập SA **một lần**: đổi mật khẩu tạm và cài MFA bằng ứng dụng xác thực.

> Phải làm bước 2.2 trước khi chạy seed. Bộ seed chỉ đăng nhập được SA đã đổi mật khẩu và đã có MFA.

## 3. Chép file khóa PayOS

File `tools/development/demo_seed/secrets.local.json` chứa thông tin tài khoản PayOS test. File này **không có trong Git**, vì nó nằm trong `.gitignore`.

- Xin file từ trưởng nhóm qua kênh riêng (Zalo, Drive riêng…) rồi đặt vào `tools/development/demo_seed/`.
- **Không commit, không gửi file này lên GitHub hay nhóm chat công khai.**
- Nếu không có file: hệ thống vẫn seed được phần lớn, nhưng nền tảng và các hiệp hội sẽ không có tài khoản nhận tiền, nên bước tạo hiệp hội sẽ dừng ở bước thanh toán gói nền tảng. Cách khác là đặt các biến `SEED_PAYOS_*` (xem bảng ở bước 4).

## 4. Đặt biến môi trường

Mở PowerShell tại thư mục gốc Backend:

```powershell
cd <đường-dẫn>\SEP490_GFA26SE027_FA26SE021_BE

# Bắt buộc
$env:SEED_SA_EMAIL = '<email SA đã tạo ở bước 2>'

# Mật khẩu superuser PostgreSQL của máy bạn (tạo ở mục 3.1 của tài liệu cấu hình)
$infraEnv = Join-Path $env:LOCALAPPDATA 'BizConnect\DevelopmentInfrastructure\infrastructure.secrets.env'
$env:SEED_PG_PASSWORD = ((Get-Content $infraEnv | Where-Object { $_ -like 'POSTGRES_PASSWORD=*' }) -split '=', 2)[1]

# Tùy chọn: SMTP được cấu hình và bật ở bước cuối
# $env:SEED_SMTP_USERNAME = '<gmail gửi thư>'
# $env:SEED_SMTP_PASSWORD = '<mật khẩu ứng dụng Gmail>'
```

> Nếu file `infrastructure.secrets.env` của bạn nằm chỗ khác, hãy tự gán `$env:SEED_PG_PASSWORD` bằng mật khẩu user `postgres` của container.

| Biến | Bắt buộc | Mặc định / ý nghĩa |
|---|---|---|
| `SEED_SA_EMAIL` | Có | Email SA. Mật khẩu SA được hỏi ẩn khi chạy; hoặc đặt `SEED_SA_PASSWORD`. |
| `SEED_PG_PASSWORD` | Có | Mặc định `12345` |
| `SEED_PG_HOST`, `SEED_PG_PORT`, `SEED_PG_USER` | Không | Mặc định `127.0.0.1`, `5432`, `postgres` |
| `SEED_GATEWAY` | Không | Mặc định `https://localhost:5000` |
| `SEED_PAYOS_CLIENT_ID`, `SEED_PAYOS_API_KEY`, `SEED_PAYOS_CHECKSUM_KEY`, `SEED_BANK_BIN`, `SEED_BANK_NAME`, `SEED_ACCOUNT_NUMBER`, `SEED_ACCOUNT_HOLDER` | Không | Dùng thay cho `secrets.local.json` |
| `SEED_SMTP_USERNAME`, `SEED_SMTP_PASSWORD`, `SEED_SMTP_FROM_EMAIL`, `SEED_SMTP_FROM_NAME` | Không | Không đặt thì giữ nguyên SMTP của máy |
| `SEED_OLLAMA_URL`, `SEED_CHAT_MODEL`, `SEED_EMBED_MODEL` | Không | `http://localhost:11434/v1`, `qwen2.5:3b`, `qwen3-embedding:0.6b` |

## 5. Chạy

```powershell
cd .\tools\development\demo_seed
$py = '..\..\..\services\ai-service\.venv\Scripts\python.exe'

& $py .\seed_demo.py check   # kiểm tra: Gateway, DB, build công cụ, đăng nhập SA, có PayOS/SMTP chưa
& $py .\seed_demo.py all     # chạy toàn bộ
```

- **Khi chạy, màn hình sẽ hỏi:**
  - mật khẩu SA (nếu chưa đặt `SEED_SA_PASSWORD`);
  - **mã MFA hiện tại của SA**: lúc bắt đầu, khi lưu tài khoản nhận tiền của nền tảng, và khi phiên SA hết hạn giữa chừng. Nhập mã 6 số đang hiện trong ứng dụng xác thực rồi Enter.
- **Thời gian:** khoảng **2–3 giờ**. IAM giới hạn mỗi IP 10 lần đăng nhập và 5 lần MFA mỗi phút, nên bộ seed tự chạy chậm lại. Trong lúc đó, đăng nhập trên trình duyệt có thể tạm bị chặn.
- **Không tắt service** trong lúc chạy. Có thể để máy chạy nền, nhưng thỉnh thoảng phải quay lại để nhập mã MFA khi được hỏi.

Các bước của `all`, chạy lần lượt:

| Bước | Làm gì |
|---|---|
| `catalog` | Tắt SMTP tạm thời; tạo ngành nghề, đơn vị "Tấn", tính năng, hạn mức, 2 gói nền tảng, model AI, tài khoản nhận tiền của nền tảng |
| `businesses` | Tạo b1–b105, nộp hồ sơ doanh nghiệp, SA duyệt (riêng b23 để chờ duyệt) |
| `associations` | Tạo aa1–aa30: hồ sơ pháp lý, mua gói nền tảng, nhận diện, gói hội viên, tài khoản nhận tiền, nhân sự |
| `memberships` | Cho doanh nghiệp vào hiệp hội, gồm cả các trường hợp ở hiệp hội 1 và 2 |
| `content` | Tin tức, thông báo, sự kiện, khảo sát, biểu quyết, và hoạt động của hội viên |
| `b2b` | Bài mua/bán, kết nối giữa các cặp mua – bán khớp nhau, tin nhắn, lịch hẹn |
| `extras` | Yêu cầu hỗ trợ, tài liệu trợ lý AI, các mục chờ SA duyệt |
| `finalize` | Gỡ MFA tạm của AA, bật SMTP (nếu có biến), xuất `TAI_KHOAN_DEMO.md`, xóa token tạm |

## 6. Nếu bị dừng giữa chừng

Cứ chạy lại đúng lệnh `all`, hoặc chỉ các bước còn lại, ví dụ `& $py .\seed_demo.py memberships content b2b extras finalize`.

- Những gì đã tạo xong sẽ được bỏ qua. Tiến độ lưu ở `tools/development/demo_seed/.seed_state/state.json`.
- Muốn chạy lại từ đầu trên **DB mới**: xóa thư mục `.seed_state` rồi chạy `all`.
- Chưa chạy `finalize` mà dừng hẳn: chạy riêng `& $py .\seed_demo.py finalize`, để SMTP được bật lại và token tạm bị xóa.

## 7. Kiểm tra sau khi chạy

- Mở `tools/development/demo_seed/TAI_KHOAN_DEMO.md`: có danh sách tài khoản, mật khẩu và các trường hợp để thử.
- **Đăng nhập thử:**
  - AA: Web, `aa1@gmail.com` / `Test@12345`. Lần đầu hệ thống yêu cầu cài MFA, đây là bình thường.
  - Nhân sự: Web, `aa1c2@gmail.com` / `Test@12345`, vào thẳng.
  - Doanh nghiệp: app mobile, `b41@gmail.com` / `Test@12345`.
- **Cổng hiệp hội:** `http://tanbinh.localhost:5173` (hiệp hội 1), `http://hoabinh.localhost:5173` (hiệp hội 2).
- **Thử thanh toán PayOS thật 2.000 đ:** đăng nhập `b69@gmail.com` hoặc `b70@gmail.com` (đang chờ đóng phí ở hiệp hội 1), vào Hội viên & Gói rồi mua gói.

## 8. Lỗi thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| `check` báo lỗi Gateway | Chưa chạy Gateway hoặc service. Mở `https://localhost:5000/iam/health` để kiểm tra. |
| Lỗi kết nối DB hoặc `password authentication failed` | Sai `SEED_PG_PASSWORD` (xem bước 4). |
| `login ...: 401` khi đăng nhập SA | Sai mật khẩu, hoặc SA chưa đổi mật khẩu tạm và cài MFA (bước 2.2). |
| `/iam/api/auth/mfa/verify: 401` | Mã MFA đã hết hạn hoặc vừa dùng. Chờ mã mới rồi chạy lại lệnh. |
| `429 Too Many Requests` | Bộ seed tự chờ rồi thử lại; không cần làm gì. |
| Dừng ở `associations` với lỗi tài khoản nhận tiền | Thiếu `secrets.local.json` hoặc `SEED_PAYOS_*` (bước 3). |
| `MERCHANT_ENCRYPTION_UNAVAILABLE` | Billing chưa có khóa `CredentialEncryption` trong user-secrets (mục 5 của tài liệu cấu hình). |
| Build `hasher` hoặc `rewrap` lỗi | Kiểm tra `dotnet --version` là 8.x, và đường dẫn repo còn đủ thư mục `services`. |
| Trợ lý AI không trả lời | Ollama chưa chạy hoặc chưa pull model. Seed vẫn chạy, chỉ phần AI không trả lời được. |

## 9. Lưu ý an toàn

- Các email `aaN@gmail.com`, `bN@gmail.com` là **hộp thư Gmail thật của người khác**. SMTP được tắt trong suốt lúc seed. Sau khi bật lại, đừng dùng chức năng gửi email tới các tài khoản này.
- Không commit `secrets.local.json`, `.seed_state/` hay `TAI_KHOAN_DEMO.md`. Cả ba đã nằm trong `.gitignore`.
- Thanh toán có sẵn trong dữ liệu demo được ghi nhận trực tiếp, không đi qua PayOS thật. Thanh toán bạn tự thực hiện sau đó sẽ đi qua PayOS như bình thường.

Chi tiết kỹ thuật của bộ seed: [tools/development/demo_seed/README.md](../../tools/development/demo_seed/README.md).
