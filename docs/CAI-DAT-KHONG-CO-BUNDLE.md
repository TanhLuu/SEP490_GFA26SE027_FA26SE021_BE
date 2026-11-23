# Cài đặt khi không có bundle dữ liệu

`docker compose up -d` (server) và `docker compose -f compose.build.yml up -d` (build từ source) đều lấy **toàn bộ cấu hình và khóa** từ bundle riêng tư (`bundle.zip`, hoặc image `bizconnect-demo-data` dựng từ nó). Git không chứa các giá trị này. Tài liệu này dùng khi **không có bundle**: máy mới, nhóm khác, hoặc cần một môi trường sạch với khóa mới.

Cách làm: dựng một **máy nguồn** Windows theo [CAU-HINH-BACKEND-LAN-DAU.md](CAU-HINH-BACKEND-LAN-DAU.md). Script ở đó tự sinh mọi khóa và lưu ngoài Git. Sau đó **xuất bundle** từ máy này rồi chạy Docker như bình thường.

```
Dựng máy nguồn (mục 1)  →  Dữ liệu ban đầu (mục 2)  →  Xuất bundle (mục 3)  →  Chạy bằng Docker (mục 4)
```

> Quy ước an toàn: mật khẩu, khóa và bundle **không commit, không dán vào chat, không công khai**. Package `bizconnect-demo-data` trên GHCR phải để **private**.

---

## 0. Biến môi trường cần để chạy

Mỗi container nhận cấu hình qua biến môi trường. Khi chạy local, các giá trị nằm trong user-secrets của .NET và `%LOCALAPPDATA%\BizConnect\...`. Khi chạy Docker, chúng nằm trong bundle. Hệ thống có khoảng 700 biến, chia thành các nhóm:

| Nhóm | Biến (tiền tố) | Service dùng | Bắt buộc | Tạo bằng |
|---|---|---|---|---|
| Mật khẩu hạ tầng | `POSTGRES_PASSWORD`, `<SERVICE>_DB_PASSWORD` (9 DB), `RABBITMQ_DEFAULT_USER/PASS`, `REDIS_CACHE_PASSWORD`, `REDIS_CONTROL_PASSWORD` | postgres, rabbitmq, redis | Có | Mục 3.1 tài liệu cài lần đầu |
| Kết nối DB | `ConnectionStrings__DefaultConnection` (mỗi service một user riêng, không phải superuser) | 8 service .NET, ai | Có | Mục 4 |
| Redis, RabbitMQ | `Redis__*`, `RabbitMQ__*` | 8 service .NET | Có | Mục 9 |
| Token người dùng | `Jwt__*` (cặp khóa RSA của IAM, issuer, audience); service khác giữ public key | iam và mọi service | Có | `Configure-LocalDevelopment.ps1` (mục 5.1) |
| Xác thực giữa service | `*ServiceAuthentication__*`, `*LookupAuthentication__*`, `PlatformServiceCredentials__*`, `AI_IAM_TRUSTED_KEYS_JSON`… (khoảng 20 cặp khóa RSA) | mọi service | Có | `Configure-LocalDevelopment.ps1` |
| Mã hóa dữ liệu | `PersonalData__*` (PII), `MfaEncryption__*`, `CredentialEncryption__*` (SMTP, PayOS), `CheckIn__*` (mã QR) | iam, platform, company, billing, notification, community | Có | `Configure-LocalDevelopment.ps1` (mục 5.1–5.2) |
| HTTPS nội bộ | `Kestrel__*`, `SSL_CERT_FILE` | service .NET, ai | Có | `export.py` tự tạo CA và chứng chỉ khi xuất bundle |
| Địa chỉ service | `IamApi__*`, `BillingApi__*`, `AiServiceAuthentication__BaseUrl`, `AI_LOCAL_OLLAMA_URL`… | mọi service | Có | `export.py` chuyển `localhost` sang tên container |
| Lưu file | `PrivateFileStorage__*`, `DocumentStorage__*`, `Exports__*` | platform, company, community, insights | Có | Mặc định trong appsettings; Docker dùng named volume |
| PayOS nền tảng | `PayOS__*` (Client ID, API Key, Checksum Key, link trả về, webhook) | billing-payment | Khi thanh toán | Tài khoản PayOS, mục 12 |
| Push Android | `Push__Fcm__*`, `GOOGLE_APPLICATION_CREDENTIALS` | notification | Khi cần push | File khóa Firebase Admin, mục 12 và [CAU-HINH-FCM.md](CAU-HINH-FCM.md) |
| Tên miền | `BIZCONNECT_DOMAIN`, `BIZCONNECT_PUBLIC_URL` | traefik, web, link PayOS/email | Có (server) | `deploy/server.conf`, hoặc `.env` trên server |
| SA đầu tiên | `BootstrapSuperAdmin__*` | iam | Chỉ một lần | Mục 10, tự gỡ sau khi tạo |

Một số cấu hình **không phải biến môi trường** mà lưu trong database, SA nhập trên web sau khi chạy:
- SMTP: Thông báo → Cấu hình email.
- Nhà cung cấp và chính sách AI: Quản trị AI.
- Tài khoản nhận tiền PayOS.
- Gói nền tảng.

Chúng đi theo database khi xuất bundle.

---

## 1. Dựng máy nguồn

Làm theo [CAU-HINH-BACKEND-LAN-DAU.md](CAU-HINH-BACKEND-LAN-DAU.md), **mục 1 đến 11**:

1. Cài Docker Desktop, .NET SDK 8, Python 3.12 (mục 1).
2. Sinh mật khẩu hạ tầng, chạy container PostgreSQL + pgvector (đặt tên `postgres-pgvector`), Redis, RabbitMQ, Ollama (mục 3).
3. Lưu connection string (mục 4).
4. Chạy `powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Configure-LocalDevelopment.ps1`. Script sinh toàn bộ khóa RSA, khóa mã hóa và trust giữa service; khóa đã có thì giữ nguyên (mục 5).
5. Cài AI service, áp migration, cấu hình Redis/RabbitMQ (mục 6–9).
6. Tạo Super Admin (mục 10).
7. Chạy các service và kiểm tra `/health/ready` đều trả 200 (mục 11).

## 2. Dữ liệu ban đầu

Chọn một trong hai:

- **Môi trường sạch:** chỉ có SA và danh mục tham chiếu. Đăng nhập SA rồi cấu hình AI, SMTP, PayOS theo mục 12 của tài liệu cài lần đầu.
- **Có dữ liệu demo:** chạy bộ seed qua API thật (30 hiệp hội, 105 doanh nghiệp…) theo [CHAY-SEED-DEMO.md](CHAY-SEED-DEMO.md).

## 3. Xuất bundle

1. **Dừng toàn bộ API và AI service** (đóng các cửa sổ `Start-Service.ps1`, `Start-Ai.ps1`). Script từ chối xuất khi DB còn kết nối ghi. Giữ các container hạ tầng chạy.
2. Từ thư mục gốc repo BE:

   ```powershell
   $py = 'services/ai-service/.venv/Scripts/python.exe'
   & $py -m pip install cryptography          # nếu venv chưa có
   & $py deploy/demo-snapshot/export.py --container postgres-pgvector
   ```

   Script đọc user-secrets (chỉ đọc), dump 9 database, đóng gói file nghiệp vụ, khóa, chứng chỉ HTTPS nội bộ và cấu hình Docker vào `deploy/demo-snapshot/bundle/`, đồng thời tạo `deploy/demo-snapshot/bundle.zip`. Cả hai đều bị Git bỏ qua.
3. Nếu `bundle/` đã tồn tại từ lần trước, script dừng lại. Đổi tên thư mục cũ, hoặc dùng `--output <thư mục mới>` (bundle.zip được tạo cạnh thư mục đó).

## 4. Chạy bằng Docker

**Trên máy có source (build từ source):** giữ `deploy/demo-snapshot/bundle/` rồi chạy

```bash
docker compose -f compose.build.yml up -d --build
```

**Trên server (image GHCR):**

1. Vào repo BE trên GitHub → Releases → release riêng tư `demo-snapshot` → thay asset `bundle.zip` bằng file vừa xuất.
2. Vào Actions → **Demo Data Image** → Run workflow trên `main`. Đợi workflow hoàn tất (xanh).
3. Trên server, trong thư mục repo BE:

   ```bash
   git pull
   docker compose down -v      # xóa volume cũ: snapshot mới không ghi đè lên database đang có dữ liệu
   docker compose up -d
   ```

   `down -v` **xóa toàn bộ dữ liệu trên server**. Chỉ bỏ qua bước này khi server chưa từng chạy.
4. Kiểm tra bằng `docker compose ps -a`: `demo-config` và `demo-restore` phải ở trạng thái `Exited (0)`, các service ở trạng thái `healthy`.

Những thứ cần làm **ngoài** bundle trên server:
- `docker login ghcr.io` bằng token có quyền `read:packages`;
- tên miền trong `deploy/server.conf`, hoặc `.env` ở gốc repo trên server;
- DNS hoặc Cloudflare trỏ `<domain>` và `*.<domain>` về server;
- webhook PayOS `https://<domain>/billing-payment/api/billing/payos/webhook`.

---

## 5. Lưu ý

- **Sao lưu khóa cùng dữ liệu.** Bundle chứa key ring mã hóa PII, MFA và credential. Mất khóa thì dữ liệu đã mã hóa không đọc lại được. Không chạy lại `Configure-LocalDevelopment.ps1` theo kiểu xóa khóa cũ khi đã có dữ liệu.
- **Đổi khóa thật** (PayOS, Firebase, SMTP): cập nhật trên máy nguồn rồi xuất lại bundle (mục 3–4). Server chỉ nhận khi image `bizconnect-demo-data` được build lại.
- Redis, hàng đợi RabbitMQ và model Ollama không nằm trong bundle. Container tự khởi tạo Redis và RabbitMQ, còn hai model `qwen2.5:3b` và `nomic-embed-text` được pull tự động.
- Lỗi thường gặp khi dựng máy nguồn: xem mục 15 của [CAU-HINH-BACKEND-LAN-DAU.md](CAU-HINH-BACKEND-LAN-DAU.md).
