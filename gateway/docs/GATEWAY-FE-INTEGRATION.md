# Gateway FE Integration

FE gọi **https://localhost:5000** theo prefix, không gọi individual service ports hoặc Docker DNS.

| Service | URL family |
|---|---|
| IAM | `/iam/api/...` |
| Platform & Tenant | `/platform-tenant/api/...` |
| Company & Membership | `/company-membership/api/...` |
| Community & Event | `/community-event/api/...` |
| B2B Networking | `/b2b-networking/api/...` |
| Billing & Payment | `/billing-payment/api/...` |
| Notification | `/notification/api/...` |
| Insights & Audit | `/insights-audit/api/...` |

Chọn endpoint theo service contract; prefix không chứng minh business controller đã implemented.
Gateway không có Swagger aggregation; AI app/port/route NOT DEFINED, không invent FE URL.

## Origin và headers

**FRONTEND DEVELOPMENT ORIGIN: NOT DEFINED IN CURRENT REPOSITORY.** Backend default
`Cors:AllowedOrigins=[]` không approve origin nào. Operator cung cấp exact FE origin qua environment
`Cors__AllowedOrigins__0` trước startup cho Development/Production; không hard-code guessed origin.
Origin chỉ HTTP(S) authority, không slash cuối/path/query/fragment/user-info/wildcard. Restart khi đổi.

- Gửi `Authorization: Bearer <accessToken>` theo IAM flow; Gateway pass-through, không decode JWT/assign role.
- `X-Correlation-ID` optional: có thì giữ nguyên; thiếu thì Gateway không tự tạo.
- CORS methods GET/POST/PUT/PATCH/DELETE/OPTIONS; allowed headers Authorization, Content-Type,
  Accept, X-Correlation-ID. Custom browser headers khác chưa được approve.
- Credentials disabled; dùng `credentials: 'omit'`, không `include` hoặc cross-origin cookie auth.
  Không expose sensitive response headers; đừng phụ thuộc đọc correlation response header qua CORS.
- Preflight trả tại Gateway, không cần downstream auth. Allowed origin có ACAO exact, disallowed không có.
  Downstream không thể nới CORS policy bằng wildcard/credentials headers.
- CORS không phải authentication: non-browser/disallowed actual request vẫn có thể proxy;
  downstream phải validate token và permissions. Không log token ở FE/server.

`/notification/api/internal` và path con luôn 404, kể cả OPTIONS/path variants; không thuộc FE API.
Không gửi `X-IAM-Delivery-KeyId`/`X-IAM-Delivery-Credential` hoặc giả Forwarded/X-Forwarded metadata;
Gateway loại các header đó. Không tạo X-Role/User/Account/Tenant/Company/Permissions để thay Bearer.
Service-to-service email delivery dùng trusted đường riêng, không qua public Gateway.

| Tình huống | FE xử lý |
|---|---|
| Browser CORS error | Kiểm tra exact configured origin/method/headers; không suy ra token invalid |
| Downstream 401/403 | Theo IAM/service auth policy, không dùng role header bypass |
| Unknown/internal 404 | Kiểm tra URL, không cố gọi internal endpoint |
| Downstream unavailable 502 | Báo service unavailable, không suy ra sai mật khẩu |
| Downstream business status/body | Gateway giữ nguyên; FE dùng contract/error codes của service |
| Health200 | Chỉ Gateway alive, không khẳng định mọi service healthy |

Local backend contract HTTPS5100–5107, Notification5106; scaffold listener cấp ngoài bằng --urls/cert.
Docker Gateway host HTTP5000/private DNS HTTP8080, không phải local HTTPS browser profile.
**HISTORY/branch mismatch:** Notification feature branch riêng HTTPS5800 chưa align/import, không phải current route.
Downstream business limits vẫn thuộc service; Gateway không có tracing framework.

## Rate limit và lỗi transport

| Kết quả | Ý nghĩa / FE xử lý |
|---|---|
| 429 | Chỉ khi rate được bật bằng approved config; dừng burst, không tự replay mutation |
| Retry-After | Header giây được tính từ limiter; current CORS không expose header này cho cross-origin JS |
| 502 | Proxy không kết nối được downstream; không suy ra mutation chưa xảy ra |
| 503 | Có thể là timeout transport Gateway hoặc downstream503; không suy ra business outcome chỉ từ status |
| 504 | Explicit downstream504 giữ nguyên; Gateway timeout đang được kiểm chứng là503 |
| 400/401/403/404/422/500/503 | Downstream status/content-type/body được giữ; đọc contract của service |
| Caller cancel | Request bị hủy tới downstream; không đảm bảo rollback và không claim wire499 |
| Health200 | Gateway process sống; không chứng minh downstream/payment thành công |

**GATEWAY RATE-LIMIT BUSINESS THRESHOLD: NOT DEFINED.**
**GATEWAY DOWNSTREAM TIMEOUT BUSINESS VALUE: NOT DEFINED.**
Rate mặc định tắt, timeout mặc định không override existing Ocelot fallback90s.
Rate là shared process-local bucket, không per-user hoặc distributed; không tạo identity từ headers.
Không retry GET/mutation, không circuit breaker (thresholds chưa defined).
Không thay đổi Bearer/correlation/internal boundary/CORS trong final audit.

Timeout/connection failure có thể xảy ra sau khi subscription payment, membership fee,
event fee hoặc mutation khác đã hoàn tất. FE không tự gửi lại POST/PUT/PATCH/DELETE.
Reconcile theo authoritative service workflow/idempotency contract nếu service cung cấp;
không invent endpoint hay coi Gateway là exactly-once/payment authority.

Final audit giữ nguyên CORS exposure: FE không cần và không được giả định JS đọc được Retry-After.
Controlled tests/runtime pass chỉ chứng minh Gateway policy; full-stack auth/payment chưa được xác minh.
