# Triển khai Traefik và chuyển gateway

Local mặc định chỉ mở HTTP tại `127.0.0.1:8088`; TLS/VPS chưa bật. Traefik không dùng Docker socket, không mở dashboard và không ghi access log chứa query của SignalR. Việc tạo/chạy container cần quyền của người vận hành; lượt G1 ngày 21/10 đã được người dùng cho phép và kiểm chứng, xem [báo cáo G1](../../docs/do-an/KIEM-THU-VAN-HANH-G1.md).

## Local

1. Chọn một thư mục cấu hình sinh ra bên ngoài source và một thư mục trạng thái certificate rỗng do người vận hành quản lý. Không đặt credential hoặc certificate trong Git.
2. Sinh file route, ví dụ khi upstream chạy bằng Docker:

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/traefik/routing.py init --base-domain localhost --blue http://gateway-blue:8080 --green http://gateway-green:8080 --web http://host.docker.internal:5173 --output E:/BizConnectRuntime/traefik/dynamic/routes.yml
```

Web đang chạy local cần lắng nghe interface mà container truy cập được; chỉ cấu hình interface phục vụ môi trường Development. Khi dùng web container, thay origin bằng tên service/port thật do antigravity xác nhận. Giữ Host gốc để FE đọc subdomain.

3. Người vận hành cấu hình `TRAEFIK_DYNAMIC_DIR`, `TRAEFIK_ACME_DIR`, `GATEWAY_RUNTIME_ENV_FILE` ngoài repo. Overlay mới phải đặt sau các Compose/runtime overlay đang dùng. Các service gateway-blue/green kế thừa gateway gốc nhưng không publish port; chạy trong cùng network với upstream. Profile `bluegreen` chỉ dành cho lúc đã chuẩn bị đủ runtime.
4. Khi được phép triển khai, khởi chạy các service cần thiết. Với Web/Gateway chạy bằng tiến trình local, dùng `compose.local.yml` để chỉ tạo Traefik, không tự tạo hai gateway container:

```powershell
docker compose -p bizconnect-edge -f deploy/traefik/compose.local.yml up -d --no-deps traefik
```

Đặt các biến runtime ở bước 3 trước khi chạy. `TRAEFIK_STATIC_CONFIG` nên là đường dẫn tuyệt đối. Trong cấu hình route local, blue/green trỏ tới cổng HTTP thật của Gateway qua `host.docker.internal`; Web tương tự. Cổng Development phải truy cập được từ Docker. Truy cập `http://localhost:8088` hoặc `<subdomain thật>.localhost:8088`. Không chạy `down` hoặc thay runtime đang dùng khi chưa phối hợp người vận hành.

Nếu Docker Hub không truy cập được, `Dockerfile.local` hỗ trợ tạo image tối thiểu từ binary Linux chính thức đã đối chiếu checksum và CA công khai. Chuẩn bị riêng thư mục build chỉ gồm `traefik` và `ca-certificates.crt`, rồi build và đặt `TRAEFIK_IMAGE` thành tên image local. Không đưa binary chưa kiểm chứng, chứng chỉ riêng, key hay credential vào context. Image trung gian dùng `postgres:18` để tạo thư mục 0755; image cuối là `scratch`, chạy UID 65532. File CA là 0644. Test health của container phải đạt trước khi kiểm tra route.

Gateway cần CORS origins/subdomain origins khớp scheme/port, cấu hình proxy đáng tin và Web phải dùng URL API cùng origin hoặc origin Gateway đã cho phép. Subdomain không cấp quyền tenant. Gateway vẫn chặn các API nội bộ; Traefik không bỏ prefix API và không đưa AI internal API ra public.

## Blue-green

### Trên server (chế độ mặc định của VPS)

`deploy/compose.server.yml` chạy thường trực 4 slot: `gateway-blue/green` và `web-blue/green`. Mỗi slot ghim image bằng biến riêng trong `.env` gốc (`GATEWAY_BLUE_IMAGE`, `GATEWAY_GREEN_IMAGE`, `WEB_BLUE_IMAGE`, `WEB_GREEN_IMAGE`) nên `docker compose up -d` trần không bao giờ tạo lại slot đang phục vụ. Định tuyến nằm trong named volume `traefik-dynamic`:

- `routes.yml` — mọi router (API, /download, web), chép từ `deploy/traefik/server/dynamic/routes.yml` mỗi lần `up` bởi job `traefik-routes-init` (git pull route mới có hiệu lực);
- `active.yml` — chỉ chứa lựa chọn slot (service `gateway`/`business-web` weighted + header `X-BizConnect-Gateway-Slot`/`X-BizConnect-Web-Slot`); job init chỉ tạo khi chưa có (mặc định blue), nên trạng thái slot bền qua restart và không bị git pull ghi đè.

`deploy/deploy.sh update` (cron 10 phút) cập nhật backend kiểu cũ, còn gateway/web: bật slot nghỉ bằng image mới → chờ healthy → `routing.py set-active` chuyển route (health 3 lần, atomic replace, lỗi thì khôi phục) → giữ slot cũ chạy làm rollback tức thì (`deploy.sh rollback gateway|web`). Xem slot: `deploy.sh status`.

Chuyển slot bằng tay (chạy routing.py trong container trên network của stack):

```bash
docker run --rm --network deploy_default -v deploy_traefik-dynamic:/etc/traefik/dynamic \
  -v "$PWD/deploy/traefik/routing.py:/opt/routing.py:ro" python:3.12-slim \
  python3 /opt/routing.py set-active --component gateway --file /etc/traefik/dynamic/active.yml \
  --target green --probe-url http://gateway-green:8080 --proxy-url http://traefik:8080 --host <domain>
```

Test: `test_routing_slots.py` (unittest, không cần container) phủ đọc/chuyển slot, khôi phục khi health hoặc proxy xác nhận thất bại, và lock chống chuyển đồng thời.

### Dev/local (overlay docker-compose.traefik.yml)

Hai gateway phải dùng cấu hình tương đương, truy cập cùng các backend và schema tương thích. Bản mới phải được người vận hành chạy sẵn. Script chỉ kiểm tra health và cập nhật file route; không start/stop/recreate container.

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/traefik/routing.py switch --file E:/BizConnectRuntime/traefik/dynamic/routes.yml --target green --probe-url http://127.0.0.1:5003 --proxy-url http://127.0.0.1:8088 --host hbba.localhost
```

`probe-url` phải đi trực tiếp tới đúng gateway green đã cấu hình (ví dụ chạy script trong network Docker thì dùng `http://gateway-green:8080`). Không được trỏ probe vào bản blue hay một health server khác. Script yêu cầu ba lần HTTP 200, không theo redirect, sau đó đổi route bằng atomic replace và chờ proxy xác nhận slot mới. Xác nhận thất bại/hủy thao tác thì phục hồi file route cũ. Có lock chống hai lần chuyển đồng thời; lock còn sót sau khi process bị kill cần kiểm tra trước khi gỡ bằng tay.

Không dừng bản cũ ngay: các WebSocket đang mở vẫn gắn bản cũ, còn request mới sang bản mới. Chờ drain theo cửa sổ vận hành rồi người vận hành mới quyết định dừng. Chuyển traffic không rollback migration hoặc dữ liệu. Health Gateway hiện kiểm tra tiến trình; cần smoke test chức năng đăng nhập/API quan trọng trước khi ngừng bản cũ.

## TLS wildcard trên VPS — chỉ chuẩn bị

- Sao chép `traefik.vps.example.toml` ra vùng cấu hình runtime; thay email, DNS provider, domain thật. Dùng DNS-01 cho wildcard. Mặc định mẫu trỏ ACME staging; chỉ đổi production sau khi thử chứng chỉ staging đạt.
- Sinh route với `--base-domain <domain thật> --tls`, tuyệt đối không dùng localhost cho ACME. Cấu hình DNS cho domain gốc và wildcard trỏ VPS.
- Cấp file DNS credential tối thiểu qua secret mount và biến `*_FILE` đúng tài liệu provider; không ghi giá trị vào Compose, source hoặc log. Antigravity cấu hình secret mount trong deployment của họ.
- `TRAEFIK_STATIC_CONFIG` trỏ bản runtime, `TRAEFIK_BIND_HOST`/HTTP/HTTPS port được người vận hành đổi để expose 80/443. Directory ACME chỉ cho UID 65532 ghi, file state quyền 0600; backup như secret và không public.
- Nếu có load balancer phía trước, khai báo đúng `forwardedHeaders.trustedIPs` trong bản static runtime; không bật `insecure` hoặc tin mọi IP. Backend chỉ expose trên network cần thiết.
- Không thay TLS validation bằng insecureSkipVerify; phải cài trust đúng nếu upstream dùng HTTPS.

## Kiểm thử

```powershell
services/ai-service/.venv/Scripts/python.exe -m unittest discover -s deploy/traefik -p test_*.py -v
$env:TRAEFIK_TEST_BINARY = '<đường dẫn traefik.exe đã xác minh>'
services/ai-service/.venv/Scripts/python.exe deploy/traefik/verify_native.py -v
```

Test native dùng Traefik thật và ba HTTP upstream tạm trên loopback, kiểm tra Host/subdomain, prefix API, WebSocket và file-provider reload blue-green. Không dùng container, không chạm DB. Nó không thay thế kiểm thử trình duyệt/IAM/CORS với deployment thật.

Tham chiếu: [HTTP router](https://doc.traefik.io/traefik/reference/routing-configuration/http/routing/rules-and-priority/), [file provider](https://doc.traefik.io/traefik/reference/install-configuration/providers/others/file/), [DNS-01 và ACME](https://doc.traefik.io/traefik/reference/install-configuration/tls/certificate-resolvers/acme/).

## G4: diễn tập với hai Gateway thật trên Windows

Gateway hiện hành giữ HTTP 5001/HTTPS 5000. Bản thứ hai dùng launcher hiện có:

```powershell
./deploy/local-dev/Start-Service.ps1 -Service Gateway -GatewayHttpPort 5013 -GatewayHttpsPort 5012
```

Sinh cấu hình bằng `routing.py init`, trỏ blue đến `http://127.0.0.1:5001`, green đến `http://127.0.0.1:5013`, web đến Web đang chạy. Traefik native chính thức, đã xác minh archive, có file-provider theo dõi thư mục cấu hình này và entrypoint chỉ loopback 8089. Không thay cổng của Gateway hiện hành.

`routing.py switch --gradual` tăng trọng số ứng viên 10%, 50%, 100%, kiểm health trực tiếp và qua proxy; lỗi ở bất kỳ bước nào khôi phục cấu hình trước. Quay lại dùng cùng lệnh với `--target blue`, probe của blue. Các tham số `--file`, `--probe-url`, `--proxy-url`, `--host` phải chỉ đúng runtime/hiệp hội đang kiểm thử.

Bằng chứng G4 local (`.artifacts/codex-g4/bluegreen-native/result.json`): k6 Docker 5 VU/45 giây qua API tenant-site thật, chuyển green rồi rollback blue; 2.099 request, 0 lỗi, P95 10,19 ms. Đây là thử nghiệm duy trì kết nối khi chuyển phiên bản, không thay báo cáo tải nghiệp vụ/AI/thanh toán.

Lượt thử edge Docker 8088 trên máy Windows không nhận thay đổi file bind-mount từ ổ Windows; script đã khôi phục route. Không coi file-watcher của Docker là đã đạt. Bản native 8089 là runtime đã chứng minh chuyển route; deployment Linux/VPS cần diễn tập riêng trước khi áp dụng. Không restart Traefik để giả thành chuyển route không gián đoạn.
