# Gateway Runbook

| Working value | Giá trị |
|---|---|
| GATEWAY_BASE | `https://localhost:5000` |
| FRONTEND_ORIGIN | NOT DEFINED IN CURRENT REPOSITORY; operator cấp exact origin ngoài repo |
| TEST_BEARER | `gateway-test-token`, fake, không phải real JWT |
| CORRELATION_ID | `controlled-correlation` |
| CONTROLLED_DOWNSTREAM | Loopback ephemeral do suite tạo, không phải port service |

1. Repo root: `git branch --show-current` phải là `feature/implementation_Gateway`.
   Không import branch hoặc sửa service source. Publication thực hiện theo task finalization riêng:
   chỉ stage intentional Gateway/shared files sau checks, một commit và normal upstream push; không merge/PR.
2. `dotnet dev-certs https --check --trust`; nếu thiếu trust, dùng `dotnet dev-certs https --trust`.
   Không export private certificate/password, không bypass TLS.
3. Chạy fresh verification:

   ```powershell
   dotnet restore gateway/BizConnect.Gateway.sln
   dotnet build gateway/BizConnect.Gateway.sln --no-restore
   dotnet test gateway/BizConnect.Gateway.sln --no-build
   ```

4. CORS default `Cors:AllowedOrigins=[]`. Nếu có `FRONTEND_ORIGIN` thật từ operator, đặt
   `$env:Cors__AllowedOrigins__0 = $env:FRONTEND_ORIGIN` trước startup; nhiều origin dùng index 1, 2...
   Nếu chưa xác định origin, không đặt override. Origin chỉ HTTP(S) authority, không wildcard,
   trailing slash/path/query/fragment/user-info. Invalid configuration fail startup; restart khi đổi.
   Credentials disabled, Bearer flow, không expose sensitive response headers.
5. Port 5000 phải trống; không tắt process khác. Start
   `dotnet run --project gateway/src/BizConnect.Gateway --launch-profile https`.
   `Invoke-RestMethod https://localhost:5000/health` phải 200 `Healthy` bằng trusted TLS.
6. Đối chiếu [README](../README.md): local downstream HTTPS 5100–5107, Notification 5106.
   Scaffold không có fixed HTTPS profile: cấp external listener, ví dụ:

   ```powershell
   dotnet run --project services/notification-service/src/BizConnect.Notification.API --no-launch-profile -- --environment Development --urls https://localhost:5106
   ```

7. Chạy suite controlled: 5 Unit + 14 Integration/System, không cần real frontend/Internet/services.
   CORS fake origin là test data, không phải origin thật của Development. Test server overrides chỉ
   nằm trong test host, không sửa production routes.
8. Theo [route guide](GATEWAY-ROUTE-TEST-GUIDE.md), kiểm tra allowed/disallowed preflight 204,
   ACAO exact/no approval, credentials absent, zero downstream; internal OPTIONS 404 trước CORS.
   Actual disallowed request vẫn proxy nhưng browser không đọc được response: CORS không phải auth.
9. Controlled workflows kiểm tra 8 prefixes, Bearer/correlation, query/GET/POST/JSON và 422/body.
   Hai IAM delivery credentials, untrusted forwarded claims và hop-by-hop headers bị loại.
   Downstream CORS không được override Gateway policy. Không tự tạo correlation hoặc identity.
10. Unknown 404 trong Testing; target stopped502/health200 được kiểm tra cả Testing và Production.
    `Production_UnavailableDownstream_Returns502WithoutSensitiveDetails` xác nhận Production environment,
    HTTP502 và observed body0 ký tự, không lộ host/stack/credential; test riêng kiểm tra Production422.
    Các controlled workflows không chứng minh production deployment readiness.
11. Docker: `docker compose -f deploy/docker-compose.yml config --quiet`, build
    `docker build -f gateway/src/BizConnect.Gateway/Dockerfile -t bizconnect-gateway .`.
    Smoke Gateway riêng theo Compose route overrides: HTTP listener 8080, host 5000, 8 DNS targets HTTP8080.
    Không gọi localhost host ports từ container; không cần start toàn stack.
12. Cleanup chỉ process/container kiểm tra do mình tạo. Scan logs/secret/ports, kiểm tra Git status/diff/index.

Fresh final audit runtime PASS: actual HTTPS profile health/proxy/CORS qua controlled TLS target; Docker build
và isolated container smoke health200/internal+unknown404/user app. Không log Bearer/body/full headers.
Runtime helper/artifacts ignored, không phải dependency của automated suite.
Default `Logging:LogLevel:Ocelot=None` vì runtime audit chứng minh dependency ghi full URI/query.
Không override bật raw Ocelot/request/protocol logging trên security traffic; không log headers/body/token.
**HISTORY:** correction trước đã verify 8 scaffold Swagger/health qua HTTPS; không rerun 8 services Phase 2.
**Branch mismatch:** Notification branch riêng vẫn HTTPS 5800, current Gateway dùng HTTPS 5106.

Chưa có trusted upstream proxy/IP contract, real frontend origin, production ingress architecture.
Auth thuộc downstream; không thêm X-Role/service credential bypass. AI port/container/route undefined.
Gateway không DB/EF/gRPC/Swagger aggregation/retry/circuit breaker.

## Cấu hình Phase 3

| Environment key | Giá trị / validation |
|---|---|
| `RateLimiting__Enabled` | Default false |
| `RateLimiting__PermitLimit` | Positive integer bắt buộc khi enabled; không fallback |
| `RateLimiting__WindowSeconds` | Positive .NET-supported timer duration bắt buộc khi enabled |
| `DownstreamTimeout__Enabled` | Default false: không override timeout có sẵn của Ocelot |
| `DownstreamTimeout__Seconds` | Positive .NET-supported timer duration bắt buộc khi enabled |

Configured invalid values cũng bị từ chối khi disabled; missing enabled config fail startup.
Config đọc sau tất cả host providers, validate startup; thay đổi cần restart.
**Production rate threshold / downstream timeout business value: NOT DEFINED.**
Chỉ bật sau khi operator có numeric policy được phê duyệt; không copy test values sang production.
Mặc định không override giữ existing Ocelot fallback90s, không phải approved business policy.
Timeout scope transport-to-headers, không toàn bộ streamed body.

Suite controlled dùng **TEST-ONLY** PermitLimit2, WindowSeconds60, timeout1s:

- Rateoff: request thứ3 vẫn200; Rateon: hai request200 rồi429, Retry-After1..60s.
- Preflight204 local, health200/unknown404/internal404 không consume bucket.
- Bucket chung mỗi process, queue0; spoof identity headers không mở quota mới.
- CORS429 vẫn exact origin/no credentials; Retry-After chưa expose cho cross-origin JS.
- Fast200, slow POST timeout503/body0, đúng1 downstream attempt và abort; explicit downstream504/body giữ nguyên.
- Caller cancellation dùng gate/RequestAborted; canceled task và downstream abort, không claim wire499.
- Downstream400/401/403/404/422/500/503/504 giữ status/content-type/body, POST1attempt.
- Gateway không retry GET/mutation/circuit breaker; không buffer body để retry.

Runtime fresh: trusted HTTPS default + rate opt-in test-only; Docker image/container mới
chỉ Gateway HTTP8080/host5000/DNS overrides, không start8service/DB.
Final artifacts `.artifacts/gateway-finalization/`; owned helpers/process/container đã cleanup.
Health độc lập khi quota hết hoặc transport lỗi; không dùng nó làm readiness toàn stack.
Payment/mutation timeout không chứng minh rollback; reconcile theo service, không tự replay.

Final HTTPS failure probe dùng timeout **TEST-ONLY5s** cho cold trusted TLS (suite vẫn1s),
verify fast200, unknown/internal404, slowPOST503/body0/1attempt/abort, explicit504, stopped target502,
health200. Không change production config hoặc disable certificate validation.
