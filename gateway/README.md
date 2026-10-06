# BizConnect Gateway

Gateway là reverse proxy HTTP/REST dùng .NET 8 và Ocelot 24.0.1. Một solution gồm
`src/BizConnect.Gateway` và một project xUnit `tests/BizConnect.Gateway.Tests`.
Không có database, DbContext, migration, EF hay gRPC; không tham chiếu project của service khác.

## Địa chỉ và routing

Local/browser canonical: **https://localhost:5000**, launch profile `https`.
Chứng chỉ ASP.NET Core Development ở user store; chạy `dotnet dev-certs https --trust`
nếu cần. Không lưu certificate/password vào repo, không tắt kiểm tra TLS.
Docker listener HTTP 8080, host mapping `5000:8080`; Docker không cung cấp HTTPS trong phase này.
`GlobalConfiguration.BaseUrl` mô tả URL local, không tự tạo listener; launch profile/Docker quyết định listener.

| Service | Prefix | Local downstream | Docker downstream | Bằng chứng port / HTTPS runtime |
|---|---|---|---|---|
| IAM | `/iam` | `https://localhost:5100` | `http://iam-service:8080` | `services/iam-service/src/BizConnect.IAM.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| Platform & Tenant | `/platform-tenant` | `https://localhost:5101` | `http://platform-tenant-service:8080` | `services/platform-tenant-service/src/BizConnect.PlatformTenant.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| Company & Membership | `/company-membership` | `https://localhost:5102` | `http://company-membership-service:8080` | `services/company-membership-service/src/BizConnect.CompanyMembership.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| Community & Event | `/community-event` | `https://localhost:5103` | `http://community-event-service:8080` | `services/community-event-service/src/BizConnect.CommunityEvent.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| B2B Networking | `/b2b-networking` | `https://localhost:5104` | `http://b2b-networking-service:8080` | `services/b2b-networking-service/src/BizConnect.B2BNetworking.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| Billing & Payment | `/billing-payment` | `https://localhost:5105` | `http://billing-payment-service:8080` | `services/billing-payment-service/src/BizConnect.BillingPayment.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |
| Notification | `/notification` | `https://localhost:5106` | `http://notification-service:8080` | develop Compose port 5106; Program/appsettings + external HTTPS launch đã kiểm chứng |
| Insights & Audit | `/insights-audit` | `https://localhost:5107` | `http://insights-audit-service:8080` | `services/insights-audit-service/src/BizConnect.InsightsAudit.API/Program.cs` + `appsettings*.json` + external --urls; runtime YES |

Docker DNS/mapping được khai báo tại `deploy/docker-compose.yml`; mỗi service Dockerfile
có `ASPNETCORE_HTTP_PORTS=8080`. Các prefix giữ nguyên, template `/{everything}` bỏ prefix
khi proxy; query, method, body được kiểm chứng bằng controlled downstream.
Tất cả local downstream dùng HTTPS trên port develop theo lựa chọn correction của người dùng;
scaffold Notification trong branch này giữ nguyên; HTTPS health/Swagger đã kiểm chứng bằng external launch.
Mapping Notification Compose là `5106:8080` HTTP, khác local HTTPS 5106.

Audit kỹ thuật từng API: `Program.cs` dùng `WebApplication.CreateBuilder(args)`, Swagger trong
Development, không gán listener; `appsettings.json` có `HttpsRedirection.Enabled=false`, không có
Kestrel/Urls/HTTP_PORTS/HTTPS_PORTS; không có `Properties/launchSettings.json` hoặc listener override
trong `appsettings.Development.json`. Redirection không tạo HTTPS listener. HTTPS ở bảng trên là
contract người dùng chọn, đã kiểm chứng **8/8 scaffold** với `--urls https://localhost:<port>`
và certificate Development trusted: direct health/Swagger UI/JSON và Gateway proxy health đều 200.
Không chỉnh downstream source. Cột README chỉ chứng minh port; technical evidence là
`services/<service>-service/src/BizConnect.<Project>.API/Program.cs`, `appsettings*.json`
và runtime arguments/results trong `.artifacts/gateway-https-alignment/https-runtime.json`.

**Branch mismatch / HISTORY:** branch Notification riêng ở commit `9e8dd33` cấu hình HTTPS 5800.
Quyết định Phase 0–1 trước đã lấy port đó; develop không có convention 5800.
Correction chọn HTTPS 5106 cho Gateway theo develop; branch riêng chưa được sửa/import ở đây.

AI: **CASE B — scaffold thư mục rỗng** (`README.md`, `app/.gitkeep`, `tests/.gitkeep`).
**AI LOCAL PORT: NOT DEFINED**. Không có application, Docker service hoặc Gateway route;
route BLOCKED đến khi có downstream được xác định. `ai_db` được dự trù không phải bằng chứng có app.

## Security và vận hành

- `/notification/api/internal` và các path con trả **404** trước Ocelot, mọi HTTP method;
  xử lý case, encoded separators và dot segments. Public/admin Notification vẫn proxy được.
- Đây là bảo vệ namespace Notification đã biết; không tuyên bố chặn mọi internal API tương lai.
  Internal service-to-service API chỉ được public proxy khi có phê duyệt rõ ràng.
- `Authorization: Bearer <accessToken>` và `X-Correlation-ID` được Ocelot chuyển nguyên giá trị;
  tests chỉ dùng `gateway-test-token`. Gateway không decode JWT, không tự xác thực, không log header/body.
  Downstream vẫn có trách nhiệm xác thực/phân quyền; forwarding không chứng minh business authorization.
- CORS dùng `Cors:AllowedOrigins`, mặc định `[]`: không approve origin nào. **FRONTEND DEVELOPMENT
  ORIGIN: NOT DEFINED IN CURRENT REPOSITORY**; không có frontend package/dev-server config.
  Development và Production đều cấp origin thật từ configuration ngoài trước khi khởi động.
- Origin phải là HTTP(S) authority chính xác, không wildcard, dấu `/` cuối, path, query, fragment
  hoặc user-info. Cấu hình không hợp lệ bị từ chối khi startup. Không hard-code domain production.
- CORS methods: GET/POST/PUT/PATCH/DELETE/OPTIONS; headers: Authorization, Content-Type,
  Accept, X-Correlation-ID. Credentials disabled vì contract hiện dùng Bearer, không có bằng chứng
  cần cross-origin cookie auth. Không expose response headers nhạy cảm.
- Preflight bình thường được trả 204 tại Gateway, không gọi downstream; origin không được phép
  không nhận ACAO. Actual request vẫn có thể proxy từ non-browser: CORS không phải authorization.
  Response CORS từ downstream bị loại trước khi Gateway ghi policy riêng.
- Correlation chỉ pass-through: có thì giữ nguyên, không có thì không tự tạo.
- Public requests loại hai header credential đã xác minh từ contract Notification riêng:
  `X-IAM-Delivery-KeyId`, `X-IAM-Delivery-Credential`. Không synthesize service credentials.
  Không tìm thấy semantics trusted X-Role/User/Account/Tenant/Company/Permissions trong base,
  nên không tạo hoặc suy diễn identity headers.
- Chưa có trusted upstream proxy: loại `Forwarded`, `X-Forwarded-For/Proto/Host`, không cấu hình
  trust-all hoặc invent proxy IP. Ordinary headers vẫn đi qua, không log Authorization/Cookie/body.
- Request/response loại hop-by-hop headers và headers được `Connection` chỉ định: controlled test
  đã phát hiện Ocelot chuyển Keep-Alive/Connection-nominated headers. Framework tự quản lý framing.
- Default log category `Ocelot=None`: runtime audit thấy Ocelot Information ghi full downstream URI/query.
  Không bật lại protocol/URI/header/body logs trên security traffic; query có thể mang action token.
  Không có custom request logging; ASP.NET Core log level vẫn Warning, exception handler vẫn hoạt động.
- Ordering: exception handler → routing → internal guard → CORS → header sanitation → health → rate limiter (nếu bật, public prefixes) → Ocelot.
  Internal guard phải trước CORS để OPTIONS không bypass. Internal variants vẫn 404/0 downstream sends.
- Rate limiting cấu hình opt-in, mặc định tắt; timeout opt-in không có business default. Không retry/circuit breaker/Swagger aggregation; policy của downstream vẫn do service.
- `/health` báo process liveness, trả 200 ngay cả khi downstream không chạy. Không aggregate readiness.
- Gateway không có Swagger UI/aggregation. Unknown prefix trả 404; downstream không kết nối được trả 502.

## Chạy và kiểm chứng

Từ repo root:

```powershell
dotnet dev-certs https --trust
dotnet restore gateway/BizConnect.Gateway.sln
dotnet build gateway/BizConnect.Gateway.sln --no-restore
dotnet test gateway/BizConnect.Gateway.sln --no-build
dotnet run --project gateway/src/BizConnect.Gateway --launch-profile https
Invoke-RestMethod https://localhost:5000/health
```

Kết quả fresh final audit Phase 0–3: **19 passed / 0 failed / 0 skipped**, 5 Unit + 14 Integration/System;
build **0 errors / 0 warnings**. Controlled Production: rate429, timeout503/body rỗng,
downstream400/401/403/404/422/500/503/504 giữ status/content-type/body, POST đúng1 attempt,
caller cancellation tới downstream. Không phải xác nhận production deployment/business API.
HTTPS profile thật5000 + trusted TLS target PASS; bật rate với số test-only cũng429/Retry-After.
Docker image mới + container riêng PASS (health200/internal+unknown404, user app); đã cleanup.
HTTPS final probe còn verify unknown/internal404, unavailable502/body0, timeout503/body0,
explicit504/body, slowPOST1attempt và downstream abort. Suite timeout1s; HTTPS helper5s cho cold TLS;
cả hai là TEST-ONLY, không thay production config. Không thay production/test source khi final audit.
Final evidence ignored: `.artifacts/gateway-finalization/`.
Probe 8 scaffold HTTPS là **HISTORY**, không rerun8services trong final audit.
Không import/xác minh feature implementations ở branch riêng.

Cấp origin đã được operator xác nhận trước khi chạy (không lưu giá trị thật vào docs):

```powershell
# FRONTEND_ORIGIN phải là exact origin thật được cung cấp ngoài repo.
$env:Cors__AllowedOrigins__0 = $env:FRONTEND_ORIGIN
dotnet run --project gateway/src/BizConnect.Gateway --launch-profile https
```

Nếu chưa xác định origin, bỏ override và giữ default `[]`. Policy được đọc khi startup, đổi origin
cần restart. Domain `browser.example` chỉ là controlled test input, không phải origin FE được phê duyệt.

Tài liệu canonical:
[route guide](docs/GATEWAY-ROUTE-TEST-GUIDE.md), [runbook](docs/GATEWAY-RUNBOOK.md),
[FE guide](docs/GATEWAY-FE-INTEGRATION.md), [test source](docs/testing/GATEWAY-TEST-REPORT-SOURCE.md).

Tham khảo contract routing: [Ocelot 24.0 Routing](https://ocelot.readthedocs.io/en/24.0/features/routing.html).

Tham khảo CORS: [ASP.NET Core 8](https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-8.0).

## Phase 3: rate limit, timeout và retry

Prompt finalization là authoritative product policy; không giả định SRS/BA ngoài repo.
Repo/prompt chưa định nghĩa numeric production policy:

| Policy | Current status |
|---|---|
| GATEWAY RATE-LIMIT BUSINESS THRESHOLD | **NOT DEFINED** |
| Rate limit implementation | **CONFIGURATION-ONLY**, native .NET8, default `Enabled=false` |
| GATEWAY DOWNSTREAM TIMEOUT BUSINESS VALUE | **NOT DEFINED** |
| Timeout implementation | Config-driven opt-in, default không override transport Ocelot |
| Gateway automatic retry (GET/mutation) | **NOT IMPLEMENTED** |
| CIRCUIT BREAKER | **NOT IMPLEMENTED — THRESHOLDS NOT DEFINED** |

Khi bật rate, bắt buộc `RateLimiting:PermitLimit` và `RateLimiting:WindowSeconds` positive,
timer trong range .NET. Không có numeric fallback. Một fixed-window bucket chung mỗi process,
queue0, chỉ8public prefixes; không decode JWT, không dùng X-Role/User/Forwarded-For làm key.
Đây không phải per-user/distributed quota; restart reset, nhiều instance có bucket riêng.
Internal404, preflight và health chạy trước limiter. Hết quota:429 và Retry-After lấy từ lease,
làm tròn lên số giây. CORS không thay đổi, hiện không expose Retry-After cho cross-origin JS.

Khi bật `DownstreamTimeout:Enabled`, bắt buộc `DownstreamTimeout:Seconds` positive trong timer range.
Dùng public `MessageInvokerPool.RequestTimeoutSeconds` của Ocelot24.0.1 trước first send,
không thêm middleware/retry/QoS. Mặc định không override: dependency vẫn dùng **90s**,
đây là existing library fallback, **không phải business value đã phê duyệt** và không phải unlimited.
Scope: transport send tới response headers, không cam kết deadline toàn bộ streamed response body.
Timeout Gateway được test là503/body rỗng; explicit downstream504 được giữ nguyên.
Caller cancellation truyền RequestAborted; test thấy canceled task và downstream abort,
không tuyên bố client nhận wire499.

**TEST-ONLY**: PermitLimit2/WindowSeconds60, timeout1s; chỉ suite/helper kiểm thử,
không phải cấu hình production/default. Xem [runbook](docs/GATEWAY-RUNBOOK.md) về config keys.

Payment/mutation timeout hoặc502 không chứng minh downstream đã thất bại: mutation có thể đã hoàn tất
nhưng mất response. Gateway không claim exactly-once, không replay POST/PUT/PATCH/DELETE,
không retry GET, không durable body buffering. FE dùng service contract để reconcile trạng thái.

Nguồn kỹ thuật: [native .NET8 rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-8.0),
[Ocelot source đúng package commit](https://github.com/ThreeMammals/Ocelot/blob/6d4cc632ec141c37db6d47a7da3a2d9585885c8b/src/Ocelot/Requester/MessageInvokerPool.cs).
