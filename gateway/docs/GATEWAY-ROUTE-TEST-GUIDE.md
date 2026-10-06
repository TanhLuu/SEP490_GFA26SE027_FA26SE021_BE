# Gateway Route Test Guide

Base local **https://localhost:5000**; không có Swagger Gateway. Downstream thật phải chạy đúng
HTTPS 5100–5107. Các business paths dưới đây là contract probe, không khẳng định scaffold đã có controller.

| Kiểm tra | Request / setup | Kỳ vọng |
|---|---|---|
| Liveness | GET `/health` | 200 `Healthy`, không phụ thuộc downstream |
| Các family | GET `/{prefix}/health` | Downstream nhận `/health` |
| Public Notification | GET `/notification/api/admin/email-configuration` | Proxy `/api/admin/email-configuration`; admin auth do service |
| IAM | POST `/iam/api/auth/login` | Proxy `/api/auth/login`; auth do IAM |
| Bearer/correlation | Fake Bearer + X-Correlation-ID tới controlled target | Giữ nguyên; thiếu correlation không tự tạo |
| CORS allowed | OPTIONS + exact configured Origin + requested method/headers | 204, ACAO đúng origin, không credentials; 0 downstream |
| CORS disallowed/default empty | OPTIONS với origin ngoài allowlist | 204, không ACAO, 0 downstream |
| Actual cross-origin | GET với allowed/disallowed Origin | Allowed có ACAO; disallowed không ACAO, vẫn proxy; CORS không phải auth |
| Response CORS | Controlled target trả wildcard/credentials/expose Authorization | Không thể nới Gateway policy |
| Internal | GET/POST/OPTIONS `/notification/api/internal` hoặc path con | 404, không ACAO, 0 downstream |
| Internal variants | Trailing/deeper/query/case/duplicate slash/dot/encoded separator | 404; public route sau đó vẫn proxy |
| Internal credential/proxy claims | Hai X-IAM-Delivery headers, Forwarded, X-Forwarded-For/Proto/Host | Không tới downstream |
| Ordinary headers | Authorization, Content-Type, Accept, X-Correlation-ID, harmless X-Probe | Giữ nguyên; không tạo identity header |
| Hop-by-hop | Connection/Keep-Alive và Connection-nominated header | Không copy qua request/response |
| Query | Controlled GET `/notification/api/test-only?page=2&size=20` | `/api/test-only`, query giữ nguyên |
| Method/body | Controlled POST cùng path, harmless JSON | POST/JSON body giữ nguyên |
| Response | Controlled 400/401/403/404/422/500/503/504, JSON body | Status/content-type/body giữ nguyên trong Production; POST1attempt |
| Unknown | GET `/unknown-route` | 404 |
| Unavailable | Dừng controlled target, GET `/notification/health`; Testing và Production workflows | 502; Production observed body0 ký tự, không host/stack/credential; Gateway health vẫn 200 |

Prefix: `/iam`, `/platform-tenant`, `/company-membership`, `/community-event`, `/b2b-networking`,
`/billing-payment`, `/notification`, `/insights-audit`. AI port/route NOT DEFINED.

## Manual probes

Đặt `FRONTEND_ORIGIN` ngoài repo bằng origin thật đã xác nhận, cấu hình `Cors__AllowedOrigins__0`
trước khi start Gateway. Chưa có origin thật trong repo: default `[]` không approve browser origin.
`CONTROLLED_DOWNSTREAM` chỉ là test server; `/api/test-only` không phải business API Notification.

```powershell
$GATEWAY_BASE = 'https://localhost:5000'
$FRONTEND_ORIGIN = $env:FRONTEND_ORIGIN
$TEST_BEARER = 'gateway-test-token'
$CORRELATION_ID = 'controlled-correlation'
# Allowed preflight, chạy sau khi cung cấp FRONTEND_ORIGIN và cấu hình Gateway.
curl.exe -i -X OPTIONS "$GATEWAY_BASE/notification/api/admin/email-configuration" -H "Origin: $FRONTEND_ORIGIN" -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: authorization,content-type,x-correlation-id'
# .invalid là fake negative input, không phải origin được approve.
curl.exe -i -X OPTIONS "$GATEWAY_BASE/notification/health" -H 'Origin: https://unapproved.invalid' -H 'Access-Control-Request-Method: GET'
curl.exe -i -X OPTIONS "$GATEWAY_BASE/notification/api/internal/email-deliveries" -H "Origin: $FRONTEND_ORIGIN" -H 'Access-Control-Request-Method: POST'
curl.exe -i "$GATEWAY_BASE/notification/health" -H "Authorization: Bearer $TEST_BEARER" -H "X-Correlation-ID: $CORRELATION_ID"
# Chỉ probe các path này khi Notification route trỏ tới controlled test target.
curl.exe -i "$GATEWAY_BASE/notification/api/test-only?page=2&size=20"
curl.exe -i -X POST "$GATEWAY_BASE/notification/api/test-only?page=2&size=20" -H 'Content-Type: application/json' --data-raw '{"probe":"harmless"}'
curl.exe -i "$GATEWAY_BASE/unknown-route"
dotnet test gateway/BizConnect.Gateway.sln --no-build --filter FullyQualifiedName~ProxyWorkflowTests
```

Để kiểm tra query/POST/body/422 và receipt headers, dùng suite ở lệnh cuối: test support tự tạo
controlled loopback target, chỉ inspect fake headers/body trong memory, không log/persist.
Manual health vào scaffold không chứng minh forwarding Bearer; fake token không đăng nhập nghiệp vụ.
Không dùng TLS bypass. Automated suite không cần frontend hoặc 8 service đang chạy.

Local downstream đều HTTPS 5100–5107; scaffold cần external `--urls`/trusted certificate.
Docker HTTP service DNS 8080, Gateway host HTTP 5000; xem [README](../README.md).
**HISTORY/branch mismatch:** Notification branch riêng HTTPS 5800 chưa import; current route vẫn HTTPS 5106.

## Phase 3 controlled cases

Production threshold/timeout business values **NOT DEFINED**. Defaults không có số:
RateLimiting.Enabled=false; DownstreamTimeout.Enabled=false (không override Ocelot fallback90s).
Không dùng các con số test dưới đây như production policy.

| Kiểm tra | Setup test-only | Kết quả |
|---|---|---|
| Config validation | Enabled thiếu/zero/negative/out-of-range numeric values | Fail startup, không tự lấy số fallback |
| Rate disabled | Default, gửi3public requests | 200x3, không Retry-After |
| Rate enabled | PermitLimit2/WindowSeconds60, public requests | 200x2 rồi429, Retry-After giây từ lease |
| Scope/order | Preflight, health, unknown và internal trước/sau quota | 204local/200/404/404; không proxy internal, không dùng quota |
| Partition | Thay fake X-User-Id/X-Role/X-Forwarded-For | Vẫn shared bucket, không trust identity |
| CORS429 | Allowed/disallowed Origin | ACAO exact/absent, no credentials; hiện Retry-After không expose cho cross-origin JS |
| Fast/slow | Timeout1s; controlled fast hoặc slow POST | Fast200, slow503/body rỗng, downstream POST đúng1 và abort |
| Downstream504 | Controlled explicit504 | Status/content-type/body giữ nguyên, khác native timeout503 |
| Caller cancel | Gated controlled POST; cancel client sau receipt | Canceled task, downstream RequestAborted; POST1, không claim wire499 |
| Retry safety | Controlled failed/delayed POST harmless JSON | Không replay; không có retry GET/PUT/PATCH/DELETE |
| Health regression | Target chết, quota hết, timeout/cancel | Health200 độc lập |

Fresh final audit suite tổng **19/19**, 5Unit +14Integration/System. Không cần Internet/real services.
Thử HTTPS5000 thật với trusted TLS và controlled downstream cũng PASS; rate429/Retry-After đã quan sát.
Docker smoke mới PASS health200/internal+unknown404, DNS HTTP8080, user app; không full-stack claim.
Payment/mutation failure/timeout không chứng minh chưa thực hiện: không auto resend hoặc exactly-once claim.

Final HTTPS probe: default/header/CORS, unknown/internal404, unavailable502/body0,
rate429/Retry-After và slowPOST timeout503/body0/1attempt/abort, explicit downstream504 đều PASS.
Suite dùng TEST-ONLY1s; TLS helper dùng TEST-ONLY5s để tránh cold-handshake startup deadline.
Không TLS bypass; artifacts local ignored tại `.artifacts/gateway-finalization/`.
