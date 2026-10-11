# Chạy BizConnect AI Service trên máy khác

Hướng dẫn theo source hiện tại của `services/ai-service`. Áp dụng cho Windows,
macOS/Linux và Docker; thay đường dẫn, PostgreSQL và đường dẫn public key theo máy.
Không chép `.venv` từ máy khác vì môi trường Python phụ thuộc hệ điều hành.

## 1. Chuẩn bị

- Python **3.12** (project yêu cầu `>=3.12,<3.13`).
- PostgreSQL và database **`ai_db`** đã được cấp sẵn, với user có quyền cần thiết.
- Public RSA PEM của những Backend caller được phép gọi AI, tối thiểu RSA 2048 bit.
- Nếu dùng AI local: Ollama đang chạy và model đã được tải vào Ollama.

AI Service chạy riêng bằng Python, không dùng `dotnet run`.

| Kết nối | Địa chỉ local | Điều kiện |
| --- | --- | --- |
| HTTP API | `http://127.0.0.1:5901` | Uvicorn được chạy bằng lệnh dưới đây |
| gRPC | `localhost:5900` | Chỉ mở khi `AI_GRPC_ENABLED=true` |
| Swagger | `http://127.0.0.1:5901/swagger` | Development/Test |
| Ollama | `http://localhost:11434/v1` | AI chạy trực tiếp trên host, Ollama publish 11434 |

## 2. Cài môi trường Python một lần

Chạy tại **thư mục gốc Backend repo**.

Windows PowerShell:

```powershell
cd services/ai-service
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --upgrade pip
.\.venv\Scripts\python.exe -m pip install -e ".[dev]"
.\.venv\Scripts\python.exe -m pip check
```

macOS/Linux:

```bash
cd services/ai-service
python3.12 -m venv .venv
./.venv/bin/python -m pip install --upgrade pip
./.venv/bin/python -m pip install -e '.[dev]'
./.venv/bin/python -m pip check
```

Không cần activate `.venv`; gọi đúng Python bên trong `.venv` để tránh dùng nhầm
Python toàn máy. Khi dependencies thay đổi, chạy lại lệnh `pip install -e`.

## 3. Cấu hình local

### Cách A — hạ tầng Development có sẵn của BizConnect trên Windows

Repo có hai script:

- `deploy/local-dev/Configure-LocalDevelopment.ps1`: chuẩn bị cấu hình Development
  cho nhiều Backend service, public/private RSA riêng từng caller và user-secrets .NET.
  Chỉ chạy khi cần setup hạ tầng local; script này không chỉ cấu hình AI.
- `deploy/local-dev/Start-Ai.ps1`: đọc cấu hình đã lưu ở
  `%LOCALAPPDATA%\BizConnect\DevelopmentInfrastructure\ai.environment.json` rồi chạy AI.

Từ thư mục gốc Backend, nếu đã setup hạ tầng:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Ai.ps1
```

Nếu chưa setup và muốn dùng script chung, cấu hình ConnectionStrings Development
cho Platform với PostgreSQL local hiện có trước, rồi chạy:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\deploy\local-dev\Configure-LocalDevelopment.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Ai.ps1
```

Script chuẩn bị chỉ tái sử dụng thông tin PostgreSQL đã cấu hình để trỏ AI tới
`ai_db`; không thay thế việc cấp database hoặc apply migration. Các Backend caller
đang chạy cần restart để nạp user-secrets mới. Không chạy setup lại mỗi lần restart AI.

### Cách B — `.env` cho Windows, macOS/Linux hoặc launcher riêng

Tạo `services/ai-service/.env` từ `.env.example` **chỉ khi chưa có `.env`**.
Không overwrite file cấu hình đang sử dụng. Source hiện tại tự đọc `.env` tại thư
mục AI Service; biến môi trường process có độ ưu tiên cao hơn. Chạy từ thư mục
AI Service để đường dẫn tương đối và Alembic ổn định.

Các field chính dưới đây đều có trong `app/core/config.py`. Giá trị trong dấu
`<...>` phải được thay bằng cấu hình thật của máy, không dùng nguyên placeholder:

```dotenv
AI_ENVIRONMENT=Development
ConnectionStrings__DefaultConnection=postgresql+asyncpg://<DB_USER>:<URL_ENCODED_PASSWORD>@127.0.0.1:5432/ai_db
DevelopmentSeed__Enabled=false
AI_DEV_OLLAMA_ENABLED=false
AI_MAINTENANCE_ENABLED=false

AI_IAM_ISSUER=<SAME_ISSUER_AS_BACKEND_SERVICE_JWT>
AI_IAM_AUDIENCE=<SAME_AI_AUDIENCE_AS_BACKEND_SERVICE_JWT>
AI_ALLOWED_SERVICE_SUBJECTS=platform-tenant-service,company-membership-service,community-event-service,insights-audit-service
AI_ADMIN_SERVICE_SUBJECTS=platform-tenant-service
AI_PLATFORM_ENTITLEMENT_KEY_ID=<PLATFORM_AI_KEY_ID>
AI_INSIGHTS_ENGAGEMENT_KEY_ID=<INSIGHTS_AI_KEY_ID>
AI_IAM_TRUSTED_KEYS_JSON='[{"kid":"<PLATFORM_AI_KEY_ID>","public_key_path":"<PLATFORM_PUBLIC_PEM_PATH>"},{"kid":"<COMPANY_AI_KEY_ID>","public_key_path":"<COMPANY_PUBLIC_PEM_PATH>"},{"kid":"<COMMUNITY_AI_KEY_ID>","public_key_path":"<COMMUNITY_PUBLIC_PEM_PATH>"},{"kid":"<INSIGHTS_AI_KEY_ID>","public_key_path":"<INSIGHTS_PUBLIC_PEM_PATH>"}]'

AI_GRPC_ENABLED=true
AI_GRPC_PORT=5900
AI_GRPC_ALLOW_DEVELOPMENT_HTTP=true
```

- Trong JSON, dùng đường dẫn tuyệt đối với `/`, ví dụ `C:/BizConnect/keys/platform-public.pem`
  hoặc `/home/user/bizconnect-keys/platform-public.pem`.
- Mỗi `kid` phải khớp JWT caller thực sự ký; `issuer` và `audience` cũng phải khớp.
  Không dùng JWT đăng nhập người dùng làm JWT service.
- AI chỉ nhận **public key** để xác thực. Private key ký JWT nằm ở Backend caller.
- Khi dùng key ring `AI_IAM_TRUSTED_KEYS_JSON`, ring thay thế cặp legacy
  `AI_IAM_EXPECTED_KID` / `AI_IAM_PUBLIC_KEY_PATH`; có thể bỏ hai dòng legacy khỏi `.env`.
- Password PostgreSQL có ký tự đặc biệt phải URL-encode. Không dùng chuỗi connection
  kiểu .NET `Host=...;Database=...` cho AI.
- Không commit `.env`, API key hoặc file cấu hình chứa password. Giữ cấu hình ổn định
  qua restart; không sinh RSA key mới mỗi lần chạy.

Nếu chỉ cần HTTP/REST, đặt `AI_GRPC_ENABLED=false` và cấu hình caller dùng REST.
Muốn dùng gRPC thì caller phải trỏ `localhost:5900` với chế độ Development HTTP phù hợp.

## 4. Kiểm tra migration trước khi chạy

Lệnh kiểm tra, không tạo migration mới:

```powershell
.\.venv\Scripts\python.exe -m alembic current
.\.venv\Scripts\python.exe -m alembic heads
```

macOS/Linux thay executable bằng `./.venv/bin/python`. Nếu database chưa ở head và
được phép cập nhật schema, apply **migration đã có trong source**:

```powershell
.\.venv\Scripts\python.exe -m alembic upgrade head
```

Lệnh `upgrade head` ghi schema/data theo nội dung migration, bao gồm migration xóa
nếu source có; kiểm tra/backup database cần giữ trước khi apply. Hướng dẫn này không
yêu cầu tạo database mới, `revision --autogenerate`, reset, drop hoặc truncate.
Startup Uvicorn không tự apply migration.

## 5. Chạy và restart

Windows, tại `services/ai-service`:

```powershell
.\.venv\Scripts\python.exe -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header
```

macOS/Linux, tại cùng thư mục:

```bash
./.venv/bin/python -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 --no-access-log --no-server-header
```

Giữ terminal mở. Restart bằng **Ctrl+C tại terminal AI**, chờ process dừng rồi chạy
lại đúng lệnh hoặc `Start-Ai.ps1` đã dùng trước đó. Không chạy cả hai launcher đồng thời.
Không dùng `--reload`/nhiều worker với cùng cổng gRPC; mỗi process sẽ muốn bind 5900.

Không cần migration lại chỉ vì restart. Dù seed tắt, startup có cơ chế recovery cho
execution/token reservation bị stale; đây là hành vi runtime hiện có, không phải seed.

## 6. Xác nhận service và quản trị Provider/Model

Windows:

```powershell
(Invoke-WebRequest http://127.0.0.1:5901/health -UseBasicParsing).StatusCode
(Invoke-WebRequest http://127.0.0.1:5901/health/ready -UseBasicParsing).StatusCode
```

macOS/Linux:

```bash
curl -i http://127.0.0.1:5901/health
curl -i http://127.0.0.1:5901/health/ready
```

Cả hai nên trả **200**. Readiness kiểm tra kết nối database; không thay thế kiểm tra
migration, JWT trust, provider/model hoặc quyền lợi của gói.

Web quản trị đi theo luồng **Web → Gateway → PlatformTenant → AI**, không gọi trực
tiếp private AI API. Platform local phải có AI BaseUrl `http://localhost:5901/`,
AllowedAuthority tương ứng và JWT service khớp cấu hình ở bước 3. Nếu vừa sửa Backend,
restart PlatformTenant để nạp API mới.

Vào **SA → Quản trị AI → Provider & Model** để cấu hình provider/model và bấm kiểm
tra kết nối. Nếu Ollama trên Docker publish 11434 nhưng AI chạy trên host: LOCAL,
OPENAI_COMPATIBLE, URL `http://localhost:11434/v1`; tên model phải đúng model đã cài,
ví dụ `qwen2.5:3b`. Provider cần API key dùng `secretReference=env://TEN_BIEN`; cung cấp
biến đó cho process AI rồi restart, không lưu API key trực tiếp vào metadata DB.

## 7. Chạy bằng Docker nếu cần

Từ thư mục gốc repo:

```bash
docker build -t bizconnect-ai:local services/ai-service
docker run --rm --name bizconnect-ai-local --env-file /absolute/path/ai.docker.env -p 127.0.0.1:5901:8080 -p 127.0.0.1:5900:5900 --mount type=bind,source=/absolute/path/public-keys,target=/keys,readonly bizconnect-ai:local
```

Tạo file `ai.docker.env` riêng: cùng key cấu hình bước 3, nhưng không bao giá trị bằng
dấu nháy theo cú pháp `.env` Python; `AI_IAM_TRUSTED_KEYS_JSON` ghi JSON một dòng.
Public key paths phải là `/keys/...`, đọc được bởi container user UID 1654.

- PostgreSQL trên host Docker Desktop: dùng `host.docker.internal` thay `127.0.0.1`.
  Linux Docker Engine cần cấu hình host gateway hoặc mạng phù hợp.
- PostgreSQL/Ollama cùng Docker network: thêm `--network <EXISTING_NETWORK>` và dùng
  service/container DNS, ví dụ `postgres:5432`, `http://ollama:11434/v1`.
- `localhost` bên trong container là container AI, không phải host hay Ollama.
- Docker image mặc định Production. Local phải đặt `AI_ENVIRONMENT=Development`
  nếu dùng gRPC HTTP. Production cần trust đầy đủ, TLS gRPC certificate/private key
  (`AI_GRPC_TLS_CERT_PATH`, `AI_GRPC_TLS_KEY_PATH`) và secret deployment riêng.
- Không tạo PostgreSQL/container database mới chỉ để chạy AI nếu database đã tồn tại.

## 8. Lỗi thường gặp

| Lỗi | Kiểm tra |
| --- | --- |
| `No module named uvicorn` | Đang dùng Python trong `.venv` chưa, đã `pip install -e` chưa |
| Python version không được hỗ trợ | Dùng đúng Python 3.12, không dùng 3.13+ |
| Cổng 5901/5900 đã được sử dụng | Dừng đúng process AI cũ, không dừng service khác |
| `/health/ready` 503 | Database/host/user/password/network; dùng đúng URL asyncpg |
| `AI_AUTH_CONFIGURATION_INVALID` | Public PEM tồn tại, đường dẫn đúng OS/container, không phải private PEM |
| 401/403 khi gọi private API | JWT issuer/audience/kid/subject và dedicated key phải khớp |
| Web `AI_ADMIN_UNAVAILABLE` | AI đã chạy, BaseUrl Platform đúng, trust và response AI hợp lệ |
| Không gửi được request model | Provider đang bật, model tồn tại, gói có AI_ACCESS và policy/token hợp lệ |

Hướng dẫn chỉ cài/chạy service; không tự seed account, provider thật hoặc entitlement.
