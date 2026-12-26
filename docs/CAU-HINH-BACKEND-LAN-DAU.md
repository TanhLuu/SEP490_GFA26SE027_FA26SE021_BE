# Cài đặt Backend lần đầu (BizConnect)

Hướng dẫn dựng **toàn bộ Backend chạy local** trên một máy Windows mới: hạ tầng, database, khóa bảo mật, migration, AI, chạy service và cấu hình nghiệp vụ. Làm lần lượt từ trên xuống; mỗi bước chỉ cần làm **một lần trên mỗi máy**.

> Quy ước an toàn
> - Mọi mật khẩu, khóa, token nằm **ngoài Git**: trong user-secrets của .NET hoặc `%LOCALAPPDATA%\BizConnect\...`. Không commit, không dán vào chat.
> - Các khóa ở đây chỉ dùng cho **Development**. Không mang lên server.
> - Mọi lệnh chạy bằng **PowerShell tại thư mục gốc repo Backend** (`SEP490_GFA26SE027_FA26SE021_BE`), trừ khi ghi khác.

---

## Mục lục

0. [Tổng quan hệ thống và công nghệ](#0-tổng-quan-hệ-thống-và-công-nghệ)
1. [Cài phần mềm](#1-cài-phần-mềm)
2. [Lấy code và biến dùng chung](#2-lấy-code-và-biến-dùng-chung)
3. [Hạ tầng Docker: PostgreSQL + pgvector, Redis, RabbitMQ, Ollama](#3-hạ-tầng-docker)
4. [Database: 9 DB, user riêng từng service, connection string](#4-database)
5. [Khóa bảo mật và kết nối giữa các service](#5-khóa-bảo-mật-và-kết-nối-giữa-các-service)
6. [Cài AI service (Python)](#6-cài-ai-service-python)
7. [Áp migration](#7-áp-migration)
8. [Schema riêng theo hiệp hội (multi-tenant)](#8-schema-riêng-theo-hiệp-hội)
9. [Redis, RabbitMQ, giám sát (Prometheus/Grafana)](#9-redis-rabbitmq-giám-sát)
10. [Tạo Super Admin](#10-tạo-super-admin)
11. [Chạy Backend](#11-chạy-backend)
12. [Cấu hình nghiệp vụ sau khi chạy: AI, Email, PayOS, FCM](#12-cấu-hình-nghiệp-vụ-sau-khi-chạy)
13. [Dữ liệu mẫu (seed)](#13-dữ-liệu-mẫu-seed)
14. [Tùy chọn: subdomain qua Traefik, backup, test tải](#14-tùy-chọn)
15. [Kiểm tra và lỗi thường gặp](#15-kiểm-tra-và-lỗi-thường-gặp)

**Tóm tắt nhanh:** cài phần mềm → chạy container PostgreSQL/Redis/RabbitMQ/Ollama → tạo connection string → `Configure-LocalDevelopment.ps1` → khóa dữ liệu cá nhân → cài AI → migration → tạo SA → chạy service → SA cấu hình AI/SMTP/thanh toán.

---

## 0. Tổng quan hệ thống và công nghệ

Backend gồm **Gateway + 8 microservice .NET + 1 AI service Python**. Mỗi service sở hữu **database riêng**.

| Thành phần | Công nghệ | Cổng (HTTPS / HTTP) | Database |
|---|---|---|---|
| Gateway | ASP.NET Core 8, Ocelot | 5000 / 5001 | — |
| IAM (tài khoản, đăng nhập, MFA) | ASP.NET Core 8, EF Core, JWT RS256 | 5100 / 5101 | `iam_db` |
| Platform & Tenant (SA, hiệp hội, gói) | ASP.NET Core 8, EF Core | 5200 / 5201 | `platform_tenant_db` |
| Company & Membership (doanh nghiệp, hội viên) | ASP.NET Core 8, EF Core | 5300 / 5301 | `company_membership_db` |
| Community & Event (sự kiện, bài viết, bình chọn) | ASP.NET Core 8, EF Core, SignalR | 5400 / 5401 | `community_event_db` |
| B2B Networking (bài mua/bán, kết nối, chat) | ASP.NET Core 8, EF Core, SignalR | 5500 / 5501 | `b2b_networking_db` |
| Billing & Payment (hóa đơn, PayOS) | ASP.NET Core 8, EF Core | 5600 / 5601 | `billing_payment_db` |
| Notification (email SMTP, in-app, FCM push) | ASP.NET Core 8, EF Core, SignalR | 5700 / 5701 | `notification_db` |
| Insights & Audit (báo cáo, nhật ký, engagement) | ASP.NET Core 8, EF Core | 5800 / 5801 | `insights_audit_db` |
| AI service (RAG, matching, trợ lý, ML) | Python 3.12, FastAPI, SQLAlchemy async, Alembic, LangChain, scikit-learn | API 5901, gRPC 5900 | `ai_db` |

**Hạ tầng dùng chung**

| Công nghệ | Vai trò | Cổng local |
|---|---|---|
| PostgreSQL 18 + **pgvector** | CSDL của mọi service; vector embedding cho AI | 5432 |
| Redis 8.2 (2 instance) | `cache` (dữ liệu tạm, LRU) và `control` (phiên đăng nhập, rate limit, SignalR) | 6379, 6380 |
| RabbitMQ 4.3 | Message broker (hóa đơn Billing → Platform, thông báo) kèm Outbox pattern | 5672, quản trị 15672 |
| Ollama (GPU) | Chạy LLM tự host: `qwen2.5:3b` (chat), `qwen3-embedding:0.6b` (embedding) | 11434 |
| Prometheus + Grafana | Thu thập số liệu OpenTelemetry và giám sát vận hành qua Grafana | 9090, 3000 |
| Traefik (tùy chọn) | Định tuyến subdomain hiệp hội `*.localhost` | 8088 |

**Giao tiếp giữa service:** REST/gRPC xác thực bằng JWT RS256 giữa các service (machine token), Outbox + RabbitMQ cho sự kiện, JWT RS256 của IAM cho người dùng.

**Cô lập dữ liệu theo hiệp hội (mô hình lai)**
- 4 DB dùng **schema riêng `t_<mã hiệp hội>`**: `community_event_db`, `company_membership_db`, `ai_db`, `notification_db`.
- 4 DB dùng **bảng chung + Row Level Security (RLS)** theo `tenant_id`: `b2b_networking_db`, `billing_payment_db`, `platform_tenant_db`, `insights_audit_db`.
- `iam_db` không chia theo hiệp hội; quyền do ứng dụng kiểm tra.
- Dữ liệu cá nhân (SĐT, email liên hệ, mã số thuế) được **mã hóa AES-256-GCM theo trường**, có blind index HMAC để tìm kiếm.

---

## 1. Cài phần mềm

| Phần mềm | Phiên bản | Ghi chú |
|---|---|---|
| Windows 10/11 | — | PowerShell 5.1 có sẵn |
| Git | mới nhất | |
| **Docker Desktop** | mới nhất, backend WSL2 | Có GPU NVIDIA thì bật GPU support để Ollama chạy GPU |
| **.NET SDK 8** | 8.0.x | `dotnet --version` |
| **Python 3.12** | 3.12.x | Cài từ python.org, tick "Add to PATH"; kiểm tra `py -3.12 --version` |
| Visual Studio 2022 (tùy chọn) | có workload ASP.NET | Nếu muốn chạy/debug bằng VS |
| cloudflared (tùy chọn) | mới nhất | Chỉ cần khi test webhook PayOS thật |

Tin cậy chứng chỉ HTTPS dev (một lần):

```powershell
dotnet dev-certs https --trust
```

---

## 2. Lấy code và biến dùng chung

```powershell
git clone <url-repo-backend> SEP490_GFA26SE027_FA26SE021_BE
cd SEP490_GFA26SE027_FA26SE021_BE
git checkout feature/capstone-completion   # nhánh đang phát triển
```

Mở PowerShell tại thư mục gốc repo và **chạy đoạn này mỗi khi mở cửa sổ mới**. Các bước sau dùng các biến này:

```powershell
$repo = (Get-Location).Path
$services = [ordered]@{
    'iam'='IAM'; 'platform-tenant'='PlatformTenant'
    'company-membership'='CompanyMembership'; 'community-event'='CommunityEvent'
    'b2b-networking'='B2BNetworking'; 'billing-payment'='BillingPayment'
    'notification'='Notification'; 'insights-audit'='InsightsAudit'
}
$infra = Join-Path $env:LOCALAPPDATA 'BizConnect\DevelopmentInfrastructure'
New-Item -ItemType Directory -Force $infra | Out-Null
function New-Secret([int]$bytes = 24) {
    $buffer = New-Object byte[] $bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($buffer)
    ($buffer | ForEach-Object { $_.ToString('x2') }) -join ''
}
function Api([string]$key) { "services/$key-service/src/BizConnect.$($services[$key]).API/BizConnect.$($services[$key]).API.csproj" }
```

---

## 3. Hạ tầng Docker

### 3.1 Tạo mật khẩu hạ tầng (một lần)

Mật khẩu được sinh ngẫu nhiên và lưu trong file **ngoài repo**, chỉ tài khoản Windows hiện tại đọc được:

```powershell
$infraEnv = Join-Path $infra 'infrastructure.secrets.env'
if (!(Test-Path $infraEnv)) {
    $lines = @("POSTGRES_PASSWORD=$(New-Secret)")
    foreach ($key in $services.Keys) { $lines += ($key.Replace('-', '_').ToUpper() + "_DB_PASSWORD=$(New-Secret)") }
    $lines += "AI_DB_PASSWORD=$(New-Secret)"
    $lines += "REDIS_CACHE_PASSWORD=$(New-Secret 32)"
    $lines += "REDIS_CONTROL_PASSWORD=$(New-Secret 32)"
    $lines += "RABBITMQ_DEFAULT_USER=admin"
    $lines += "RABBITMQ_DEFAULT_PASS=$(New-Secret)"
    Set-Content -LiteralPath $infraEnv -Value $lines -Encoding ASCII
    $me = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    icacls $infraEnv /inheritance:r /grant:r "${me}:(F)" 'SYSTEM:(F)' | Out-Null
}
$secret = @{}; Get-Content $infraEnv | ForEach-Object { $k, $v = $_ -split '=', 2; $secret[$k] = $v }
```

### 3.2 PostgreSQL 18 + pgvector

Dùng image `pgvector/pgvector:pg18`, vì AI cần extension `vector`. Script `deploy/postgres/init/01-create-databases.sql` tự tạo **9 database và 9 user riêng** (`iam_user`, `platform_tenant_user`, …, `ai_user`) khi volume còn trống:

```powershell
docker run -d --name postgres-pgvector --restart unless-stopped `
  -p 127.0.0.1:5432:5432 `
  --env-file $infraEnv `
  -v bizconnect-postgres18:/var/lib/postgresql `
  -v "${repo}\deploy\postgres\init:/docker-entrypoint-initdb.d:ro" `
  pgvector/pgvector:pg18

# Chờ sẵn sàng rồi bật pgvector trong ai_db (cần quyền superuser postgres)
do { Start-Sleep 2 } until ((docker exec postgres-pgvector pg_isready -U postgres) -match 'accepting')
docker exec postgres-pgvector psql -U postgres -d ai_db -c "CREATE EXTENSION IF NOT EXISTS vector;"
docker exec postgres-pgvector psql -U postgres -Atc "SELECT datname FROM pg_database WHERE datname LIKE '%_db' ORDER BY 1"
```

Kết quả phải liệt kê đủ 9 DB: `ai_db`, `b2b_networking_db`, `billing_payment_db`, `community_event_db`, `company_membership_db`, `iam_db`, `insights_audit_db`, `notification_db`, `platform_tenant_db`.

> Vì sao mỗi service một user riêng: user đó là **chủ DB của service** và **không phải superuser**. Superuser bỏ qua RLS, nên nếu dùng user `postgres` cho service thì phần cô lập dữ liệu theo hiệp hội không có tác dụng.

### 3.3 Redis (cache + control)

```powershell
$redisEnv = Join-Path $infra 'redis.secrets.env'
"REDIS_CACHE_PASSWORD=$($secret.REDIS_CACHE_PASSWORD)", "REDIS_CONTROL_PASSWORD=$($secret.REDIS_CONTROL_PASSWORD)" |
    Set-Content -LiteralPath $redisEnv -Encoding ASCII
docker compose -p bizconnect-redis -f deploy/docker-compose.redis.yml --env-file $redisEnv up -d
```

### 3.4 RabbitMQ

```powershell
docker run -d --name rabbitmq --hostname rabbitmq --restart unless-stopped `
  -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 `
  -e RABBITMQ_DEFAULT_USER=$($secret.RABBITMQ_DEFAULT_USER) -e RABBITMQ_DEFAULT_PASS=$($secret.RABBITMQ_DEFAULT_PASS) `
  -e RABBITMQ_DEFAULT_VHOST=bizconnect `
  -v bizconnect-rabbitmq:/var/lib/rabbitmq `
  rabbitmq:4.3.4-management
```

Trang quản trị: http://localhost:15672 (user `admin`, mật khẩu trong `infrastructure.secrets.env`). Phần user riêng cho từng service nằm ở [mục 9.2](#92-rabbitmq).

### 3.5 Ollama (LLM tự host)

```powershell
docker run -d --name ollama --gpus all -p 11434:11434 `
  -v ollama-models:/root/.ollama `
  -e OLLAMA_KEEP_ALIVE=-1 -e OLLAMA_FLASH_ATTENTION=1 -e OLLAMA_KV_CACHE_TYPE=q8_0 `
  -e OLLAMA_CONTEXT_LENGTH=8192 -e OLLAMA_NUM_PARALLEL=2 `
  -e LLAMA_ARG_CACHE_RAM=512 `
  --restart unless-stopped ollama/ollama:latest
docker exec ollama ollama pull qwen2.5:3b
docker exec ollama ollama pull qwen3-embedding:0.6b
# Card 4 GB: thu nhỏ cửa sổ của model embedding để hai model cùng nằm trong bộ nhớ, không phải nạp lại sau mỗi câu hỏi.
# Tên và trọng số giữ nguyên, không cần lập lại chỉ mục tài liệu.
# Bắt buộc đi cùng LLAMA_ARG_CACHE_RAM ở lệnh docker run phía trên: nếu thiếu, bộ đệm câu hỏi tăng tới 8 GB và làm treo Docker.
docker exec ollama sh -c "printf 'FROM qwen3-embedding:0.6b\nPARAMETER num_ctx 2048\nPARAMETER num_batch 512\n' > /tmp/m && ollama create qwen3-embedding:0.6b -f /tmp/m"
```

- Máy không có GPU NVIDIA: bỏ `--gpus all`. Model sẽ chạy bằng CPU, chậm hơn nhiều.
- Kiểm tra: `curl http://localhost:11434/api/tags` phải thấy 2 model.
- Chỉ chạy **một** container dùng cổng 11434. Nếu có thêm container Ollama dự phòng bằng CPU, hãy dừng nó.

---

## 4. Database

### 4.1 Connection string cho 8 service .NET

Mỗi service kết nối bằng **user riêng** của DB mình. Thông tin lưu trong user-secrets:

```powershell
foreach ($key in $services.Keys) {
    $db = $key.Replace('-', '_') + '_db'
    $user = $key.Replace('-', '_') + '_user'
    $password = $secret[$key.Replace('-', '_').ToUpper() + '_DB_PASSWORD']
    $b = New-Object System.Data.Common.DbConnectionStringBuilder
    foreach ($e in @{Host='127.0.0.1';Port=5432;Database=$db;Username=$user;Password=$password}.GetEnumerator()) { $b[$e.Key] = $e.Value }
    @{ 'ConnectionStrings:DefaultConnection' = $b.ConnectionString } | ConvertTo-Json -Compress | dotnet user-secrets set --project (Api $key)
    if ($LASTEXITCODE -ne 0) { throw "Không lưu được connection string của $key" }
}
```

### 4.2 Connection string cho AI

Cấu hình AI nằm trong file `ai.environment.json` (ngoài Git). Tạo trước dòng kết nối bằng `ai_user`:

```powershell
$aiConfigPath = Join-Path $infra 'ai.environment.json'
$ai = if (Test-Path $aiConfigPath) { Get-Content $aiConfigPath -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }
$aiPassword = [uri]::EscapeDataString($secret.AI_DB_PASSWORD)
$ai | Add-Member -Force NoteProperty ConnectionStrings__DefaultConnection "postgresql+asyncpg://ai_user:$aiPassword@127.0.0.1:5432/ai_db"
$ai | ConvertTo-Json | Set-Content -LiteralPath $aiConfigPath -Encoding UTF8
```

---

## 5. Khóa bảo mật và kết nối giữa các service

### 5.1 Khóa RSA, trust giữa service, schema theo hiệp hội

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Configure-LocalDevelopment.ps1
```

Script `Bootstrap` sẽ:
- tạo cặp khóa **RSA/JWT** của IAM và các khóa machine token giữa service;
- thiết lập các liên kết tin cậy (trust) giữa service và kiểm tra chữ ký RSA trước khi lưu;
- tạo khóa mã hóa MFA và mật khẩu SMTP, credential nội bộ cho email/thông báo;
- cấu hình kết nối tới AI (REST 5901, gRPC 5900) cho Platform, Company, Insights và **B2B** (khóa ký B2B → AI và địa chỉ AI cho matching);
- cho Platform quyền gọi Community, Company, Notification và AI để tạo **schema riêng của hiệp hội** (luôn bật, không có công tắc chế độ lưu trữ).

Khóa nằm ở `%LOCALAPPDATA%\BizConnect\DevelopmentInfrastructure\keys` và `%LOCALAPPDATA%\BizConnect\IAM\DevelopmentKeys`. Script **giữ nguyên khóa đã có** và chỉ tạo khóa còn thiếu. **Không xóa khóa** sau khi đã có dữ liệu mã hóa (MFA, SMTP). Pull code mới có thay đổi Bootstrap thì chạy lại lệnh này rồi restart service.

### 5.2 Khóa mã hóa dữ liệu cá nhân (bắt buộc)

Company, IAM và Platform mã hóa SĐT, email liên hệ, mã số thuế. `Configure-LocalDevelopment.ps1` ở mục 5.1 tự tạo khóa cố định khi máy chưa có và giữ nguyên khóa đã có. Service từ chối khởi động ở Development/Production nếu thiếu khóa, để tránh ghi dữ liệu bằng khóa tạm rồi mất khả năng giải mã sau restart. Không xóa hoặc tạo lại khóa khi đã có dữ liệu mã hóa.

Nếu cấu hình riêng qua secret provider, đoạn dưới chỉ tạo khóa khi máy chưa có:

```powershell
foreach ($key in 'company-membership', 'iam', 'platform-tenant') {
    $has = dotnet user-secrets list --project (Api $key) | Where-Object { $_ -like 'PersonalData:CurrentKeyVersion*' }
    if ($has) { "$key đã có khóa PersonalData, giữ nguyên"; continue }
    $k1 = New-Object byte[] 32; $ix = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($k1); $rng.GetBytes($ix)
    @{ 'PersonalData:CurrentKeyVersion' = 'v1'
       'PersonalData:Keys:v1' = [Convert]::ToBase64String($k1)
       'PersonalData:IndexKey' = [Convert]::ToBase64String($ix) } | ConvertTo-Json -Compress | dotnet user-secrets set --project (Api $key)
    if ($LASTEXITCODE -ne 0) { throw "Không lưu được khóa PersonalData của $key" }
}
```

> **Sao lưu 3 khóa này cùng DB.** Mất khóa thì dữ liệu cá nhân đã mã hóa không giải mã lại được.

---

## 6. Cài AI service (Python)

```powershell
py -3.12 -m venv services/ai-service/.venv
services/ai-service/.venv/Scripts/python.exe -m pip install --upgrade pip
services/ai-service/.venv/Scripts/python.exe -m pip install -e ./services/ai-service
services/ai-service/.venv/Scripts/python.exe -m pip install -r services/ai-service/tests/integration/requirements.txt
services/ai-service/.venv/Scripts/python.exe services/ai-service/scripts/generate_grpc.py
```

- scikit-learn chỉ dùng khi huấn luyện lại model phân loại hội viên trên máy dev (nhóm `dev`, cài bằng `uv sync`; xem [hướng dẫn](MEMBER-RENEWAL-TRAINING.md)), không có trong bản chạy thật. Giữ dưới 1.14 vì bản đó bỏ tham số `C` của hồi quy logistic.
- `tests/integration/requirements.txt`: pytest và các gói chỉ dùng khi chạy test.
- Thư viện chính: FastAPI, Uvicorn, SQLAlchemy async + asyncpg, Alembic, Pydantic, LangChain (`langchain-text-splitters`, `langchain-openai`), gRPC, Redis, pypdf, python-docx, OpenTelemetry.

**Giới hạn số trang tài liệu hiệp hội (bắt buộc).** Company và AI cùng kiểm tra số trang của tài liệu AA tải lên. Đoạn dưới lấy đúng giá trị `AssociationKnowledge:MaxPages` của Company ghi sang AI, để hai bên không lệch nhau. Chạy lại mỗi khi đổi giá trị này trong Company:

```powershell
$knowledge = (Get-Content services/company-membership-service/src/BizConnect.CompanyMembership.API/appsettings.json -Raw | ConvertFrom-Json).AssociationKnowledge
$aiConfigPath = Join-Path $infra 'ai.environment.json'
$ai = Get-Content $aiConfigPath -Raw | ConvertFrom-Json
$ai | Add-Member -Force NoteProperty AI_ASSOCIATION_DOCUMENT_MAX_PAGES ([string]$knowledge.MaxPages)
$ai | ConvertTo-Json | Set-Content -LiteralPath $aiConfigPath -Encoding UTF8
```

**Tùy chọn của AI** (thêm vào `ai.environment.json` nếu muốn giống môi trường demo):

| Biến | Giá trị | Tác dụng |
|---|---|---|
| `AI_CONTEXT_SPLITTER` | `langchain` | Chia tài liệu bằng LangChain `RecursiveCharacterTextSplitter` (mặc định `langchain`) |
| `AI_CHAT_ENGINE` | `langchain` | Gọi model chat qua LangChain `ChatOpenAI` (mặc định `langchain`) |

---

## 7. Áp migration

Mặc định service tự tạo DB còn thiếu và áp migration khi khởi động, trước seed và worker.
Sau khi pull code, chỉ cần chạy bản service mới có migration đi kèm; các schema hiệp hội đã READY
cũng được nâng cấp tự động. Quyền DB và cấu hình VPS: [DATABASE-STARTUP.md](DATABASE-STARTUP.md).
Các lệnh bên dưới là lựa chọn chạy thủ công trước khi mở service.

Cài công cụ EF Core (một lần; đã có thì bỏ qua):

```powershell
dotnet tool install dotnet-ef --tool-path .artifacts/ef-local --version 8.0.11
```

**Nếu chọn áp migration thủ công, dừng service trước.** Nội dung thay đổi dữ liệu/cấu trúc tuân theo từng migration.

Mỗi service cần đúng project khởi động (project có package `Microsoft.EntityFrameworkCore.Design`). Company và Notification có hai DbContext (bảng dùng chung và schema hiệp hội) nên phải chỉ rõ context của bảng dùng chung. Schema hiệp hội được cập nhật riêng ở [mục 8](#8-schema-riêng-theo-hiệp-hội).

```powershell
$efTargets = @{
    'iam'                = @{ Startup = 'Infrastructure' }
    'platform-tenant'    = @{ Startup = 'Infrastructure' }
    'company-membership' = @{ Startup = 'API'; Context = 'CompanyMembershipDbContext' }
    'community-event'    = @{ Startup = 'API' }
    'b2b-networking'     = @{ Startup = 'Infrastructure' }
    'billing-payment'    = @{ Startup = 'Infrastructure' }
    'notification'       = @{ Startup = 'Infrastructure'; Context = 'NotificationDbContext' }
    'insights-audit'     = @{ Startup = 'Infrastructure' }
}
foreach ($key in $services.Keys) {
    $base = "services/$key-service/src/BizConnect.$($services[$key])"
    $raw = dotnet user-secrets list --json --project "$base.API/BizConnect.$($services[$key]).API.csproj" | Where-Object { $_ -notmatch '^\s*//' } | Out-String
    if ($LASTEXITCODE -ne 0) { throw "Không đọc được connection string của $key" }
    $env:ConnectionStrings__DefaultConnection = ($raw | ConvertFrom-Json).'ConnectionStrings:DefaultConnection'
    try {
        $target = $efTargets[$key]
        $efArgs = @('database', 'update', '--connection', $env:ConnectionStrings__DefaultConnection,
            '--project', "$base.Infrastructure", '--startup-project', "$base.$($target.Startup)")
        if ($target.Context) { $efArgs += @('--context', $target.Context) }
        & ./.artifacts/ef-local/dotnet-ef.exe @efArgs
        if ($LASTEXITCODE -ne 0) { throw "Migration lỗi: $key" }
    } finally { Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue; $raw = $null }
}

# Danh mục chỉ số của Insights
dotnet run --project services/insights-audit-service/src/BizConnect.InsightsAudit.API --launch-profile https -- database-migrate
if ($LASTEXITCODE -ne 0) { throw 'Chưa khởi tạo được danh mục chỉ số Insights.' }

# AI (Alembic, phần dùng chung)
$cfg = Get-Content (Join-Path $infra 'ai.environment.json') -Raw | ConvertFrom-Json
$env:ConnectionStrings__DefaultConnection = $cfg.ConnectionStrings__DefaultConnection
Push-Location services/ai-service
try { & ./.venv/Scripts/python.exe -m alembic upgrade head; if ($LASTEXITCODE -ne 0) { throw 'Migration AI lỗi.' } }
finally { Pop-Location; Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue; $cfg = $null }
```

Migration đã bao gồm RLS (policy `bizconnect_tenant_isolation`), mã hóa dữ liệu cá nhân và sổ đăng ký schema hiệp hội.
Các bước thủ công ở mục này và mục 8 chỉ cần khi tắt `Database__AutoMigrate` hoặc cần chạy riêng để chẩn đoán.

---

### Nạp dữ liệu nền sau migration

Mỗi service có một bộ seed tại `Persistence/Seeding/`, tự nạp một lần khi chạy service sau migration.
Nếu cần nạp trước khi mở API, chạy từ thư mục BE:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/seed-system.ps1
```

Lệnh này tự khởi tạo DB/migration trước khi nạp dữ liệu nền vào DB thuộc từng service; phần seed
đã có dấu hoàn tất sẽ được bỏ qua, kể cả khi quản trị viên sửa hoặc xóa giá trị mặc định.
Không tạo tài khoản SA hay dữ liệu demo. Chi tiết: [SYSTEM-SEEDS.md](SYSTEM-SEEDS.md).

## 8. Schema riêng theo hiệp hội

- Không tạo DB mới cho mỗi hiệp hội. Mỗi hiệp hội có **schema `t_<mã hiệp hội bỏ gạch>`** trong 4 DB: `community_event_db`, `company_membership_db`, `ai_db`, `notification_db`.
- **`public` chỉ chứa bảng dùng chung**: sổ đăng ký schema; Company: hồ sơ doanh nghiệp, đơn đăng ký/xác minh, danh mục ngành và loại giấy tờ, chính sách AI mặc định, inbox/outbox, nhật ký SA; AI: nhà cung cấp/mô hình, chính sách và hạn mức, mô hình phân loại; Notification: thông báo không thuộc hiệp hội, thiết bị nhận push, cấu hình email và mẫu email. Bảng của hiệp hội (hội viên, gói hội viên, bài viết, sự kiện, khảo sát, biểu quyết, tài liệu và hội thoại AI, ...) **chỉ có trong schema của hiệp hội**; Community không có bảng nào khác trong `public`.
- **Schema được tạo khi hiệp hội được kích hoạt**, không phải lúc gửi đơn. Luồng: đăng ký → SA duyệt → thanh toán gói nền tảng → Platform gọi `POST api/internal/tenant-storage/{tenantId}` tới 4 service → mỗi service tạo schema, chạy migration của schema và ghi **READY** → hiệp hội chuyển **ACTIVE** khi cả 4 nơi READY. Bước kích hoạt sau thanh toán cần RabbitMQ ([mục 9.2](#92-rabbitmq)).
- Quyền tạo schema của Platform được cấu hình ở [mục 5.1](#51-khóa-rsa-trust-giữa-service-schema-theo-hiệp-hội).

**Sau khi pull code có migration mới của schema hiệp hội**, khởi động service sẽ tự nâng cấp.
Nếu cần chạy riêng khi service đang dừng (`AssociationMigrations` ở Company/Community/Notification,
`app/migrations_association` ở AI), dùng các lệnh thủ công sau:

```powershell
foreach ($s in @(@('company-membership','CompanyMembership'), @('community-event','CommunityEvent'), @('notification','Notification'))) {
    dotnet run --project "services/$($s[0])-service/src/BizConnect.$($s[1]).API" --launch-profile https -- tenant-schemas upgrade
    if ($LASTEXITCODE -ne 0) { throw "Cập nhật schema hiệp hội lỗi: $($s[0])" }
}
$cfg = Get-Content (Join-Path $infra 'ai.environment.json') -Raw | ConvertFrom-Json
$cfg.PSObject.Properties | ForEach-Object { Set-Item "Env:$($_.Name)" ([string]$_.Value) }
Push-Location services/ai-service
try { ./.venv/Scripts/python.exe -m app.db.tenant_storage upgrade; if ($LASTEXITCODE -ne 0) { throw 'Cập nhật schema hiệp hội AI lỗi.' } }
finally { Pop-Location; $cfg.PSObject.Properties | ForEach-Object { Remove-Item "Env:$($_.Name)" -ErrorAction SilentlyContinue }; $cfg = $null }
```

DB tạo từ bản cũ còn các bản sao bảng hiệp hội (trống) trong `public`: migration của `public` sẽ xóa chúng khi khởi động, và **dừng lại nếu bảng nào còn dữ liệu** để không mất dữ liệu. Kiểm tra trạng thái bằng `tenant-schemas status` (AI: `python -m app.db.tenant_storage status`).

**Kiểm tra:**
- SA mở chi tiết hiệp hội → panel **"Lưu trữ dữ liệu"**: hiện "Dữ liệu của hiệp hội đã sẵn sàng." hoặc danh sách phần chưa sẵn sàng kèm nút **"Thử khởi tạo lại"**.
- Hoặc truy vấn sổ đăng ký: `docker exec postgres-pgvector psql -U postgres -d company_membership_db -c "SELECT tenant_id, schema_name, status FROM public.membership_tenant_schemas;"` (các DB khác: `community_tenant_schemas`, `ai_tenant_schemas`, `notification_tenant_schemas`).

---

## 9. Redis, RabbitMQ, giám sát

### 9.1 Redis

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Configure-Redis.ps1 -SecretsFile (Join-Path $infra 'redis.secrets.env') -EnableSignalRBackplane
# Cache trạng thái phiên đăng nhập (thu hồi token có hiệu lực ngay, giảm tải DB)
dotnet user-secrets set 'Redis:Sessions:Enabled' 'true' --project (Api 'iam')
```

Script ghi `redis.environment.json`. `Start-Service.ps1` và `Start-Ai.ps1` tự nạp file này. PostgreSQL vẫn là nguồn dữ liệu chuẩn: Redis mất thì hệ thống chậm hơn chứ không sai.

### 9.2 RabbitMQ

Tạo user riêng cho từng service trên vhost `bizconnect`, rồi lưu cấu hình vào user-secrets. Mật khẩu không được in ra:

```powershell
$brokerUsers = 'billing-payment', 'platform-tenant', 'company-membership', 'community-event', 'notification'
foreach ($key in $brokerUsers) {
    $user = "$key-service"; $password = New-Secret
    docker exec rabbitmq rabbitmqctl add_user $user $password 2>$null | Out-Null
    docker exec rabbitmq rabbitmqctl change_password $user $password | Out-Null
    docker exec rabbitmq rabbitmqctl set_permissions -p bizconnect $user '.*' '.*' '.*' | Out-Null
    $values = @{ 'RabbitMQ:Enabled'='true'; 'RabbitMQ:HostName'='localhost'; 'RabbitMQ:Port'='5672'
                 'RabbitMQ:VirtualHost'='bizconnect'; 'RabbitMQ:UserName'=$user; 'RabbitMQ:Password'=$password; 'RabbitMQ:TlsEnabled'='false' }
    switch ($key) {
        'billing-payment'    { $values['Workers:Outbox:Enabled'] = 'true' }
        'platform-tenant'    { $values['RabbitMQ:InboxEnabled'] = 'true'
                               $values['RabbitMQ:InboxQueue'] = 'platform-tenant.billing-invoice.v1'
                               $values['RabbitMQ:InboxDeadLetterQueue'] = 'platform-tenant.billing-invoice.v1.dlq'
                               $values['RabbitMQ:Bindings:0:EventType'] = 'billing.invoice.status_changed.v1'
                               $values['RabbitMQ:Bindings:0:ProducerService'] = 'billing-payment-service'
                               $values['RabbitMQ:Bindings:0:AuthenticatedUser'] = 'billing-payment-service'
                               $values['RabbitMQ:Bindings:0:PayloadVersion'] = '1' }
        'company-membership' { $values['RabbitMQ:BillingPublisherUser'] = 'billing-payment-service' }
    }
    $values | ConvertTo-Json -Compress | dotnet user-secrets set --project (Api $key) | Out-Null
    $password = $null
}
```

- **Billing → Platform:** hiệp hội được kích hoạt sau khi thanh toán gói nền tảng. Thiếu bước này thì hiệp hội đã trả tiền vẫn không ACTIVE.
- **Billing → Company:** sự kiện hóa đơn phí hội viên.
- Thông báo qua broker (`NotificationBroker:Enabled`) đang **tắt mặc định**, thông báo đi qua Outbox/HTTP. Chỉ bật khi nhóm đã chốt N8.

### 9.3 Giám sát (Prometheus + Grafana + OpenTelemetry)

```powershell
docker compose -p bizconnect-observability -f deploy/docker-compose.observability.yml up -d
# Đọc mật khẩu tự sinh trong volume Grafana (không ghi vào Git hoặc log chia sẻ).
docker compose -p bizconnect-observability -f deploy/docker-compose.observability.yml exec grafana cat /var/lib/grafana/.secrets/admin-password

# Các service .NET gửi số liệu (Start-Service.ps1 tự nạp file này)
@{ Observability__Enabled = 'true'; Observability__MetricsEndpoint = 'http://127.0.0.1:9090/api/v1/otlp/v1/metrics' } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $infra 'observability.environment.json') -Encoding UTF8

# AI gửi số liệu
$ai = Get-Content (Join-Path $infra 'ai.environment.json') -Raw | ConvertFrom-Json
$ai | Add-Member -Force NoteProperty BIZCONNECT_OBSERVABILITY_ENABLED 'true'
$ai | Add-Member -Force NoteProperty BIZCONNECT_METRICS_ENDPOINT 'http://127.0.0.1:9090/api/v1/otlp/v1/metrics'
$ai | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $infra 'ai.environment.json') -Encoding UTF8

```

- Prometheus: http://127.0.0.1:9090. Grafana: http://127.0.0.1:3000, user `admin`, mật khẩu tự sinh trong volume `grafana-data`.
- Nếu chạy toàn bộ backend bằng Compose, bộ giám sát đã đi kèm cấu hình chính; xem [hướng dẫn Compose](../deploy/README.md).
- Số liệu vận hành được xem trực tiếp qua Grafana. Các endpoint `/health/live`, `/health/ready` tiếp tục phục vụ kiểm tra tiến trình và phụ thuộc của từng service.

---

## 10. Tạo Super Admin

Chạy **sau khi đã áp migration**. Bạn nhập email, tên và mật khẩu tạm (nhập ẩn). Mật khẩu cần 10–128 ký tự, có chữ hoa, chữ thường, chữ số và ký tự đặc biệt:

```powershell
$iamApiProject = Api 'iam'
$operatorEmail = Read-Host 'Email Super Admin'
$operatorName = Read-Host 'Tên hiển thị'
$operatorPassword = Read-Host 'Mật khẩu tạm mạnh, duy nhất' -AsSecureString
$previousAspnetEnvironment = $env:ASPNETCORE_ENVIRONMENT; $previousDotnetEnvironment = $env:DOTNET_ENVIRONMENT
try {
    @{ 'BootstrapSuperAdmin:Enabled' = 'true'; 'BootstrapSuperAdmin:Email' = $operatorEmail
       'BootstrapSuperAdmin:DisplayName' = $operatorName
       'BootstrapSuperAdmin:InitialPassword' = [System.Net.NetworkCredential]::new('', $operatorPassword).Password
    } | ConvertTo-Json -Compress | dotnet user-secrets set --project $iamApiProject
    if ($LASTEXITCODE -ne 0) { throw 'Không lưu được bootstrap secrets.' }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'; $env:DOTNET_ENVIRONMENT = 'Development'
    dotnet run --project $iamApiProject -c Release --no-launch-profile -- --bootstrap-super-admin
    if ($LASTEXITCODE -ne 0) { throw 'Bootstrap chưa thành công.' }
} finally {
    $operatorPassword.Dispose()
    dotnet user-secrets set 'BootstrapSuperAdmin:Enabled' 'false' --project $iamApiProject
    'InitialPassword','Email','DisplayName' | ForEach-Object { dotnet user-secrets remove "BootstrapSuperAdmin:$_" --project $iamApiProject }
    $env:ASPNETCORE_ENVIRONMENT = $previousAspnetEnvironment; $env:DOTNET_ENVIRONMENT = $previousDotnetEnvironment
}
```

Thành công sẽ in `SUPER_ADMIN created...`. Lần đăng nhập đầu, hệ thống bắt đổi mật khẩu và thiết lập **MFA**. Nếu báo `SUPER_ADMIN already exists` thì dùng tài khoản đã có; **không xóa DB để chạy lại**. Không dùng seed để tạo SA.

---

## 11. Chạy Backend

Mỗi service chạy trong **một cửa sổ PowerShell riêng**. Chạy **IAM trước**, rồi các service nghiệp vụ và AI, **Gateway sau cùng**:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service IAM
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service PlatformTenant
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service CompanyMembership
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service CommunityEvent
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service B2BNetworking
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service BillingPayment
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service Notification
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service InsightsAudit
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Ai.ps1
powershell -ExecutionPolicy Bypass -File .\deploy\local-dev\Start-Service.ps1 -Service Gateway
```

- `Start-Service.ps1` chạy với môi trường Development, đúng cổng chuẩn, và tự nạp cấu hình Redis và giám sát. `Start-Ai.ps1` nạp `ai.environment.json` và Redis.
- Dùng Visual Studio cũng được: chọn project `*.API` làm Startup Project, profile **https**. Không chạy cùng một service ở cả VS và terminal.
- Swagger từng service: `https://localhost:<cổng>/swagger`. Frontend web gọi qua Gateway `https://localhost:5000` (HTTP `5001` cho mobile emulator: `http://10.0.2.2:5001`).

**Kiểm tra sẵn sàng:**

```powershell
foreach ($p in 5100,5200,5300,5400,5500,5600,5700,5800,5000) { "{0} -> {1}" -f $p, (curl.exe -sk -o NUL -w '%{http_code}' "https://localhost:$p/health/ready") }
"AI -> " + (curl.exe -s -o NUL -w '%{http_code}' http://localhost:5901/health/ready)
```

Tất cả phải trả **200**. Chỉ `/health` trả 200 thì chưa đủ để khẳng định DB đã sẵn sàng.

---

## 12. Cấu hình nghiệp vụ sau khi chạy

Đăng nhập web bằng tài khoản SA rồi cấu hình:

1. **AI** (làm đủ 4 bước, thiếu bước nào thì chức năng AI tương ứng chưa chạy):
   1. **Quản trị AI → Nhà cung cấp và mô hình:** thêm provider Ollama với base URL `http://localhost:11434/v1`, thêm model chat `qwen2.5:3b` (context 8192) và model embedding `qwen3-embedding:0.6b`, bấm kiểm tra kết nối.
   2. **Quản trị AI → Chính sách AI:** nhập và **lưu lần đầu**. Chính sách gồm độ dài tối đa của câu hỏi, đoạn tài liệu và lịch sử hội thoại (ký tự); giới hạn độ dài câu trả lời (token gửi cho model); tần suất matching; số yêu cầu chạy cùng lúc vào model. Hệ thống không có giá trị mặc định: chưa lưu thì AI báo `AI_USAGE_POLICY_NOT_CONFIGURED`.
   3. **Gói nền tảng:** bật "Trợ lý AI" (không có số lượt) và nhập "Lượt AI giải thích của hiệp hội/tháng" nếu bật Phân tích nâng cao. `0` là tắt phần giải thích.
   4. **AA** đặt số câu hỏi AI mỗi tháng trong từng gói hội viên (bắt buộc; `0` là không cho dùng). Doanh nghiệp chỉ dùng được trợ lý AI khi có kỳ gói hội viên đã thanh toán còn hiệu lực. Lượt tính lại vào ngày 1 hằng tháng (giờ Việt Nam) và khi kỳ gói mới bắt đầu.
2. **Email (SMTP)**: Thông báo → Cấu hình email. Nhập SMTP (ví dụ Gmail + App Password), kiểm tra, kích hoạt, và kích hoạt các mẫu email cần dùng.
3. **Thanh toán PayOS**: Tài chính → Kênh thanh toán. Nhập thông tin PayOS của nền tảng; AA nhập tài khoản nhận tiền của hiệp hội. Để PayOS gọi webhook về máy local:

   ```powershell
   & "C:\Program Files (x86)\cloudflared\cloudflared.exe" tunnel --url http://localhost:5001
   # Lấy URL https://<tên>.trycloudflare.com rồi đặt:
   dotnet user-secrets set "PayOS:WebhookUrl" "https://<tên>.trycloudflare.com/billing-payment/api/billing/payos/webhook" --project (Api 'billing-payment')
   ```

   Khi không cần PayOS thật, có thể dùng bộ giả lập webhook có ký trong `deploy/local-dev/webhook-simulator`.
4. **Push FCM (mobile)**: đặt file khóa Firebase Admin tại `%LOCALAPPDATA%\BizConnect\Firebase\firebase-admin.json`, rồi:

   ```powershell
   $firebaseRoot = Join-Path $env:LOCALAPPDATA 'BizConnect\Firebase'
   $credentialPath = Join-Path $firebaseRoot 'firebase-admin.json'
   $pushKeysPath = Join-Path $firebaseRoot 'notification-push-keys'; New-Item -ItemType Directory -Force $pushKeysPath | Out-Null
   [Environment]::SetEnvironmentVariable('GOOGLE_APPLICATION_CREDENTIALS', $credentialPath, 'User')
   @{ 'Push:Fcm:Enabled' = 'true'; 'Push:Fcm:ProjectId' = (Get-Content $credentialPath -Raw | ConvertFrom-Json).project_id
      'Push:Fcm:DataProtectionKeysPath' = $pushKeysPath } | ConvertTo-Json -Compress | dotnet user-secrets set --project (Api 'notification')
   ```

   Sau đó restart Notification. Firebase không có màn hình SA; xem [CAU-HINH-FCM.md](CAU-HINH-FCM.md) nếu cần đổi project hoặc đường dẫn khóa.

---

## 13. Dữ liệu mẫu (seed)

Tùy chọn. Chạy sau khi Backend đã chạy (mục 11) và đã tạo Super Admin theo mục 10. Bộ seed tạo dữ liệu qua API thật: 30 hiệp hội, 105 doanh nghiệp, 150 nhân sự, nội dung và các trường hợp để thử. Hướng dẫn từng bước cho máy khác: [CHAY-SEED-DEMO.md](CHAY-SEED-DEMO.md). Chi tiết kỹ thuật: [tools/development/demo_seed/README.md](../tools/development/demo_seed/README.md).

```powershell
cd .\tools\development\demo_seed
$env:SEED_SA_EMAIL = '<email Super Admin>'
& ..\..\..\services\ai-service\.venv\Scripts\python.exe .\seed_demo.py check
& ..\..\..\services\ai-service\.venv\Scripts\python.exe .\seed_demo.py all
```

- Mật khẩu chung của tài khoản được tạo: `Test@12345`. **Chỉ dùng ở local.** Danh sách ghi vào `TAI_KHOAN_DEMO.md` sau khi chạy xong.
- Mã MFA của Super Admin được hỏi khi chạy. SMTP tạm tắt trong lúc seed nên không gửi email.

---

## 14. Tùy chọn

- **Subdomain hiệp hội:** web dev đã hỗ trợ sẵn `http://<subdomain>.localhost:5173` (ví dụ `http://hoabinh.localhost:5173`). Muốn đi qua Traefik giống production (cổng 8088, blue-green), làm theo `deploy/traefik/README.md`.
- **Backup:** `deploy/backup/RUNBOOK.md`. Dump từng DB: `python deploy/backup/backup.py dump-all --config <file-ngoài-repo>`; dump riêng một schema hiệp hội: `dump-schema --database <db> --schema t_<id>`.
- **Test tải (k6):** script trong `tests/load`, chạy bằng container k6 dùng xong tự xóa (`docker run --rm`). Mục tiêu P95 API nghiệp vụ dưới 500 ms.
- **Kiểm tra cô lập hai hiệp hội:** `BIZCONNECT_ENVIRONMENT=Development services/ai-service/.venv/Scripts/python.exe tools/development/g2_cross_tenant_check.py --tenant-a <id> --tenant-b <id>` và `tools/development/g4_isolation_audit.py`.

---

## 15. Kiểm tra và lỗi thường gặp

| Lỗi | Nguyên nhân và cách xử lý |
|---|---|
| `password authentication failed` | Sai user hoặc mật khẩu DB trong user-secrets. Làm lại mục 4 với đúng file `infrastructure.secrets.env`. |
| `relation ... does not exist` | Chưa áp migration vào đúng DB. Làm lại mục 7 (và `upgrade` ở mục 8 nếu là bảng của schema hiệp hội). |
| `Your startup project ... doesn't reference Microsoft.EntityFrameworkCore.Design` / `More than one DbContext was found` | Gọi `dotnet-ef` sai project khởi động hoặc thiếu `--context`. Dùng đúng bảng `$efTargets` ở mục 7. |
| `extension "vector" is not available` / AI migration lỗi | Không dùng image `pgvector/pgvector:pg18`, hoặc chưa `CREATE EXTENSION vector` trong `ai_db` (mục 3.2). |
| RSA/public key thiếu, MFA/SMTP encryption unavailable | Chạy lại mục 5.1 ở môi trường Development rồi restart service. Không xóa khóa cũ. |
| Dữ liệu SĐT/email/mã số thuế cũ không đọc được sau restart | Kiểm tra khóa `PersonalData:*` gốc (mục 5.2). Dữ liệu từng được ghi bằng khóa tạm của tiến trình cũ cần khôi phục từ nguồn gốc; tạo khóa mới không giải mã được dữ liệu cũ. |
| `address already in use` | Đang có instance khác chạy cùng service. Dừng instance cũ, không đổi cổng. |
| Thanh toán gói xong mà hiệp hội không ACTIVE | RabbitMQ hoặc cấu hình Billing → Platform chưa có (mục 9.2). Kiểm tra `Workers:Outbox:Enabled` của Billing. |
| Hiệp hội mới không có schema `t_...` | Hiệp hội chưa ACTIVE, hoặc máy đang chế độ `Shared` (mục 8, chạy lại 5.1). |
| `503 TENANT_STORAGE_UNAVAILABLE` | Schema của hiệp hội chưa sẵn sàng: bấm "Thử khởi tạo lại" ở panel "Lưu trữ dữ liệu" hoặc chạy `tenant-schemas upgrade` (mục 8). |
| `AI_USAGE_POLICY_NOT_CONFIGURED` | SA chưa lưu Chính sách AI (mục 12, bước 1.2). |
| Trợ lý AI trả `MEMBERSHIP_NOT_ACTIVE` | Doanh nghiệp chưa có kỳ gói hội viên đã thanh toán còn hiệu lực. |
| Trợ lý AI trả `MEMBERSHIP_BENEFIT_LIMIT_REACHED` / `MEMBERSHIP_BENEFIT_NOT_INCLUDED` | Hết lượt hỏi, hoặc gói hội viên đặt số câu hỏi AI bằng 0, hoặc gói nền tảng không có Trợ lý AI. Lượt tính lại vào ngày 1 hằng tháng và khi kỳ gói mới bắt đầu. |
| `AI_QUESTION_TOO_LONG` | Câu hỏi dài hơn giới hạn ký tự trong Chính sách AI. Viết ngắn hơn hoặc SA điều chỉnh chính sách. |
| `AI_RATE_LIMITED` / `AI_BUSY` | Vượt tần suất matching hoặc số yêu cầu chạy cùng lúc trong Chính sách AI. Thử lại sau ít phút. |
| AA tải tài liệu bị từ chối vì quá số trang dù trong giới hạn của Company | AI đang dùng giới hạn khác Company. Chạy lại đoạn "Giới hạn số trang tài liệu hiệp hội" ở mục 6 rồi restart AI. |
| AI 503 / matching chưa cấu hình | AI chưa chạy bằng `Start-Ai.ps1`, chưa áp Alembic (mục 7), hoặc chưa chạy lại mục 5.1 sau khi pull. |
| AI trả lời rất chậm | Ollama đang chạy CPU, hoặc có 2 container Ollama tranh cổng 11434. Chỉ giữ container GPU. |
| Mọi service đột ngột lỗi DB | Docker Desktop đã tắt: mở lại Docker và kiểm tra `docker ps`. |
| Service chạy nhưng dependency trả 503 | Service đích chưa chạy, chưa tin cậy chứng chỉ HTTPS, hoặc sai cổng (xem bảng mục 0). |

**Lệnh hữu ích**

```powershell
docker ps --format "table {{.Names}}\t{{.Status}}"                     # trạng thái container
docker exec postgres-pgvector psql -U postgres -Atc "SELECT datname FROM pg_database"  # danh sách DB
dotnet user-secrets list --project (Api 'company-membership') | Select-String -NotMatch 'Password|Pem|Key|Credential'  # xem cấu hình, ẩn bí mật
```
