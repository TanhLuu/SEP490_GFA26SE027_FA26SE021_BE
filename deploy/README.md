# BizConnect — hướng dẫn Docker Compose từ đầu đến cuối

## Cập nhật VPS qua GitHub Actions

- `update` tải các image ứng dụng. Image hạ tầng chỉ được tải khi thiếu. Nếu tải ứng dụng thất bại, quy trình dừng trước khi thay container. Khi cần nâng cấp hạ tầng, quản trị viên cập nhật riêng theo kế hoạch bảo trì.
- `web` chỉ cập nhật Web theo cơ chế blue/green. Lệnh này dùng chung khóa triển khai với `update` và không khởi động lại các service nghiệp vụ.
- Nếu một container báo `unhealthy` khi khởi tạo, hệ thống thử lại tối đa hai lần, cách nhau 20 giây. Lỗi cấu hình không có container báo `unhealthy` sẽ dừng ngay.
- `status` chỉ đọc trạng thái, liệt kê tên container, commit của image nếu có và ID image. So sánh từng service với lần build thành công gần nhất của chính service đó.

Muốn máy mới tự có dữ liệu như máy hiện tại: chuyển gói riêng `bundle.zip` và làm theo [hướng dẫn demo snapshot](demo-snapshot/README.md), rồi chạy `docker compose up -d --build` từ gốc BE. Clone Git riêng chưa mang theo dữ liệu và khóa của snapshot.

Tài liệu này hướng dẫn chuẩn bị máy, cấu hình, khởi động, kiểm tra và sử dụng backend BizConnect cùng Prometheus, Grafana, Ollama và k6. Các lệnh Bash dùng cho Ubuntu VPS; hướng dẫn Windows nằm ở cuối tài liệu.

**Cấu hình Compose hiện tại chạy ở môi trường Development.** Để dùng nghiệp vụ đầy đủ, cần có cấu hình bảo mật và kết nối giữa các service. Việc triển khai production còn cần TLS, domain và cấu hình riêng của môi trường đó.

## Mục lục

1. [Chuẩn bị máy](#1-chuẩn-bị-máy)
2. [Chuẩn bị cấu hình](#2-chuẩn-bị-cấu-hình)
3. [Khởi động lần đầu](#3-khởi-động-lần-đầu)
4. [Chạy sẽ tạo những gì](#4-chạy-sẽ-tạo-những-gì)
5. [Kiểm tra hệ thống](#5-kiểm-tra-hệ-thống)
6. [Sử dụng Grafana và Prometheus](#6-sử-dụng-grafana-và-prometheus)
7. [Sử dụng hai model AI](#7-sử-dụng-hai-model-ai)
8. [Chạy kiểm thử tải bằng k6](#8-chạy-kiểm-thử-tải-bằng-k6)
9. [Dừng, chạy lại và cập nhật](#9-dừng-chạy-lại-và-cập-nhật)
10. [Các cấu hình tùy chọn](#10-các-cấu-hình-tùy-chọn)
11. [Lỗi thường gặp](#11-lỗi-thường-gặp)
12. [Chạy trên Windows](#12-chạy-trên-windows)
13. [Các lệnh cần nhớ](#13-các-lệnh-cần-nhớ)

Nếu đã có Docker, code và cấu hình backend đầy đủ, bắt đầu từ mục 3. Nếu máy đã có dữ liệu, đọc mục 9 và mục 10.3 trước khi chọn cấu hình database.

## 1. Chuẩn bị máy

### 1.1 Phần mềm và tài nguyên

| Thành phần | Cần chuẩn bị |
|---|---|
| Hệ điều hành | Ubuntu 24.04 LTS là lựa chọn dễ bắt đầu; Windows cần Docker Desktop chạy Linux containers |
| Docker | Docker Engine và Compose v2.20 trở lên |
| GPU tùy chọn | NVIDIA GPU, NVIDIA Container Toolkit và Compose v2.30 trở lên |
| Database có sẵn | External override yêu cầu Compose v2.24.4 trở lên |
| RAM / ổ đĩa | Gợi ý 16 GB RAM và ít nhất 40 GB dung lượng trống cho toàn bộ backend, image và model; cần đo lại theo tải thực tế |
| Kết nối mạng | Lần đầu cần Internet để tải image, thư viện khi build và khoảng 2 GB trọng số model |
| Quyền truy cập | Tài khoản VPS có quyền chạy Docker và lấy repository BE |

GPU là tùy chọn. Ollama mặc định chạy bằng CPU; thời gian trả lời phụ thuộc phần cứng và độ dài yêu cầu. Không cần cài .NET SDK, Python, Node.js hoặc k6 trên host để chạy stack bằng Docker.

### 1.2 Cài Docker trên Ubuntu mới

Nếu đã có Docker hoạt động, bỏ qua phần cài đặt này.

Trên Ubuntu 24.04 có các gói tương ứng trong kho phần mềm:

```bash
sudo apt-get update
sudo apt-get install -y docker.io docker-compose-v2 git curl ca-certificates openssl
sudo systemctl enable --now docker
sudo usermod -aG docker "$USER"
```

Đăng xuất SSH rồi đăng nhập lại để quyền nhóm Docker có hiệu lực. Sau đó kiểm tra:

```bash
docker version
docker compose version
```

`docker version` phải hiển thị cả Client và Server. Nếu gói Compose không có hoặc phiên bản chưa đáp ứng tính năng cần dùng, cài theo [hướng dẫn Docker chính thức cho Ubuntu](https://docs.docker.com/engine/install/ubuntu/).

### 1.3 Lấy code và chọn đúng thư mục

Lấy repository BE bằng tài khoản Git của bạn. Thay `URL_REPOSITORY_BE` bằng URL repository thực tế:

```bash
git clone URL_REPOSITORY_BE SEP490_GFA26SE027_FA26SE021_BE
cd SEP490_GFA26SE027_FA26SE021_BE
```

Nếu code đã có, chỉ cần vào thư mục BE. Các lệnh trong tài liệu được chạy tại thư mục có:

```text
compose.yml
deploy/
services/
gateway/
tests/
```

`compose.yml` ở gốc BE nạp `deploy/docker-compose.yml`. Tên project mặc định là `deploy`, giữ cùng cách đặt tên với Compose cũ trong thư mục deploy.

## 2. Chuẩn bị cấu hình

### 2.1 Tạo file deploy/.env một lần

```bash
if [ ! -f deploy/.env ]; then
    cp deploy/.env.example deploy/.env
fi
nano deploy/.env
```

File `.env.example` là mẫu. `deploy/.env` chứa giá trị thực của máy triển khai và đã được Git ignore. Giữ lại file đã có để tránh thay nhầm cấu hình đang sử dụng.

Điền ít nhất username và password cho RabbitMQ:

```dotenv
RABBITMQ_DEFAULT_USER=bizconnect_operator
RABBITMQ_DEFAULT_PASS='THAY_BANG_MAT_KHAU_RIENG_CUA_BAN'
```

Giá trị trên là minh họa; thay mật khẩu mẫu trước khi chạy. Có thể tạo mật khẩu ngẫu nhiên để lưu vào file cấu hình:

```bash
openssl rand -hex 24
```

Trên VPS, cũng đặt các mật khẩu PostgreSQL, chín tài khoản database và hai Redis theo cấu hình của bạn. Compose có giá trị mặc định phục vụ Development. Với password database dùng trực tiếp trong connection string/URL, chuỗi hex giúp tránh lỗi ký tự phân cách; giá trị có ký tự đặc biệt cần được biểu diễn đúng theo loại connection string.

| Nhóm biến | Dùng để làm gì |
|---|---|
| `POSTGRES_PASSWORD` | Tài khoản quản trị PostgreSQL lúc khởi tạo |
| `IAM_DB_PASSWORD` đến `AI_DB_PASSWORD` | Mật khẩu tài khoản database riêng của từng service |
| `RABBITMQ_DEFAULT_USER`, `RABBITMQ_DEFAULT_PASS` | User/password khởi tạo broker Development |
| `REDIS_CACHE_PASSWORD`, `REDIS_CONTROL_PASSWORD` | Mật khẩu hai Redis; có thể thêm vào deploy/.env để thay mặc định |
| `IAM_JWT_*`, `IAM_HTTPS_BASE_URL` | Public trust và địa chỉ IAM cho các service đã được Compose ánh xạ |
| `COMMUNITY_LOOKUP_*` | Chữ ký riêng cho kết nối tra cứu Community |
| `OBSERVABILITY_ENABLED` | Bật/tắt xuất metrics từ các API; mặc định true |
| `AI_BOOTSTRAP_LOCAL_MODELS` | Đăng ký hai model khi danh mục AI trống; mặc định true |
| `K6_BASE_URL`, `PROMETHEUS_RW` | Địa chỉ Gateway và Prometheus nhìn từ container k6 |

**Không cần tạo file mật khẩu Grafana cho cách chạy mặc định.** Grafana tự tạo mật khẩu trong volume ở lần đầu; mục 6 hướng dẫn lấy mật khẩu.

### 2.2 Cấu hình backend để dùng đầy đủ nghiệp vụ

Điền RabbitMQ giúp Compose đọc được cấu hình. Để các API khởi động và dùng được nghiệp vụ, còn cần chuẩn bị:

| Cấu hình | Service/phần sử dụng |
|---|---|
| IAM issuer, audience, key ID và RSA signing/verification keys | Đăng nhập, JWT người dùng, trust của các service |
| Khóa PersonalData và IndexKey cố định | IAM, Platform-Tenant, Company-Membership |
| Khóa mã hóa MFA | IAM |
| Khóa ký và public trust của từng service gọi nội bộ | Platform, Company, Community, B2B, Insights, Notification và AI tùy hợp đồng |
| Địa chỉ REST/gRPC và TLS hợp lệ | Kết nối giữa các service |
| Khóa mã hóa SMTP và cấu hình email nội bộ | Notification và IAM khi dùng email |
| Firebase / PayOS | Khi bật push hoặc thanh toán tương ứng |

**Các khóa và kết nối này chưa có một script Ubuntu tự cấu hình toàn bộ trong Compose chính.** Cần dùng bộ runtime configuration đầy đủ của môi trường triển khai. [Hướng dẫn backend lần đầu](../docs/cai-dat/CAU-HINH-BACKEND-LAN-DAU.md) giải thích các nhóm khóa và trust; script `Configure-LocalDevelopment.ps1` trong tài liệu đó dành cho runtime Development trên Windows.

IAM có nhánh Development tự tạo cặp RSA khi chưa cấu hình đường dẫn khóa. Compose chính chưa mount volume riêng cho các khóa đó, nên khi triển khai bền vững cần cấp khóa/đường dẫn lưu trữ rõ ràng và chia sẻ đúng public trust.

Một biến được thêm vào `deploy/.env` chỉ có tác dụng khi Compose dùng biến đó. Các cấu hình chưa được ánh xạ cần truyền qua `environment`, `env_file` hoặc file settings được mount vào service.

Ví dụ minh họa cách cấp thêm cấu hình cho IAM, **chưa phải bộ cấu hình hoàn chỉnh cho toàn bộ backend**:

```yaml
# Ví dụ: /etc/bizconnect/runtime/compose.runtime.yml
services:
  iam-service:
    env_file: /etc/bizconnect/runtime/iam.env
    volumes:
      - /etc/bizconnect/secrets/iam:/run/secrets/iam:ro
```

Trong runtime env riêng của IAM:

```dotenv
Jwt__Issuer=ISSUER_CUA_MOI_TRUONG
Jwt__Audience=AUDIENCE_CUA_MOI_TRUONG
Jwt__KeyId=KEY_ID_CUA_MOI_TRUONG
Jwt__PrivateKeyPath=/run/secrets/iam/jwt-private.pem
Jwt__PublicKeyPath=/run/secrets/iam/jwt-public.pem
PersonalData__CurrentKeyVersion=v1
PersonalData__Keys__v1=KHOA_BASE64_32_BYTE
PersonalData__IndexKey=KHOA_INDEX_BASE64
MfaEncryption__ActiveKeyVersion=v1
MfaEncryption__Keys__v1=KHOA_MFA_BASE64_32_BYTE
```

Thay các giá trị minh họa, cấp quyền đọc cho user container và cung cấp các cấu hình còn lại theo hợp đồng service. Image .NET và AI hiện chạy bằng user app UID 1654; Grafana dùng UID 472. Khóa riêng chỉ cấp cho service cần ký; service nhận chỉ cần public verification material.

Các giá trị `environment` trong Compose ưu tiên hơn `env_file`. Vì vậy các biến JWT đã có trong Compose chính vẫn cần được điền đúng trong `deploy/.env`, tránh một giá trị rỗng ở Compose ghi đè runtime env.

Nếu dùng runtime override, giữ cùng bộ file cho mọi lệnh. Trên Bash có thể định nghĩa:

```bash
dc() {
    docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f /etc/bizconnect/runtime/compose.runtime.yml "$@"
}
```

Khi đó thay tiền tố `docker compose` trong các ví dụ dưới bằng `dc`, ví dụ `dc up -d --build`, `dc ps -a`, `dc run --rm k6`. Thêm các override GPU/database/file password vào cùng hàm nếu dùng chúng.

### 2.3 Các chức năng cần bật riêng

Các container hạ tầng có thể hoạt động trước khi ứng dụng sử dụng chúng. Kiểm tra thêm các công tắc sau khi chuẩn bị runtime:

| Chức năng | Cấu hình liên quan |
|---|---|
| RabbitMQ cho Company | `COMPANY_RABBITMQ_ENABLED`, user/password riêng và quyền broker phù hợp |
| RabbitMQ/outbox cho Billing | `BILLING_RABBITMQ_ENABLED`, `BILLING_OUTBOX_ENABLED` |
| Redis cho API .NET | `Redis__Cache__Enabled`, `Redis__Control__Enabled` và connection của từng service trong runtime configuration; cache cần control để invalidation |
| Redis cho AI | `AI_REDIS_CACHE_ENABLED`, `AI_REDIS_CACHE_URL`, `AI_REDIS_CONTROL_URL` và cấu hình transport phù hợp môi trường |
| Firebase push | `FCM_ENABLED`, `FCM_PROJECT_ID`, `FIREBASE_CREDENTIALS_DIR` và service-account JSON đúng quyền đọc |

Các cờ RabbitMQ/outbox trong mẫu đang để `false`; Redis của API cũng cần được cấu hình và bật riêng. Chạy container chưa tự bật toàn bộ cache, worker, email hoặc push. Chỉ bật chức năng sau khi có đủ cấu hình tương ứng.

## 3. Khởi động lần đầu

### 3.1 Kiểm tra cấu hình trước khi chạy

Với cấu hình mặc định:

```bash
docker compose config --quiet
```

Thành công không in lỗi. Nếu dùng override, kiểm tra bằng `dc config --quiet`.

Bước này kiểm tra việc đọc và ghép Compose. Nó chưa xác nhận khóa backend hợp lệ, database đã migrate hoặc API hoạt động. Lệnh `config` không có `--quiet` có thể in các giá trị cấu hình nhạy cảm; không đưa kết quả đó lên log chia sẻ.

### 3.2 Khởi tạo hạ tầng trước

Trên máy mới, chạy:

```bash
docker compose up -d postgres rabbitmq redis-cache redis-control prometheus grafana ollama
docker compose ps
```

Chờ PostgreSQL hiển thị `healthy`. Xem log khi cần:

```bash
docker compose logs --tail=100 postgres
```

Bật extension pgvector trong database AI một lần, sau khi PostgreSQL khởi tạo xong:

```bash
docker compose exec postgres psql -U postgres -d ai_db -v ON_ERROR_STOP=1 -c 'CREATE EXTENSION IF NOT EXISTS vector;'
```

Image PostgreSQL đã có thư viện pgvector, nhưng init SQL hiện tại chưa bật extension trong `ai_db`. Một số migration AI yêu cầu extension này. Lệnh trên giữ nguyên extension nếu đã có.

Nếu dùng database ngoài, thực hiện bước này trên đúng database AI bằng tài khoản quản trị của database đó; đọc mục 10.3. Một lựa chọn khác là cấp `AI_DATABASE_ADMIN_URL` đúng server để initializer AI cài extension theo [DATABASE-STARTUP.md](../docs/cai-dat/DATABASE-STARTUP.md).

### 3.3 Khởi động toàn bộ backend

Sau khi có cấu hình backend và database sẵn sàng:

```bash
docker compose up -d --build
docker compose ps -a
```

Ý nghĩa của lệnh:

| Phần | Ý nghĩa |
|---|---|
| `up` | Tạo/khởi động các service trong cấu hình |
| `-d` | Chạy nền, trả terminal lại cho bạn |
| `--build` | Build image ứng dụng từ code trước khi chạy |

Lần đầu Docker tải các image hạ tầng và image nền dùng để build .NET/Python/Node. Ollama tải model nên có thể cần chờ lâu tùy tốc độ mạng.

Thứ tự phụ thuộc chính:

1. PostgreSQL và các hạ tầng khởi động.
2. Các API .NET chờ database; Gateway chờ tám API .NET báo healthy.
3. Ollama sẵn sàng, job `ai-models-init` tải hai model còn thiếu.
4. Job `ai-model-catalog-init` áp khởi tạo database AI và đăng ký danh mục khi trống.
5. AI service khởi động sau khi job danh mục hoàn tất.
6. Prometheus sẵn sàng trước Grafana.
7. k6 chạy khi bạn gọi riêng, theo mục 8.

Xem tiến trình tải model:

```bash
docker compose logs -f ai-models-init ai-model-catalog-init
```

Nhấn `Ctrl+C` để ngừng xem log. Với stack đã chạy bằng `-d`, thao tác này giữ các container hoạt động.

## 4. Chạy sẽ tạo những gì

### 4.1 Container

Cấu hình có **17 service chạy thường trực**, **hai job khởi tạo** và **một job k6 theo yêu cầu**.

| Service | Vai trò | Cổng mặc định trên host |
|---|---|---|
| `postgres` | PostgreSQL 18 có thư viện pgvector | 127.0.0.1:5432 |
| `rabbitmq` | Broker và trang quản trị | 127.0.0.1:5672, 127.0.0.1:15672 |
| `redis-cache` | Cache có thể loại bỏ dữ liệu khi đầy | 127.0.0.1:6379 |
| `redis-control` | Redis điều phối có persistence | 127.0.0.1:6380 |
| `gateway` | Điểm gọi API chung | 5001 |
| `iam-service` | Tài khoản, xác thực, phân quyền | 5101 |
| `platform-tenant-service` | Nền tảng, hiệp hội, gói SaaS | 5201 |
| `company-membership-service` | Doanh nghiệp và hội viên | 5301 |
| `community-event-service` | Nội dung và sự kiện | 5401 |
| `b2b-networking-service` | Kết nối/giao dịch B2B | 5501 |
| `billing-payment-service` | Hóa đơn và thanh toán | 5601 |
| `notification-service` | Email, thông báo, push | 5701 |
| `insights-audit-service` | Phân tích và audit | 5801 |
| `ai-service` | API AI và listener gRPC | 5901, 5900 |
| `prometheus` | Lưu và truy vấn metrics | 127.0.0.1:9090 |
| `grafana` | Dashboard giám sát | 127.0.0.1:3000 |
| `ollama` | Phục vụ chung hai model | Nội bộ Docker, cổng 11434 |
| `ai-models-init` | Tải model còn thiếu rồi kết thúc | Không có |
| `ai-model-catalog-init` | Khởi tạo danh mục AI khi trống rồi kết thúc | Không có |
| `k6` | Job kiểm thử tải, mặc định không chạy cùng up | Không có |

Tên container thực tế có tiền tố project, thường như `deploy-grafana-1`. Dùng tên service trong `docker compose exec/logs` để không phụ thuộc tên container.

Compose này chạy backend. Web/Mobile được chạy hoặc triển khai từ repository frontend riêng. Nó cũng chưa bật Traefik, lịch backup hoặc dữ liệu demo tự động.

### 4.2 Image và mạng

Compose build image Gateway, tám API .NET và AI service từ source. AI service và job danh mục dùng chung image `bizconnect-ai-service:local` mặc định. Image k6 được tải khi chọn chạy job k6.

Compose tạo mạng mặc định, thường tên `deploy_default`. Các service gọi nhau bằng tên như `postgres`, `prometheus`, `ollama`.

### 4.3 Database và tài khoản database

Với volume PostgreSQL hoàn toàn mới, init SQL tạo chín database ứng dụng và tài khoản sở hữu riêng:

| Database | Tài khoản |
|---|---|
| `iam_db` | `iam_user` |
| `platform_tenant_db` | `platform_tenant_user` |
| `company_membership_db` | `company_membership_user` |
| `community_event_db` | `community_event_user` |
| `b2b_networking_db` | `b2b_networking_user` |
| `billing_payment_db` | `billing_payment_user` |
| `notification_db` | `notification_user` |
| `insights_audit_db` | `insights_audit_user` |
| `ai_db` | `ai_user` |

PostgreSQL vẫn có các database hệ thống của nó. Gateway không có database riêng.

Service áp migration đã có trong code khi khởi động theo cấu hình `Database__AutoMigrate`; seed nền của service tương ứng được nạp một lần. Cấu trúc schema hiệp hội được provision theo luồng tạo hiệp hội và nâng cấp khi đã đăng ký. Xem [database startup](../docs/cai-dat/DATABASE-STARTUP.md).

Init SQL chỉ chạy trên volume PostgreSQL mới. Đổi password trong `deploy/.env` ở một máy đã có database không tự đổi password của các role đã tạo.

### 4.4 Volume và dữ liệu bền vững

| Volume | Dữ liệu giữ lại |
|---|---|
| `postgres18-data` | Các database PostgreSQL |
| `rabbitmq-data` | Dữ liệu broker; khả năng giữ message còn tùy cấu hình queue/message |
| `redis-control-data` | Dữ liệu AOF của Redis control |
| `b2b-message-files` | File tin nhắn B2B khi được lưu vào ứng dụng |
| `prometheus-data` | Metrics, retention hiện tại 7 ngày |
| `grafana-data` | Database Grafana và file mật khẩu tự sinh |
| `ollama-models` | Trọng số model đã tải |

Tên Docker volume thường có tiền tố `deploy_`, ví dụ `deploy_grafana-data`. Xem volume:

```bash
docker volume ls --filter label=com.docker.compose.project=deploy
docker volume inspect deploy_grafana-data --format '{{.Mountpoint}}'
```

Nếu chọn project name khác, thay tên/prefix tương ứng. Redis cache lưu trong RAM, không có volume dữ liệu; mất cache sau restart là hành vi dự kiến.

Docker có thể tạo thư mục `deploy/firebase` khi dùng mount mặc định. Thư mục đó không tự có Firebase service-account JSON. Thư mục `tests/loadtests/results` và các file summary được tạo khi chạy k6.

### 4.5 Mật khẩu, model và tài khoản ứng dụng

| Phần | Được tạo như thế nào |
|---|---|
| Mật khẩu Grafana | Tự sinh chuỗi ngẫu nhiên, lưu trong volume; xem mục 6 |
| Hai model | Tải khi chưa có, dùng lại trọng số đã có |
| Danh mục AI | Nếu trống, tạo provider `ollama-local` và hai model theo mục 7 |
| Mật khẩu DB/broker/Redis | Lấy từ cấu hình môi trường hoặc mặc định Development đã khai báo |
| Super Admin | Tạo bằng operator riêng, xem mục 7.2 |
| Hiệp hội, doanh nghiệp, hóa đơn, dữ liệu demo | Tạo bằng luồng nghiệp vụ/seed demo chủ động |

Danh mục AI đã có dữ liệu được giữ nguyên. Gói SaaS, quyền sử dụng AI, chính sách AI, SMTP, PayOS và Firebase cần được cấu hình riêng; tải model không hoàn tất các bước nghiệp vụ này.

## 5. Kiểm tra hệ thống

### 5.1 Đọc trạng thái container

```bash
docker compose ps -a
```

| Trạng thái | Cách hiểu |
|---|---|
| `Up ... (healthy)` | Container hoạt động và healthcheck đang đạt |
| `Up` / `running` | Tiến trình hoạt động; service có thể không khai báo healthcheck |
| `health: starting` | Đang trong thời gian kiểm tra khởi động |
| `unhealthy` | Đọc log service để tìm lỗi |
| `Exited (0)` ở hai job init | Job kết thúc thành công, đây là trạng thái bình thường |
| `Exited (1)` hoặc mã lỗi khác | Job/tiến trình thất bại, cần xử lý trước khi coi hệ thống sẵn sàng |

Grafana hiện không khai báo healthcheck riêng, nên kiểm tra thêm HTTP ở bước dưới. Job k6 chạy bằng `--rm` sẽ được xóa container sau khi kết thúc.

### 5.2 Kiểm tra HTTP

Chạy trên máy đang chạy Docker:

```bash
curl -fsS http://127.0.0.1:5001/health
curl -fsS http://127.0.0.1:5001/health/ready
curl -fsS http://127.0.0.1:5901/health/ready
curl -fsS http://127.0.0.1:9090/-/ready
curl -fsS http://127.0.0.1:3000/api/health
```

Gateway `/health` trả `Healthy`; AI readiness trả JSON có `status=ready` khi đạt. HTTP 503 ở readiness cho biết chưa sẵn sàng. Gateway và AI cần được kiểm tra riêng: Gateway healthy chưa chứng minh model hoặc luồng nghiệp vụ AI hoạt động.

Swagger các API .NET trong Development nằm tại `http://127.0.0.1:5101/swagger` đến `5801/swagger`, theo bảng cổng. Frontend gọi qua Gateway `http://127.0.0.1:5001`.

### 5.3 Kiểm tra database và model

```bash
docker compose exec postgres psql -U postgres -d postgres -c 'SELECT datname FROM pg_database ORDER BY datname;'
docker compose exec postgres psql -U postgres -d ai_db -c "SELECT extname FROM pg_extension WHERE extname='vector';"
docker compose exec ollama ollama list
```

Danh sách model cần có `qwen2.5:3b` và `qwen3-embedding:0.6b`.

## 6. Sử dụng Grafana và Prometheus

### 6.1 Lấy mật khẩu và đăng nhập

```bash
docker compose exec grafana cat /var/lib/grafana/.secrets/admin-password
```

Mở `http://127.0.0.1:3000`, đăng nhập user `admin` và mật khẩu vừa đọc. Mật khẩu nằm **bên trong volume Grafana**, mặc định không tạo file password trong `/etc` của VPS. File mới được bảo vệ bằng quyền chỉ chủ sở hữu đọc/ghi, và script không in mật khẩu vào log.

Khởi động lại giữ nguyên file. Nếu Grafana database đã có tài khoản từ trước, file mới hoặc file đổi nội dung không tự đổi mật khẩu tài khoản đó. Đổi mật khẩu trong Grafana khi đã đăng nhập; xem mục 10.2 nếu dùng file tự quản lý.

### 6.2 Truy cập khi Grafana nằm trên VPS

`127.0.0.1` trong browser trên máy bạn trỏ tới máy bạn. Mở một terminal trên máy cá nhân và tạo SSH tunnel:

```bash
ssh -L 3000:127.0.0.1:3000 -L 9090:127.0.0.1:9090 -L 5001:127.0.0.1:5001 user@VPS_IP
```

Thay user/IP thật, giữ terminal SSH này mở. Trên máy cá nhân truy cập:

- Grafana: `http://127.0.0.1:3000`.
- Prometheus: `http://127.0.0.1:9090`.
- Gateway qua tunnel: `http://127.0.0.1:5001`.

Cấu hình hiện bind Grafana/Prometheus vào loopback VPS. Nếu cổng local đang bận, đổi vế đầu, ví dụ `-L 3001:127.0.0.1:3000`, rồi mở `http://127.0.0.1:3001`.

### 6.3 Xem dashboard

Vào Dashboards → thư mục **BizConnect**:

| Dashboard | Cách dùng |
|---|---|
| `BizConnect - Service health` | Xem heartbeat, uptime, HTTP p95 và tỷ lệ HTTP 5xx |
| `BizConnect - Verified Load Tests` | Xem kết quả k6 theo testid và khoảng thời gian chạy |

Đường dẫn trực tiếp:

```text
http://127.0.0.1:3000/d/bizconnect-services
http://127.0.0.1:3000/d/bizconnect-k6-performance
```

Datasource **BizConnect Prometheus** đã được provision. Dashboard HTTP cần có request thực tế để có dữ liệu; dashboard k6 cần bạn chạy k6 trước.

### 6.4 Truy vấn Prometheus

Mở Prometheus, vào màn hình truy vấn và thử:

```promql
bizconnect_heartbeat_seconds
```

Các API gửi metrics OTLP vào `http://prometheus:9090/api/v1/otlp/v1/metrics`. k6 gửi remote-write vào `http://prometheus:9090/api/v1/write`. Vì nhận metrics dạng push, danh sách scrape Targets trống không tự chứng minh metrics bị lỗi.

HTTP tới tên service `prometheus` được cho phép trong Development khi bật tùy chọn tương ứng. Production vẫn yêu cầu HTTPS. Đặt `OBSERVABILITY_ENABLED=false` tắt xuất metrics của API, nhưng giữ các container giám sát nếu vẫn nằm trong cấu hình.

## 7. Sử dụng hai model AI

### 7.1 Kiểm tra Ollama và danh mục

Một container Ollama phục vụ:

| Model | Chức năng | Code trong danh mục mới |
|---|---|---|
| `qwen2.5:3b` | Chat / sinh câu trả lời | `qwen2.5-3b` |
| `qwen3-embedding:0.6b` | Embedding / vector tìm kiếm | `qwen3-embedding-0.6b` |

Job tải model kiểm tra trọng số đã có trước khi tải. Tải lỗi làm job thất bại và AI service chờ xử lý. Trọng số được giữ trong `ollama-models`.

Job danh mục chỉ đăng ký khi danh mục AI trống:

- Provider code: `ollama-local`.
- Provider URL: `http://ollama:11434/v1`.
- Hai model enabled như bảng trên.

Nếu danh mục đã tồn tại, bên vận hành kiểm tra URL/code theo [AI-MODEL-RUNTIME.md](../docs/ai/AI-MODEL-RUNTIME.md). SA chỉ xem trạng thái và kiểm tra kết nối. `localhost` trong AI container trỏ tới AI container; dùng tên `ollama` để gọi service Ollama trong cùng mạng Docker.

Có thể thử riêng model chat:

```bash
docker compose exec ollama ollama run qwen2.5:3b "Hãy chào bằng một câu tiếng Việt."
```

Đây là kiểm tra model, chưa kiểm tra JWT, chính sách hay quyền dùng AI của hiệp hội.

### 7.2 Tạo Super Admin khi chưa có tài khoản

Sau khi IAM đã có cấu hình bảo mật và database, dùng operator `--bootstrap-super-admin`. Ví dụ Bash nhập thông tin qua môi trường:

```bash
read -r -p 'Email Super Admin: ' BootstrapSuperAdmin__Email
read -r -p 'Tên hiển thị: ' BootstrapSuperAdmin__DisplayName
read -r -s -p 'Mật khẩu tạm: ' BootstrapSuperAdmin__InitialPassword
printf '\n'
export BootstrapSuperAdmin__Email BootstrapSuperAdmin__DisplayName BootstrapSuperAdmin__InitialPassword

docker compose run --rm --no-deps -e BootstrapSuperAdmin__Enabled=true -e BootstrapSuperAdmin__Email -e BootstrapSuperAdmin__DisplayName -e BootstrapSuperAdmin__InitialPassword iam-service --bootstrap-super-admin

unset BootstrapSuperAdmin__Email BootstrapSuperAdmin__DisplayName BootstrapSuperAdmin__InitialPassword
```

Mật khẩu tạm cần 10–128 ký tự, có chữ hoa, chữ thường, chữ số và ký tự đặc biệt. Dùng cùng runtime override nếu stack của bạn có override.

Operator trả thông báo tạo tài khoản hoặc tài khoản đã tồn tại. Tài khoản hiện có được giữ lại. Lần đăng nhập đầu cần đổi mật khẩu và hoàn tất MFA. Operator này cần đầy đủ cấu hình IAM như service; nếu thiếu khóa, xử lý cấu hình trước khi thử lại.

Super Admin mất cả điện thoại và mã khôi phục: xem lệnh `--reset-super-admin-mfa` ở [SUPER-ADMIN-BOOTSTRAP.md](../docs/cai-dat/SUPER-ADMIN-BOOTSTRAP.md#7-super-admin-mất-cả-điện-thoại-và-mã-khôi-phục).

### 7.3 Hoàn tất quyền AI và kiểm tra trên giao diện

Sau khi Web được triển khai/chạy và trỏ đúng Gateway:

1. Đăng nhập bằng Super Admin.
2. Mở quản trị AI, kiểm tra provider/model và thử kết nối tới Ollama.
3. Xem Tình trạng AI và kiểm tra kết nối. Cấu hình kỹ thuật do triển khai cung cấp, không có form chính sách SA.
4. Trong gói nền tảng, bật quyền AI và cấu hình lượt hỏi/lượt phân tích, không chọn model hay số suất.
5. Gán/đăng ký gói nền tảng có hiệu lực cho hiệp hội.
6. Cấu hình gói hội viên và quyền/hạn mức tương ứng; tài khoản doanh nghiệp cần đủ điều kiện sử dụng.
7. Với hỏi đáp tài liệu, tải tài liệu đúng hiệp hội và chờ xử lý/indexing.
8. Thử một yêu cầu AI bằng tài khoản đủ quyền và kiểm tra câu trả lời.

SMTP, PayOS và push Firebase được cấu hình theo chức năng bạn sử dụng. Xem [backend lần đầu](../docs/cai-dat/CAU-HINH-BACKEND-LAN-DAU.md), [chính sách AI](../docs/ai/AI-USAGE-POLICY.md), [FCM](../docs/van-hanh/CAU-HINH-FCM.md) và [demo seed](../docs/cai-dat/CHAY-SEED-DEMO.md).

Đặt `AI_BOOTSTRAP_LOCAL_MODELS=false` nếu tự quản lý danh mục. Warmup native hiện mặc định tắt trong Compose; warmup chỉ nạp model đã tải vào RAM/VRAM. Chi tiết phần cứng/model nằm ở [AI-MODEL-RUNTIME.md](../docs/ai/AI-MODEL-RUNTIME.md).

## 8. Chạy kiểm thử tải bằng k6

### 8.1 Kiểm tra nhỏ trước

Khi Gateway và Prometheus đã sẵn sàng:

```bash
docker compose run --rm k6
```

Mặc định chạy bài 1, profile `verify`: một VU kiểm tra Gateway trong 5 giây. VU là người dùng ảo của công cụ tạo tải, không đồng nghĩa một tài khoản nghiệp vụ.

Job gửi kết quả vào Prometheus và lưu summary trên host:

```text
tests/loadtests/results/<testid>.summary.json
```

Container k6 được xóa sau khi kết thúc; summary và metrics đã gửi vẫn được giữ ở nơi lưu tương ứng. Không cần cài k6 trên Ubuntu.

### 8.2 Chọn bài test

| TEST_NUMBER | Nội dung | Dữ liệu cần có |
|---|---|---|
| 1 | Gateway health | Backend sẵn sàng |
| 2 | Bài viết công khai | Tenant thật |
| 3 | Landing/articles, tùy chọn B2B | Tenant thật; token doanh nghiệp hội viên nếu bật B2B |

`TEST_PROFILE=verify` chạy nhỏ, thông thường tối đa hai VUs trong 5 giây. `TEST_PROFILE=load` dùng tải của bài test.

Cách nhanh nhất trên VPS là `bash tests/loadtests/run-all.sh <tên-miền-con>`: tự lấy slot gateway, đổi tên miền con thành Tenant GUID và chạy lần lượt bài 1, 2, 3 (xem [tests/loadtests/README.md](../tests/loadtests/README.md)). Chạy tay từng bài:

```bash
read -r -p 'Tenant GUID: ' TENANT_ID
docker compose run --rm -e TEST_NUMBER=3 -e TEST_PROFILE=verify -e TENANT_ID="$TENANT_ID" k6
```

Sau khi bài nhỏ đạt, có thể chạy mức tải chủ động chọn:

```bash
docker compose run --rm -e TEST_NUMBER=3 -e TEST_PROFILE=load -e LOADTEST_VUS=20 -e TENANT_ID="$TENANT_ID" k6
```

Bài 3 profile load mặc định có thể lên 1.000 VUs nếu không đặt `LOADTEST_VUS`. Chọn tải phù hợp tài nguyên VPS và mục đích kiểm thử. Ở chế độ server, thêm `-e BASE_URL=http://gateway-blue:8080` (hoặc `gateway-green`) theo slot đang phục vụ.

### 8.3 Thêm danh bạ B2B vào bài 3

Ví dụ với access token còn hạn của một doanh nghiệp hội viên:

```bash
read -r -s -p 'Access token: ' ACCESS_TOKEN
printf '\n'
export ACCESS_TOKEN
docker compose run --rm -e TEST_NUMBER=3 -e TEST_PROFILE=verify -e TENANT_ID="$TENANT_ID" -e INCLUDE_B2B=1 -e ACCESS_TOKEN k6
unset ACCESS_TOKEN
```

### 8.4 Đọc kết quả

1. Xem exit code/thông báo trong terminal.
2. Xem summary mới trong `tests/loadtests/results`.
3. Mở dashboard k6.
4. Chọn testid trùng tên lần chạy và khoảng thời gian bao phủ lần chạy.

| assessment.status | Ý nghĩa |
|---|---|
| `PASSED_CONFIGURED_CHECKS` | Có workload và đạt các check/threshold đã cấu hình |
| `FAILED` | Có threshold thất bại |
| `NO_VALID_WORKLOAD` | Chưa có workload hợp lệ để kết luận |

Job giữ exit code của k6. Thiếu credentials/fixture, sai route hoặc setup thất bại cần xử lý trước khi báo kết quả đạt. Mỗi lần sinh testid mới; dùng testid đã có summary sẽ bị chặn để giữ bằng chứng cũ.

HTTP 200 cần đúng nội dung hợp đồng mới được bài test coi là thành công. Global p95/p99 của toàn đợt lấy từ raw summary; trung bình percentile trên các time-series không tương đương percentile toàn bộ request. Bài đọc công khai cũng chưa chứng minh tải AI, lượt ghi hay số tài khoản đồng thời.

### 8.5 Địa chỉ và file kết quả

Container k6 mặc định dùng:

```dotenv
K6_BASE_URL=http://gateway:8080
PROMETHEUS_RW=http://prometheus:9090/api/v1/write
```

Trong container, `localhost` trỏ tới container k6. Nếu chạy k6 native trên host, Gateway Compose là `http://localhost:5001` và Prometheus là `http://localhost:9090`.

Trên Linux, job mặc định dùng root để ghi vào thư mục results do Docker tạo, đồng thời bỏ các Linux capabilities. Nếu muốn file thuộc user host, tạo sẵn thư mục và đặt UID/GID của bạn trong `deploy/.env`:

```bash
mkdir -p tests/loadtests/results
id -u
id -g
```

Thêm `K6_UID` và `K6_GID` bằng các số vừa đọc. Thư mục phải cho UID/GID đó quyền ghi; việc đổi UID không tự đổi chủ sở hữu file đã có.

## 9. Dừng, chạy lại và cập nhật

### 9.1 Dừng và chạy lại

| Lệnh | Hành vi |
|---|---|
| `docker compose stop` | Dừng container, giữ container và volume |
| `docker compose up -d` | Tạo/khởi động lại theo cấu hình, giữ dữ liệu volume |
| `docker compose restart grafana` | Restart tiến trình của service đã có |
| `docker compose down` | Gỡ container/mạng do stack quản lý, giữ named volume |
| `docker compose down -v` | Xóa cả named volume: mất DB, model, metrics và mật khẩu trong volume |

Vận hành thông thường dùng `stop` hoặc `down` không kèm `-v`. Sau đó chạy lại bằng `up -d`.

Các service thường trực dùng restart policy `unless-stopped`; Docker daemon bật cùng VPS giúp chúng khởi động lại sau reboot nếu chưa bị dừng chủ động. Job init đã kết thúc không có restart policy thường trực.

### 9.2 Áp dụng thay đổi

Sau khi sửa biến môi trường/Compose:

```bash
docker compose up -d
```

Sau khi cập nhật code ứng dụng đã được kiểm tra:

```bash
docker compose up -d --build
```

`restart` không tự áp dụng cấu hình môi trường mới. Migration mới trong code có thể thay đổi cấu trúc/dữ liệu; xem migration và sao lưu trước khi cập nhật môi trường có dữ liệu quan trọng.

Đổi project name hoặc dùng `-p` khác có thể tạo bộ volume mới. Giữ cùng tên project và cùng bộ override khi muốn dùng lại dữ liệu hiện có.

### 9.3 Sao lưu

Cần sao lưu database **và** các khóa bên ngoài repository, đặc biệt PersonalData, MFA và SMTP. Có bản database nhưng mất khóa mã hóa vẫn có thể không đọc lại được dữ liệu.

Volume là nơi lưu bền vững của container, chưa thay thế một bản backup độc lập. Compose Development này không kèm lịch backup; **chế độ server** (compose.yml ở gốc repo) có sẵn container `database-backup` tự `pg_dump` 9 database lúc 02:00 giờ Việt Nam vào volume `deploy_database-backups`. Quy trình backup/restore PostgreSQL nằm ở [backup/RUNBOOK.md](backup/RUNBOOK.md); cách chạy tách riêng cho môi trường khác dùng `deploy/backup/compose.yml`.

## 10. Các cấu hình tùy chọn

### 10.1 Bật GPU cho Ollama

Cần NVIDIA GPU, driver, NVIDIA Container Toolkit và Compose v2.30 trở lên:

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f deploy/docker-compose.ollama-gpu.yml up -d --build
```

Xem trạng thái GPU/model:

```bash
docker compose exec ollama ollama ps
docker compose logs --tail=100 ollama
```

Model chưa được dùng có thể chưa nằm trong VRAM. GPU override chỉ cấu hình GPU cho Ollama; cài driver/toolkit là bước chuẩn bị host riêng.

### 10.2 Dùng file mật khẩu Grafana tự quản lý

Cách mặc định tự sinh password trong volume đã đủ để bắt đầu. Nếu muốn dùng file trên Ubuntu:

```bash
sudo install -d -m 0755 /etc/bizconnect/secrets
sudo nano /etc/bizconnect/secrets/grafana-password.txt
sudo chown 472:0 /etc/bizconnect/secrets/grafana-password.txt
sudo chmod 0400 /etc/bizconnect/secrets/grafana-password.txt
```

Nhập một mật khẩu bạn chọn vào file, lưu và thoát editor. UID 472 của Grafana phải đọc được file.

Trong `deploy/.env`:

```dotenv
GRAFANA_PASSWORD_FILE=/etc/bizconnect/secrets/grafana-password.txt
```

Khởi động bằng override:

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f deploy/docker-compose.grafana-password-file.yml up -d --build
```

Compose mount file vào `/run/secrets/grafana_password`; Grafana đọc nội dung file. Biến đường dẫn này chỉ dùng khi có password-file override. Mật khẩu admin đã nằm trong database Grafana không tự đổi khi đổi nội dung file.

### 10.3 Dùng PostgreSQL hiện có

Áp dụng khi container database tên `postgres-pgvector` nằm trên mạng `bizconnect-local`. Kiểm tra trước:

```bash
docker ps --filter name=postgres-pgvector
docker network inspect bizconnect-local
```

Database/tài khoản service cần được chuẩn bị sẵn, password trong `deploy/.env` phải khớp. Không áp lại init SQL tạo role/database vào DB đang có dữ liệu.

Nếu extension vector chưa có, bật bằng tài khoản quản trị trên đúng `ai_db`:

```bash
docker exec postgres-pgvector psql -U postgres -d ai_db -v ON_ERROR_STOP=1 -c 'CREATE EXTENSION IF NOT EXISTS vector;'
```

Sau đó:

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f deploy/docker-compose.external.yml up -d --build
```

PostgreSQL của Compose chính không chạy trong cấu hình này. AI service và job danh mục trỏ tới `postgres-pgvector`. Các migration của build hiện tại vẫn có thể được áp lên database đó; dùng bộ cấu hình và bản sao lưu phù hợp.

Nếu đã có RabbitMQ, Redis, Grafana hoặc Gateway ngoài stack này, cần điều chỉnh/bổ sung override để tránh trùng cổng. External override hiện chỉ giải quyết PostgreSQL ngoài.

### 10.4 Chỉ chạy giám sát hoặc dùng nhiều override

Backend chạy native có thể dùng:

```bash
docker compose -p bizconnect-observability -f deploy/docker-compose.observability.yml up -d
```

Chỉ chạy một bộ Prometheus/Grafana trên các cổng 9090/3000. Compose chính đã có hai service này.

Khi ghép GPU, database hoặc runtime riêng, luôn giữ cùng danh sách file cho up/logs/exec/run/down. Ví dụ Bash:

```bash
dc() {
    docker compose --env-file deploy/.env -f deploy/docker-compose.yml -f deploy/docker-compose.external.yml -f deploy/docker-compose.ollama-gpu.yml "$@"
}
dc config --quiet
dc up -d --build
dc ps -a
dc run --rm k6
```

Muốn triển khai edge/domain/TLS, xem [Traefik README](traefik/README.md). Cấu hình đó cần chuẩn bị riêng; stack Development hiện mở các cổng API theo bảng cổng ở mục 4.

## 11. Lỗi thường gặp

Bắt đầu bằng:

```bash
docker compose ps -a
docker compose logs --tail=150 TEN_SERVICE
```

Thay `TEN_SERVICE` bằng service gặp lỗi.

| Dấu hiệu | Kiểm tra và cách xử lý |
|---|---|
| Không tìm thấy compose configuration | Vào đúng thư mục gốc BE có compose.yml |
| Thiếu RABBITMQ_DEFAULT_USER/PASS | Điền hai giá trị trong deploy/.env, kiểm tra bằng config --quiet |
| Docker không kết nối được daemon | Kiểm tra docker version; bật Docker daemon/desktop và quyền Docker của user |
| Port is already allocated | Có runtime khác dùng cổng; xác định container/process trước khi chọn override/cổng khác |
| PostgreSQL còn starting | Chờ healthcheck, đọc log postgres; không xóa volume để xử lý thời gian khởi động |
| AI lỗi permission denied to create extension vector | Thực hiện bước pgvector ở mục 3.2 trên đúng ai_db |
| JWT / PersonalData / MFA configuration invalid | Cấp cấu hình runtime và các khóa cố định theo mục 2.2 |
| AI_AUTH_CONFIGURATION_INVALID | Kiểm tra public trust, issuer/audience/subjects và đường dẫn key bên trong AI container |
| Job tải model Exited khác 0 | Xem log ai-models-init, kiểm tra Internet/dung lượng; chạy lại up sau khi xử lý |
| Model có trong Ollama nhưng AI chưa dùng được | Kiểm tra provider URL, cặp model dùng chung của SA và entitlement |
| AI_MODEL_NOT_CONFIGURED | Bên vận hành chọn đúng một CHAT và một EMBEDDING; xem AI-MODEL-RUNTIME.md |
| Grafana không nhận mật khẩu trong file | Kiểm tra có volume/database cũ với mật khẩu tài khoản đã tồn tại |
| Grafana file password không đọc được | Kiểm tra quyền đọc UID 472 hoặc override path; giữ mật khẩu cũ khi có dữ liệu |
| Dashboard chưa có dữ liệu | Chọn thời gian, phát request thực tế; k6 cần có lần chạy và testid đúng |
| Prometheus Targets trống | Stack dùng OTLP/remote-write push; kiểm tra truy vấn metrics và log exporter |
| k6 thiếu tenant/token/fixture | Chuẩn bị dữ liệu đúng bài test; bài 1 là lựa chọn kiểm tra nhỏ ít điều kiện |
| k6 TESTID already has a result | Chọn TESTID mới hoặc bỏ biến để tự sinh |
| k6 permission denied tại results | Kiểm tra owner/quyền thư mục và K6_UID/K6_GID; đổi UID không đổi quyền file cũ |
| k6 chọn bài 5/6/7 | Dùng bài 1/2/3/4/8; kịch bản cũ vẫn bị chặn |
| File shell bị lỗi CRLF | Pull đúng .gitattributes; ba script container cần line ending LF |
| API 401/403 | Kiểm tra token, trust, vai trò và quyền nghiệp vụ; HTTP readiness không kiểm tra các quyền đó |

Sau khi sửa cấu hình, dùng cùng bộ Compose để chạy lại `up -d` hoặc `up -d --build` nếu sửa code. Giữ lại dữ liệu và khóa trong quá trình chẩn đoán.

## 12. Chạy trên Windows

Dùng Docker Desktop chạy Linux containers. Mở PowerShell tại thư mục BE:

```powershell
if (!(Test-Path -LiteralPath deploy/.env)) {
    Copy-Item deploy/.env.example deploy/.env
}
notepad deploy/.env
docker compose config --quiet
docker compose up -d postgres rabbitmq redis-cache redis-control prometheus grafana ollama
docker compose ps
```

Sau khi PostgreSQL healthy:

```powershell
docker compose exec postgres psql -U postgres -d ai_db -v ON_ERROR_STOP=1 -c "CREATE EXTENSION IF NOT EXISTS vector;"
docker compose up -d --build
docker compose ps -a
docker compose exec grafana cat /var/lib/grafana/.secrets/admin-password
docker compose run --rm k6
```

Kiểm tra HTTP bằng `curl.exe` để tránh alias `curl` của Windows PowerShell:

```powershell
curl.exe -fsS http://127.0.0.1:5001/health/ready
curl.exe -fsS http://127.0.0.1:5901/health/ready
```

Cấu hình backend/runtime keys ở mục 2.2 vẫn cần có. Với máy Windows đã chạy backend native, Docker có thể gặp trùng cổng; dùng đúng cấu hình cho runtime bạn chọn.

SSH tunnel ở mục 6 cũng dùng được từ PowerShell có OpenSSH. Các ví dụ `read`, hàm `dc()` và lệnh `sudo` thuộc Bash/Ubuntu; dùng công cụ nhập secret của PowerShell hoặc [hướng dẫn Windows](../docs/cai-dat/CAU-HINH-BACKEND-LAN-DAU.md) cho thao tác tương ứng.

## 13. Các lệnh cần nhớ

Bảng này dùng cho cấu hình mặc định, sau khi hoàn tất phần chuẩn bị lần đầu:

| Việc cần làm | Lệnh |
|---|---|
| Chạy hệ thống | `docker compose up -d --build` |
| Xem mọi container, cả job đã kết thúc | `docker compose ps -a` |
| Xem log một service | `docker compose logs -f TEN_SERVICE` |
| Lấy mật khẩu Grafana | `docker compose exec grafana cat /var/lib/grafana/.secrets/admin-password` |
| Xem model đã tải | `docker compose exec ollama ollama list` |
| Chạy k6 kiểm tra nhỏ | `docker compose run --rm k6` |
| Dừng, giữ container/dữ liệu | `docker compose stop` |
| Gỡ container, giữ named volume | `docker compose down` |
| Chạy lại | `docker compose up -d` |

Cấu hình và script khởi tạo đã được kiểm tra bằng Compose config cùng các test offline. Việc hoàn tất triển khai trên một VPS cụ thể vẫn cần kiểm tra readiness, đăng nhập và các luồng nghiệp vụ trên môi trường đó theo mục 5–8.
