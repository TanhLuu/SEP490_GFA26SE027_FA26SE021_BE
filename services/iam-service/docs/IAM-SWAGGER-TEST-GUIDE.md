# IAM Swagger — checklist toàn bộ 61 API

Swagger: **https://localhost:5100/swagger/index.html**. Chạy profile **BizConnect.IAM.API / Development**. Mỗi API: **Try it out → nhập body/query → Execute → so HTTP status và response**. Đây là checklist để thực hiện, không phải báo cáo đã chạy các ca dưới đây.

## Login ngay

1. `POST /api/auth/login`:
   ```json
   { "email": "tienanhhaha@gmail.com", "password": "Admin@123" }
   ```
   Credential này chỉ cho Development/demo; đã đổi password thì dùng password mới.
2. Nếu `MFA_ENROLLMENT_REQUIRED`: gọi `/api/auth/mfa/enroll/totp/setup` với `{"challengeToken":"<mfaChallengeToken>"}`. Thêm `manualKey` vào Authenticator, chọn **Time based**.
3. Gọi `/api/auth/mfa/enroll/totp/confirm` với `{"challengeToken":"<mfaChallengeToken>","factorId":"<UUID từ setup>","code":"<OTP 6 số>"}` → lấy `tokens.accessToken`, lưu recovery codes riêng.
4. Nếu login trả `MFA_REQUIRED`: gọi `/api/auth/mfa/verify` với `{"challengeToken":"<mfaChallengeToken>","code":"<OTP mới>"}` → lấy `accessToken` ngoài cùng.
5. **Authorize → dán accessToken thuần, không thêm Bearer → Close**. Gọi `GET /api/accounts/me` và `GET /api/admin/accounts` → `200`.

OTP lấy trong Authenticator, không gửi email. Challenge hết hạn sau 5 phút; OTP đã dùng phải chờ mã mới. Tài khoản chung đã enroll cần Authenticator của người đã thiết lập.

## Chuẩn bị và ký hiệu

- Có admin đã MFA, hai account test A/B ACTIVE + verified; thêm account pending, tài khoản không quyền và role CUSTOM để test lỗi. Dùng account test cho đổi password, khóa, revoke, deactivate.
- `ID`: UUID lấy từ response; `V`: version mới nhất từ GET; `C`: UUID company test; `T`: UUID tenant test; `R`: roleId CUSTOM; `A`: accountId test. Thay ký hiệu bằng giá trị thật; `V` là số, UUID là chuỗi JSON.
- `P`: password test hợp lệ, ví dụ `TestPass123!`; `P2`: password khác, ví dụ `NewTestPass456!`. Không gửi nguyên chữ `P`/`P2`.
- `Q`: query `scopeType=TENANT&scopeId=T`; admin PLATFORM dùng `scopeType=PLATFORM` và bỏ trống scopeId. Scope TENANT/UNIT dùng ID tương ứng; scope COMPANY/TENANT khác nhau để thử cách ly quyền.
- `L`: phân trang `page=1&pageSize=20`; `B`: body `{"version":V}`; `D`: body `{"version":V,"reason":"Swagger test"}`.
- Public: health/system, register/verify/resend/forgot/reset/login/refresh, `/api/auth/mfa/*`, invitation inspect/accept-register. Các API còn lại cần Authorize.
- Email verification/reset/invitation token chỉ lấy qua delivery adapter hoặc capturing sender của automated tests. **Local chưa có email provider**: các ca cần token thật ghi `BLOCKED: delivery`, không tự lấy hash làm token. UNIT→TENANT cần relationship adapter; role SYSTEM cấp qua trusted flow, không có Swagger grant SYSTEM.

## Ca chung — áp dụng cho mọi API phù hợp

| Kiểm tra | Cách thử → mong đợi |
| --- | --- |
| Bearer | API bảo vệ: bỏ token, token giả/hết hạn, MFA challenge, refresh token thay accessToken → `401`. Revoke session/device, đổi password/stamp hoặc disable account rồi dùng JWT cũ → `401`. |
| Quyền/scope | Dùng account thiếu quyền → `403`; resource ngoài quyền đọc thường `404`. Thử ID cùng scope/khác scope/không tồn tại. Riêng me/permissions không có quyền có thể trả `200` với danh sách rỗng. |
| JSON/query | JSON hỏng, sai kiểu, trường không có trong DTO, thiếu query bắt buộc → `400`; path UUID sai định dạng → `404`. Body JSON dùng `Content-Type: application/json`; Content-Type không hỗ trợ → `415`; vượt request limit16KiB ở controller có body → `413`. |
| Giá trị biên | Mỗi field có giới hạn: thử rỗng/null/đúng giới hạn/vượt 1. Password mới 10–128, đủ hoa/thường/số/ký tự đặc biệt; email ≤320; displayName/name 1–150; phone ≤30; description ≤2000; reason ≤500, không ký tự điều khiển. Login kiểm password hiện có, không áp lại minimum tạo password. |
| Phân trang/filter | `page=1/100000`, `pageSize=1/100` hợp lệ; `page=0/100001`, `pageSize=0/101` → `400`. Filter hợp lệ nhưng không khớp → `200`, rỗng; enum không hợp lệ → `400`. |
| Version | API nhận version: bỏ/null/âm → `400 VERSION_REQUIRED`; version cũ → `409 CONCURRENCY_CONFLICT`; GET lại rồi dùng version mới. |
| Scope | PLATFORM không có scopeId; TENANT/COMPANY/UNIT cần UUID khác rỗng. Sai tổ hợp → `400`. Scope đúng định dạng nhưng không có quyền → `403`/resource `404`. |
| Rate limit | Gọi vượt cấu hình trên register/verify/resend/forgot/reset, login, refresh, MFA, invitation inspect/accept/register → `429`; chờ hết window rồi thử lại. |
| Nội dung response | Thành công/lỗi không lộ password/hash/raw email token/stack trace. Login/MFA chỉ trả token/seed/recovery codes đúng bước; không copy secrets vào log test. Lỗi dùng code/correlationId để đối chiếu. |

## 1. Health / system (4)

| # | API | Gọi | Kiểm tra |
| --- | --- | --- | --- |
| 01 | GET `/api/system/info` | Không body | `200`, thông tin IAM; không cần token. Không dùng kết quả này để kết luận DB sẵn sàng. |
| 02 | GET `/health` | Không body | API đang chạy → `200`; DB lỗi vẫn là liveness. |
| 03 | GET `/health/live` | Không body | `200`; không phụ thuộc DB readiness. |
| 04 | GET `/health/ready` | Không body | DB/schema đúng → `200`; DB không kết nối hoặc thiếu schema/migration → `503`. Dùng môi trường test riêng cho ca lỗi DB. |

## 2. Account / authentication (9)

| # | API | Body / cách gọi | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 05 | POST `/api/auth/register` | `{"email":"new@example.test","password":"P","displayName":"Test A","phone":null}` | `201`, PENDING_VERIFICATION; email normalize trim/lowercase. Trùng email kể cả khác hoa/thường → `409`; email/profile/password sai → `400`; thêm role/status/scope → `400`; chưa verify thì chưa login được. |
| 06 | POST `/api/auth/verify-email` | `{"token":"<verification token>"}` | `204`, account ACTIVE/verified; token sai format/purpose, hết hạn, invalidated, đã dùng hoặc account không còn pending → `400`. |
| 07 | POST `/api/auth/resend-verification` | `{"email":"new@example.test"}` | `202` generic cho email tồn tại/không tồn tại/sai format/đã verified. Pending đủ cooldown: token mới, token cũ bị vô hiệu; gọi sớm không phát thêm token. |
| 08 | POST `/api/auth/forgot-password` | `{"email":"a@example.test"}` | `202` generic; ACTIVE/LOCKED + verified đủ cooldown mới tạo reset token. Không tồn tại/pending/suspended/deactivated → vẫn `202`, không phát token. Token trước bị invalidated khi phát token mới. |
| 09 | POST `/api/auth/reset-password` | `{"token":"<reset token>","newPassword":"P2"}` | `204`; password mới login được, password cũ/JWT/refresh cũ không dùng được. Token sai/purpose/hết hạn/đã dùng/invalidated, account không eligible hoặc password yếu → `400`. Account LOCKED không tự được unlock. |
| 10 | POST `/api/auth/login` | `{"email":"a@example.test","password":"P"}`; để test device thêm `"device":{"identifier":"swagger-A","name":"PC","platform":"Web","browser":"Chrome"}` | `200`: token pair khi không MFA, hoặc MFA_ENROLLMENT_REQUIRED/MFA_REQUIRED. Sai email/password → `401`; pending/LOCKED/SUSPENDED/DEACTIVATED → `403`; sau 5 lần sai, password đúng trong lockout → `423`. Device bị revoke → `403`; field device vượt giới hạn → `400`; không gửi device vẫn login được. |
| 11 | POST `/api/auth/refresh` | `{"refreshToken":"<refreshToken mới nhất>"}` | `200`, thay cả access/refresh pair. Token sai/hết hạn/revoked, session/device/account không hợp lệ → `401`. Dùng lại refresh cũ → `401`, cả session và token con bị revoke; thử gọi API bằng token con để xác nhận. |
| 12 | POST `/api/auth/logout` | Authorize; không body | `204`; access/refresh của session này hết hiệu lực; session khác vẫn dùng được. Gọi lại bằng JWT vừa logout → `401`. |
| 13 | POST `/api/auth/logout-all` | Authorize; không body | `204`; access/refresh của tất cả sessions account đều bị từ chối. Account khác không bị ảnh hưởng. |

Device boundaries: identifier512, name150, platform50, browser80 ký tự. Cooldown email mặc định1 phút, reset token30 phút, verification token24 giờ; kiểm theo cấu hình đang chạy.

## 3. Profile / sessions / devices (7)

| # | API | Body / query | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 14 | GET `/api/accounts/me` | Không body | `200`, đúng account của JWT, không lộ hash/secret; đổi token A/B phải đổi profile. |
| 15 | PATCH `/api/accounts/me` | `{"displayName":"Test renamed","phone":"0900000000"}` | `200`, GET lại thấy đổi; phone null/blank được xóa. Name rỗng/quá dài, phone quá dài → `400`; thêm email/status/role/accountId → `400`. |
| 16 | POST `/api/accounts/me/change-password` | `{"currentPassword":"P","newPassword":"P2"}` | `204`; mọi session cũ bị revoke, login P2 lại. Current password sai, newPassword yếu hoặc giống password cũ → `400`. |
| 17 | GET `/api/accounts/me/sessions` | `L` | `200`, chỉ sessions của mình, đúng isCurrent; thử nhiều sessions, trang rỗng và pagination lỗi. |
| 18 | DELETE `/api/accounts/me/sessions/{id}` | ID session test | `204`, token session đó bị từ chối; ID B/không tồn tại → `404`. Revoke lặp bằng session khác còn sống → `204`; tự revoke rồi gọi lại → `401`. |
| 19 | GET `/api/accounts/me/devices` | `L` | `200`, chỉ devices của mình; login có/không identifier để kiểm có/không tạo device; pagination lỗi → `400`. |
| 20 | DELETE `/api/accounts/me/devices/{id}` | ID device test | `204`, sessions của device bị revoke; login lại cùng identifier → `403 DEVICE_REVOKED`. ID B/không tồn tại → `404`; lặp bằng session device khác → `204`. |

## 4. MFA (12)

Dùng OTP6 số mới, chưa sử dụng. Với API yêu cầu recent MFA: quá10 phút thì reverify bằng OTP mới. Setup hết hạn15 phút. Dùng account không mandatory-MFA để test bật/tắt tự nguyện.

| # | API | Body | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 21 | POST `/api/auth/mfa/enroll/totp/setup` | `{"challengeToken":"<enroll challenge>"}` | `200`, factorId/manualKey/otpauthUri. Challenge sai/hết hạn/sai purpose/đã hoàn tất hoặc không còn cần enrollment → `401`. Setup lại tạo factor mới, pending factor cũ bị revoke. |
| 22 | POST `/api/auth/mfa/enroll/totp/confirm` | `{"challengeToken":"<enroll challenge>","factorId":"ID","code":"<OTP>"}` | `200`, tokens + recoveryCodes; admin API dùng tokens.accessToken → `200`. OTP sai/replayed/challenge sai → `401`; factor sai/chủ khác/hết hạn/bị setup thay → `404`; confirm lại challenge đã hoàn tất → `401`. |
| 23 | POST `/api/auth/mfa/verify` | `{"challengeToken":"<verify challenge>","code":"<OTP>"}` | `200`, token pair. OTP sai/không6 số/replayed, challenge sai/hết hạn/sai purpose/đã hoàn tất, factor không active → `401`. |
| 24 | POST `/api/auth/mfa/recovery` | `{"challengeToken":"<verify challenge>","recoveryCode":"<code đã lưu>"}` | `200`, token pair; số recovery codes còn lại giảm1. Code sai/đã dùng/đã regenerate hoặc challenge sai → `401`. Trim ngoài, dấu gạch và hoa/thường được normalize. |
| 25 | GET `/api/accounts/me/mfa` | Không body | `200`, enabled/requiredByPolicy/recoveryCodesRemaining chính xác trước/sau enable, dùng recovery, regenerate và disable. |
| 26 | POST `/api/accounts/me/mfa/totp/setup` | `{"currentPassword":"P"}` | Account chưa MFA → `200`, factor mới; password sai → `401`; đã active MFA → `409`. Setup lặp thay pending factor cũ. |
| 27 | POST `/api/accounts/me/mfa/totp/confirm` | `{"factorId":"ID","code":"<OTP>"}` | `200`, recoveryCodes + requiresReauthentication=true; login lại. OTP sai/replayed → `401`; pending factor sai/hết hạn/chủ khác → `404`; MFA đã active → `409` nếu gọi bằng session còn hợp lệ. |
| 28 | POST `/api/accounts/me/mfa/totp/reset` | `{"currentPassword":"P"}` | Active MFA + recent MFA → `200`, pending secret mới; secret cũ vẫn dùng đến confirm. Sai password/chưa MFA/không recent → `401`. |
| 29 | POST `/api/accounts/me/mfa/totp/reset/confirm` | `{"factorId":"ID mới","code":"<OTP secret mới>"}` | `200`, revoke factor/codes cũ, cấp codes mới, login lại. Chưa MFA/không recent/OTP sai hoặc replay → `401`; pending factor sai/hết hạn → `404`; codes/secret cũ không còn dùng sau reset. |
| 30 | POST `/api/accounts/me/mfa/recovery-codes/regenerate` | `{"currentPassword":"P"}` | `200`, codes mới, session hiện tại giữ hiệu lực; codes cũ không dùng được. Sai password/chưa MFA/không recent → `401`. |
| 31 | POST `/api/accounts/me/mfa/reverify` | `{"code":"<OTP mới>"}` | `204`, làm mới recent MFA; gọi reset/regenerate ngay sau đó. OTP sai/replayed/chưa MFA → `401`. |
| 32 | DELETE `/api/accounts/me/mfa/totp` | `{"currentPassword":"P"}` | MFA tự nguyện + recent → `204`, factor/codes/session cũ bị revoke. SUPER_ADMIN/ASSOCIATION_ADMIN → `403 MFA_REQUIRED_BY_POLICY`; password sai/chưa MFA/không recent → `401`. |

## 5. Permissions / roles (10)

Chỉ SYSTEM SUPER_ADMIN (mọi Tenant) và ASSOCIATION_ADMIN (Tenant của mình) được tạo/sửa/activate/deactivate CUSTOM role và PUT RolePermission. Association CUSTOM staff luôn bị từ chối các thao tác này, kể cả role cũ chứa iam.roles.manage/iam.role_permissions.manage. Hai permission này không được delegate vào CUSTOM role; PUT/grant/invitation chứa chúng trả403 PERMISSION_NOT_ASSIGNABLE. Authorized Association manager vẫn được quản lý staff assignment/invitation đúng TENANT/UNIT nếu có đủ scoped permissions và mọi quyền cần delegate; BUSINESS_OWNER không có quyền này.

Admin dùng PLATFORM để đọc catalog SYSTEM. Tạo CUSTOM role chỉ dùng TENANT. SUPER_ADMIN quản lý mọi Tenant; ASSOCIATION_ADMIN chỉ Tenant của mình; BUSINESS_OWNER không quản lý role/staff. Khi test thiếu quyền/cross-scope, đổi sang staff/owner giới hạn scope; SUPER_ADMIN được phủ nhiều scope nên không dùng làm ca thiếu quyền.

| # | API | Body / query | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 33 | GET `/api/permissions` | `Q`; hoặc `scopeType=PLATFORM` | `200`, PLATFORM toàn catalog; scope khác chỉ ACTIVE/custom-delegable/đúng scope; TENANT catalog có6 quyền, loại hai quyền quản lý định nghĩa role. Sai scope → `400`; thiếu iam.permissions.read → `403`. |
| 34 | GET `/api/accounts/me/permissions` | `Q` | `200`, roles/permissions hiệu lực và mfaVerified; scope không có quyền → danh sách rỗng. Revoke/role inactive/assignment chưa effective/hết hạn → quyền biến mất ngay. Scope sai định dạng → `400`. |
| 35 | POST `/api/roles` | `{"code":"STAFF_TEST","name":"Staff test","description":null,"ownerScopeType":"TENANT","ownerScopeId":"T"}` | `201`, lưu roleId/version. Code chuẩn hóa uppercase; trùng code trong cùng owner → `409`, khác owner được phép. Code rỗng/ký tự lạ/>100/reserved SYSTEM, name/description sai, PLATFORM/COMPANY owner hoặc ID rỗng → `400`; thiếu quyền → `403`. |
| 36 | GET `/api/roles` | `ownerScopeType=TENANT&ownerScopeId=T` + `L` | `200`, chỉ đúng owner; PLATFORM bỏ ownerScopeId để xem SYSTEM. Thiếu/sai owner, pagination → `400`; thiếu quyền → `403`. |
| 37 | GET `/api/roles/{id}` | roleId | `200`; ID không tồn tại/owner ngoài quyền đọc → `404`. |
| 38 | PATCH `/api/roles/{id}` | `{"version":V,"name":"Staff renamed","description":"Test"}` | `200`, version tăng; tên/description sai → `400`; version cũ → `409`; SYSTEM → `403`; ngoài quyền đọc → `404`; thiếu manage → `403`. |
| 39 | POST `/api/roles/{id}/deactivate` | `B` | `200`, INACTIVE; quyền từ role mất ngay; lặp với version mới vẫn `200`. SYSTEM/thiếu manage → `403`; ID ngoài quyền đọc → `404`; version theo ca chung. |
| 40 | POST `/api/roles/{id}/activate` | `B` | `200`, ACTIVE; quyền hiệu lực trở lại nếu assignment hợp lệ; lặp với version mới vẫn `200`. SYSTEM/thiếu quyền hoặc không còn quyền delegate các permission → `403`; permission sai scope → `400`; version theo ca chung. |
| 41 | GET `/api/roles/{id}/permissions` | roleId | `200`, permission set đúng; role rỗng → []; ID không tồn tại/ngoài quyền đọc → `404`. |
| 42 | PUT `/api/roles/{id}/permissions` | `{"version":V,"permissionCodes":["iam.roles.read"]}` | `200`, thay toàn bộ set; [] xóa hết. Null/>100/trống/trùng/code không tồn tại → `400`; permission không assignable/inactive/vượt quyền hoặc SYSTEM → `403`; không phù hợp owner/target đang assigned → `400`; version cũ → `409`. |

## 6. Role assignments (3)

| # | API | Body / query | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 43 | POST `/api/role-assignments` | `{"accountId":"A","roleId":"R","targetScopeType":"TENANT","targetScopeId":"T","effectiveFrom":null,"expiresAt":null}` | `201`; A ACTIVE/verified, R CUSTOM/ACTIVE, scope tương thích. Đã có bất kỳ ACTIVE assignment nào → `409 ROLE_ALREADY_ASSIGNED`; account không có → `404`; chưa verified/inactive, role inactive/sai scope/date → `400`; SYSTEM/vượt quyền delegate → `403`. effectiveFrom tương lai: chưa có quyền; hết expiresAt: mất quyền. |
| 44 | GET `/api/role-assignments` | `Q` + `L`; thêm accountId/roleId/status | `200`, filter đúng scope/account/role/status; không khớp → rỗng. Filter/pagination/scope sai → `400`; thiếu quyền → `403`. |
| 45 | POST `/api/role-assignments/{id}/revoke` | `{"version":V,"reason":"End test"}` | `200`, REVOKED, quyền mất ngay; lặp bằng version mới → `200`. SYSTEM/thiếu manage → `403`; không tồn tại/ngoài quyền đọc → `404`; reason sai → `400` khi revoke mới; version cũ → `409`. |

## 7. Access invitations (8)

Inviter được phép: SA/AA/authorized Association manager có đủ scoped permissions; BUSINESS_OWNER bị từ chối.

Lưu invitationId/version sau create/resend. Resend trả invitation **mới**, không giữ ID/token cũ. Acceptance recheck quyền hiện tại của inviter.

| # | API | Body / query | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 46 | POST `/api/access-invitations` | `{"inviteeEmail":"invitee@example.test","roleId":"R","targetScopeType":"TENANT","targetScopeId":"T"}` | `201`, PENDING, không trả token. Email/target sai, role SYSTEM/inactive/không tồn tại/scope không khớp → `400`; trùng pending cùng email-role-scope → `409`; thiếu quyền/vượt delegate → `403`. |
| 47 | GET `/api/access-invitations` | `targetScopeType=TENANT&targetScopeId=T` + `L`; thêm status/inviteeEmail | `200`, đúng filter; không khớp → rỗng. Thiếu/sai target, filter/email, pagination → `400`; thiếu read → `403`. |
| 48 | GET `/api/access-invitations/{id}` | invitationId | `200`; không tồn tại hoặc ngoài scope/quyền đọc → `404`. |
| 49 | POST `/api/access-invitations/{id}/cancel` | `B` | PENDING → `200`, CANCELLED, token không usable. Không PENDING → `409`; thiếu/sai version → `400/409`; không tồn tại/không có manage → `404`. |
| 50 | POST `/api/access-invitations/{id}/resend` | `B`; chờ cooldown mặc định5 phút | PENDING/EXPIRED đủ cooldown → `201`, ID/token mới; token cũ không usable. ACCEPTED/CANCELLED/cooldown/trùng pending → `409`; role/scope không hợp lệ → `400`, thiếu delegate → `403`; không có manage → `404`; version theo ca chung. |
| 51 | POST `/api/access-invitations/inspect` | `{"token":"<invitation token>"}`; public | `200`, email/role/scope/accountExists, không grant quyền. Token sai/hết hạn/cancelled/accepted/token trước resend → `400`; inviter mất quyền hoặc role không còn hợp lệ → `403`. |
| 52 | POST `/api/access-invitations/accept` | Authorize đúng invitee; `{"token":"<invitation token>"}` | `200`, assignment đúng scope; lặp cùng account đã accept → `200` nếu assignment liên kết còn tồn tại. Sai email/inviter mất quyền → `403`; token sai/hết hạn/cancelled → `400`; đã có bất kỳ ACTIVE role → `409 ROLE_ALREADY_ASSIGNED`. Không được cấp thêm role/scope từ body. |
| 53 | POST `/api/access-invitations/accept/register` | `{"token":"<invitation token>","password":"P","displayName":"Invited test","phone":null}`; public | `201`, tạo ACTIVE/verified account + assignment, email lấy từ invitation; sau đó login. Email đã có/pending account → `409`; token/profile/password sai → `400`; inviter mất quyền → `403`; gửi thêm email/role/scope → `400`. |

## 8. Admin accounts (8)

Cần admin có quyền PLATFORM và MFA. Chạy khóa/vô hiệu trên account test, không dùng tài khoản admin duy nhất. Với state mutation: GET lại version trước mỗi lệnh; thành công rotate stamp và revoke sessions cũ.

| # | API | Body / query | Thành công và ca lỗi |
| --- | --- | --- | --- |
| 54 | GET `/api/admin/accounts` | `L`; thêm search/status/creationSource/emailVerified | `200`, đúng filter, không lộ credential; search >320/enum/pagination sai → `400`; thiếu quyền read PLATFORM → `403`. |
| 55 | GET `/api/admin/accounts/{id}` | accountId | `200`, đúng account detail; không tồn tại → `404`; thiếu read PLATFORM → `403`. |
| 56 | POST `/api/admin/accounts/{id}/suspend` | `D` | ACTIVE/LOCKED → `200`, SUSPENDED; login sau đó `403`, JWT cũ `401`. State khác/tự disable/last usable admin → `409`; reason/version/ID/quyền theo ca chung. |
| 57 | POST `/api/admin/accounts/{id}/reactivate` | `D` | SUSPENDED + verified → `200`, ACTIVE, reset lockout, phải login lại. State khác → `409`; chưa verified → `400`. |
| 58 | POST `/api/admin/accounts/{id}/lock` | `D` | ACTIVE → `200`, LOCKED; login `403`. State khác/tự lock/last usable admin → `409`. Đây là khóa hành chính, không phải lockout tạm do sai password. |
| 59 | POST `/api/admin/accounts/{id}/unlock` | `D` | LOCKED + verified → `200`, ACTIVE, reset lockout; login lại được. State khác → `409`; chưa verified → `400`. |
| 60 | POST `/api/admin/accounts/{id}/deactivate` | `D` | ACTIVE/LOCKED/SUSPENDED/PENDING_VERIFICATION → `200`, DEACTIVATED; không có API phục hồi trạng thái này. Đã deactivated/tự disable/last usable admin → `409`; JWT/refresh cũ mất hiệu lực. |
| 61 | POST `/api/admin/accounts/{id}/sessions/revoke` | `{"reason":"End test"}`; không cần version | `200`, revokedSessionCount đúng; không session →0; sessions của account khác giữ nguyên. Reason trống/>500/control char → `400`; ID không tồn tại → `404`; thiếu iam.sessions.force_revoke → `403`. |

Admin state mutation: reason trống → `400 ADMIN_REASON_REQUIRED`; ID không tồn tại → `404`; thiếu manage PLATFORM → `403`; version cũ → `409`.

## Ca đồng thời / dữ liệu để hoàn tất checklist

| Nhóm | Thử → mong đợi |
| --- | --- |
| Register | Hai request cùng email → chỉ1 account, request còn lại conflict. |
| Token | Verify/reset cùng token đồng thời → chỉ1 lần thành công. Hai refresh cùng token → có reuse detection, session bị revoke. |
| MFA | OTP/recovery code/challenge gửi đồng thời → không phát hai session/token pair hợp lệ từ cùng lần xác thực. |
| Role/invitation | Trùng grant/create invitation → không duplicate; hai update cùng version → không ghi đè im lặng; accept đồng thời không tạo hai assignments. |
| Last admin | Fixture có nhiều admin: hai thao tác đồng thời làm mất admin cuối → ít nhất một bị chặn, vẫn còn1 usable SUPER_ADMIN. |

Ca concurrency, thời gian hết hạn, rollback, DB unavailable và delivery capture nên chạy bằng automated fixtures thay vì sửa DB đang dùng. Từ `services/iam-service`: `dotnet test BizConnect.IAM.sln` (cần IAM_TEST_DB_CONNECTION). Ghi mỗi ca `PASS/FAIL/BLOCKED` + status/code; không ghi token/password/OTP. Contract và giới hạn chi tiết khi cần: [IAM-FE-INTEGRATION.md](IAM-FE-INTEGRATION.md).

## RBAC baseline — ca bắt buộc

- SUPER_ADMIN + MFA: POST /api/roles owner TENANT A/B →201; PLATFORM/COMPANY owner →400.
- ASSOCIATION_ADMIN Tenant A: own role →201; list/create Tenant B →403, foreign role detail/edit →404. UNIT cần relationship adapter chứng minh cùng Tenant, chưa có thì fail closed.
- BUSINESS_OWNER: trusted BusinessOwnerAccessGrantedV1 hoặc ISystemRoleAssignmentService cấp SYSTEM @ COMPANY; không có Swagger grant SYSTEM. me/permissions COMPANY A có quyền đọc, COMPANY B rỗng; create Tenant role →403, Company custom owner →400, role edit/permissions ngoài Tenant →404, staff grant/invite Tenant →403, COMPANY invitation →400.
- Một account đã có ACTIVE role: POST /api/role-assignments →409 ROLE_ALREADY_ASSIGNED; không đổi grant cũ. REVOKED cho phép cấp mới; expiresAt đã qua được chuyển EXPIRED khi cấp mới.
- Invitation TENANT/UNIT dành Association Staff: existing account zero-role →accept200; account đã có SA/AA/BO/CUSTOM →409 ROLE_ALREADY_ASSIGNED, invitation vẫn PENDING. Hai invitation accept đồng thời: một thành công, một409; retry invitation đã ACCEPTED trả cùng assignment.
- MembershipInvitation là nghiệp vụ Company & Membership, không phải endpoint IAM.
## Kiểm tra policy cuối

- Với token CUSTOM staff có mapping quản lý cũ: POST role, PATCH, activate/deactivate, PUT permissions đều403 trong Tenant đọc được; không thay role/version/mapping/Outbox.
- SA/AA delegate iam.roles.manage hoặc iam.role_permissions.manage vào CUSTOM role →403 PERMISSION_NOT_ASSIGNABLE. Authorized Association manager vẫn grant/revoke/invite staff role yếu hơn đúng scope; khác Tenant →403/404.

**Current runtime: SMTP / Notification delivery NOT CONFIGURED / NOT VERIFIED.** Notification chưa triển khai delivery/configuration flow. Kiến trúc tương lai: SUPER_ADMIN cấu hình Platform SMTP operational values lúc runtime; Notification lưu mutable email configuration và có thể lưu SMTP credential được mã hóa at rest trong notification_db. Encryption/master key luôn nằm ngoài database và source code. Notification sở hữu email template/provider/delivery. IAM tiếp tục sở hữu action-token purpose/expiry/single-use/invalidation và credential-reset authority; không chuyển quyền reset credential cho Notification. Đây là kiến trúc dự kiến, không phải tính năng đã triển khai/kiểm chứng.
