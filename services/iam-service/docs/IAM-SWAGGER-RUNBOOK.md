# IAM Swagger Quick Start

Mở **https://localhost:5100/swagger/index.html**. Chọn API → **Try it out** → điền body/query → **Execute**. Làm bước `NEXT` sau khi nhận đúng kết quả.

**URL đã đối chiếu:** attachment ghi HTTP5100 nhưng `launchSettings.json`, Ocelot local và [checklist hiện tại](IAM-SWAGGER-TEST-GUIDE.md) dùng **HTTPS5100**. Swagger JSON: `https://localhost:5100/swagger/v1/swagger.json`. Docker vẫn publish `5100:8080`, HTTP bên trong container; runbook này dùng profile Visual Studio/CLI local, không đổi port.

## Working Values — lưu tạm khi thao tác

| Biến | Ý nghĩa | Lấy từ response nào |
| --- | --- | --- |
| ACCESS / REFRESH | Cặp token hiện tại | Login hoặc MFA verify: `accessToken` / `refreshToken`; enrollment confirm: `tokens.accessToken` / `tokens.refreshToken` |
| ADMIN_ACCESS | Token admin đã hoàn tất MFA | Giữ riêng khi chuyển sang account test; hết hạn thì login/MFA lại |
| TEST_ACCESS / TEST_REFRESH | Token account test | Login/MFA bằng credential account test |
| CHALLENGE | MFA challenge của lần login này | `mfaChallengeToken` từ login; gửi lại trong field `challengeToken` |
| FACTOR_ID / MANUAL_KEY | Pending TOTP factor / khóa authenticator | `factorId` / `manualKey` từ setup |
| ACCOUNT_ID | Account test, không phải admin chung | Register: `accountId`; admin list: `items[].accountId`; admin detail: `account.accountId` |
| SESSION_ID / DEVICE_ID | Session/device của account đang test | `GET /api/accounts/me/sessions`: `[].sessionId`, `[].deviceId`; devices: `[].deviceId` |
| ROLE_ID | CUSTOM role dùng test | Create/get role: `roleId` |
| ASSIGNMENT_ID | Role assignment test | Grant: `assignmentId`; list: `items[].assignmentId` |
| INVITATION_ID | Invitation đang thao tác | Create/get/resend: `invitationId` |
| VERSION | Version của đúng resource sắp sửa | Role/invitation/mutation response: `version`; assignment list: `items[].version`; admin detail: **`account.version`** |
| TENANT_ID / COMPANY_ID | UUID test có thật | Dữ liệu Platform/Tenant hoặc Company/Membership; không tự bịa UUID |
| TEST_EMAIL / TEST_PASSWORD | Account dùng một lần, ACTIVE + verified | Credential account test hợp lệ đã được team chuẩn bị hoặc hoàn tất workflow5/13 |
| VERIFY_TOKEN / RESET_TOKEN / INVITE_TOKEN | Raw token đúng mục đích | Delivery adapter hợp lệ; không có trong response create/forgot và không lấy từ DB hash |

Thay `<BIẾN>` trong JSON/query/path bằng giá trị vừa lưu. JSON ví dụ là đúng cú pháp; `"<UUID>"` phải thay bằng UUID thật. Với `"version": 0`, **thay số0 bằng VERSION mới nhất**, không giữ0 theo thói quen. Sau mỗi mutation, cập nhật version của đúng resource; đừng dùng version của role cho account/invitation.

**Phân biệt account:** shared Development admin `tienanhhaha@gmail.com` dùng để đọc/quản trị. Password change, revoke session/device, lock/suspend/deactivate và negative role tests dùng **disposable test account**. Nếu chưa có account test verified, các workflow phụ thuộc nó là `BLOCKED: TEST_ACCOUNT`; vẫn thực hiện quick start/read-only bằng admin được.

Token, CHALLENGE, OTP, manualKey, recovery codes và delivery tokens chỉ giữ tạm riêng: không đưa vào README/Git, screenshot công khai, test report hoặc console log. `ADMIN`/`TEST` trong cột Auth nghĩa là Authorize bằng access token của account tương ứng; `Không` nghĩa là không cần Bearer.

## Đường đi ngắn nhất

Body **LOGIN-DEMO**, chỉ dùng Development/demo, tuyệt đối không dùng Staging/Production:

```json
{
  "email": "tienanhhaha@gmail.com",
  "password": "Admin@123"
}
```

Nếu đã đổi password admin, dùng password mới; restart không reset credential.

| Bước | Gọi / thao tác | Auth; body | Copy / kết quả | NEXT |
| --- | --- | --- | --- | --- |
| 1 | F5 profile **BizConnect.IAM.API**, hoặc từ `services/iam-service`: `dotnet run --project src/BizConnect.IAM.API --launch-profile BizConnect.IAM.API` | Không; không body | Console listen HTTPS5100, môi trường Development; không có HTTP status cho thao tác start | **NEXT:** bước2 |
| 2 | `GET /health/ready` | Không; không body | `200`; `503` thì sửa DB/config trước | **NEXT:** bước3 |
| 3 | `POST /api/auth/login` | Không; JSON LOGIN-DEMO trên | `200`; copy CHALLENGE hoặc ACCESS/REFRESH theo response | **NEXT:** chọn nhánh A/B/C ở workflow2 |
| 4 | A: `POST /api/auth/mfa/enroll/totp/setup` → `POST /api/auth/mfa/enroll/totp/confirm`; B: `POST /api/auth/mfa/verify`; C: đã có token, bỏ qua | Không; dùng đúng JSON A/B ở workflow2 | `200`; lưu ACCESS/REFRESH, enrollment còn có recoveryCodes | **NEXT:** bước5 |
| 5 | **Authorize → dán ACCESS thuần → Authorize → Close** | Không thêm chữ `Bearer`; không body | Swagger tự gửi `Authorization: Bearer ...`; lưu ADMIN_ACCESS | **NEXT:** bước6 |
| 6 | `GET /api/accounts/me` | ADMIN; không body | `200`, email đúng admin | **NEXT:** bước7 |
| 7 | `GET /api/accounts/me/permissions?scopeType=PLATFORM` | ADMIN; không body; để trống scopeId | `200`, quyền hiệu lực và `mfaVerified=true` | **NEXT:** bước8 |
| 8 | `GET /api/admin/accounts?page=1&pageSize=20` | ADMIN; không body | `200`, `items` account list | **NEXT:** workflow3 nếu có account test; nếu chưa có, workflow5 hoặc workflow10 |

## Workflow 1 — Service Readiness

Các bước sau đều **Auth: Không; body: không có**. Chạy sau khi API khởi động.

| Bước | Gọi | Mong đợi / chứng minh | NEXT |
| --- | --- | --- | --- |
| 1 | `GET /api/system/info` | `200`, API IAM trả thông tin; không chứng minh DB sẵn sàng | **NEXT:** GET /health |
| 2 | `GET /health` | `200`, process còn sống (liveness) | **NEXT:** GET /health/live |
| 3 | `GET /health/live` | `200`, liveness; không kiểm DB | **NEXT:** GET /health/ready |
| 4 | `GET /health/ready` | `200`, DB/schema readiness; `503` thì dừng các flow cần DB | **NEXT:** workflow2 — POST /api/auth/login |

## Workflow 2 — Login as Development SUPER_ADMIN

### 2.1 Login và chọn nhánh

Gọi **POST /api/auth/login**, Auth: **Không**, dùng body LOGIN-DEMO. Mong đợi **200**.

```text
200 login
├─ authenticationStatus = MFA_ENROLLMENT_REQUIRED → A: setup → confirm
├─ authenticationStatus = MFA_REQUIRED            → B: verify OTP
└─ có accessToken + refreshToken                  → C: Authorize
```

**NEXT:** chọn đúng nhánh theo response. Nhánh C hợp lệ cho account không cần MFA; shared SUPER_ADMIN bình thường phải qua A hoặc B. TokenPair không có field `authenticationStatus`.

### A — Thiết lập MFA lần đầu

**A1.** Copy `mfaChallengeToken` từ login vào **CHALLENGE**. Gọi **POST /api/auth/mfa/enroll/totp/setup**, Auth: **Không**:

```json
{ "challengeToken": "<CHALLENGE>" }
```

Mong đợi **200**; lưu `factorId` → FACTOR_ID, `manualKey` → MANUAL_KEY. CHALLENGE vẫn lấy từ login, setup không trả một field challenge mới.

**NEXT:** thêm MANUAL_KEY vào ứng dụng Authenticator bằng nhập khóa thủ công, chọn **Time based**; lấy OTP6 số hiện tại. OTP không gửi qua email. Không đưa khóa vào trang tạo QR công khai.

**A2.** Gọi **POST /api/auth/mfa/enroll/totp/confirm**, Auth: **Không**:

```json
{
  "challengeToken": "<CHALLENGE>",
  "factorId": "<FACTOR_ID>",
  "code": "<OTP_6_SO>"
}
```

Mong đợi **200**; lưu **tokens.accessToken → ACCESS**, **tokens.refreshToken → REFRESH** và `recoveryCodes` vào nơi riêng. Không copy token/codes vào báo cáo.

**NEXT:** mục2.2 Authorize. Không gọi verify lại bằng challenge enrollment vừa dùng.

### B — Đã có MFA

Copy `mfaChallengeToken` mới từ login → CHALLENGE. Gọi **POST /api/auth/mfa/verify**, Auth: **Không**:

```json
{ "challengeToken": "<CHALLENGE>", "code": "<OTP_6_SO_MOI>" }
```

Mong đợi **200**; lưu `accessToken`/`refreshToken` ở **ngoài cùng** → ACCESS/REFRESH. Tài khoản chung đã enroll cần Authenticator của người đã thiết lập. Mã đã dùng phải chờ mã30 giây tiếp theo; challenge hết hạn5 phút thì login lại.

**NEXT:** mục2.2 Authorize.

Nếu cần dùng recovery code thay OTP: **POST /api/auth/mfa/recovery**, Auth: Không, body `{"challengeToken":"<CHALLENGE>","recoveryCode":"<RECOVERY_CODE_CHUA_DUNG>"}` → **200**, token pair ngoài cùng; code này chỉ dùng được một lần. **NEXT:** mục2.2.

### C — Login trả token pair ngay

Copy `accessToken`/`refreshToken` ngoài cùng → ACCESS/REFRESH. Không gọi enroll/verify nếu không có challenge tương ứng.

**NEXT:** mục2.2; bước admin chỉ có thể200 nếu account thực sự có quyền PLATFORM + MFA theo policy.

### 2.2 Authorize và xác nhận đăng nhập

Swagger cấu hình `type=http`, `scheme=bearer`. Bấm **Authorize**, dán **`<ACCESS>`**, không dán **`Bearer <ACCESS>`**, bấm **Authorize → Close**. Không dùng REFRESH hoặc CHALLENGE làm Bearer.

**NEXT:** gọi lần lượt (Auth: ADMIN; không body):

| Bước | Gọi | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- |
| 1 | `GET /api/accounts/me` | `200`, email admin đúng; lưu ADMIN_ACCESS riêng | **NEXT:** bước2 |
| 2 | `GET /api/accounts/me/permissions?scopeType=PLATFORM` | `200`, permissions của chính admin, scopeId bỏ trống, mfaVerified=true | **NEXT:** bước3 |
| 3 | `GET /api/admin/accounts?page=1&pageSize=20` | `200`, danh sách account | **NEXT:** workflow3 hoặc workflow10 |

Nếu các bước đều đúng status và dữ liệu mong đợi, **SUPER_ADMIN authentication is ready**. Đây là tiêu chí để bạn kiểm tra, không phải tuyên bố đã chạy API trong lần viết tài liệu này.

## Workflow 3 — Profile + Session + Device

Dùng **account test ACTIVE + verified**, không revoke session duy nhất của shared admin. Chưa có account test: **NEXT:** workflow5; nếu bị DELIVERY thì bỏ qua các mutation này. Giữ sessionA đang sống để quản lý sessionB.

**3.1** Login test bằng **POST /api/auth/login**, Auth: Không:

```json
{
  "email": "<TEST_EMAIL>",
  "password": "<TEST_PASSWORD>",
  "device": { "identifier": "swagger-runbook-A", "name": "Runbook A", "platform": "Web", "browser": "Chrome" }
}
```

Mong đợi **200**; xử lý MFA như workflow2 nếu có, lưu ACCESS_A/REFRESH_A và Authorize ACCESS_A. **NEXT:** bảng dưới.

| Bước | Gọi | Auth; body | Mong đợi / copy | NEXT |
| --- | --- | --- | --- | --- |
| 2 | `GET /api/accounts/me` | TEST A; không body | `200`, xác nhận đúng TEST_EMAIL | **NEXT:** bước3 |
| 3 | `PATCH /api/accounts/me` | TEST A; `{"displayName":"Runbook Test","phone":"0900000000"}` | `200`, profile mới | **NEXT:** bước4 |
| 4 | `GET /api/accounts/me` | TEST A; không body | `200`, displayName/phone vừa sửa | **NEXT:** bước5 |
| 5 | `GET /api/accounts/me/sessions?page=1&pageSize=20` | TEST A; không body | `200`; nhận diện `isCurrent=true` của A | **NEXT:** bước6 |
| 6 | `GET /api/accounts/me/devices?page=1&pageSize=20` | TEST A; không body | `200`; device Runbook A | **NEXT:** login thiết bịB |

**3.7** Gọi lại **POST /api/auth/login** cùng JSON3.1 nhưng identifier=`swagger-runbook-B`, name=`Runbook B`; Auth: Không → **200**, hoàn tất MFA nếu cần, giữ ACCESS_B riêng. **NEXT:** vẫn Authorize ACCESS_A, gọi **GET /api/accounts/me/sessions?page=1&pageSize=20** →200, lấy `sessionId` của B → SESSION_ID; gọi **GET /api/accounts/me/devices?page=1&pageSize=20** →200, lấy device Runbook B → DEVICE_ID. Hai GET không body. **NEXT:** revoke sessionB.

**3.8** **DELETE /api/accounts/me/sessions/{SESSION_ID}**, Auth: TEST A, không body → **204**. Authorize ACCESS_B rồi **GET /api/accounts/me** → **401**. **NEXT:** khôi phục Authorize ACCESS_A; login lại deviceB bằng JSON3.7 →200 và lưu ACCESS_B mới để test device revoke.

**3.9** **DELETE /api/accounts/me/devices/{DEVICE_ID}**, Auth: TEST A, không body → **204**. Authorize ACCESS_B mới rồi **GET /api/accounts/me** → **401**; login lại identifier B → **403 DEVICE_REVOKED**. **NEXT:** Authorize ACCESS_A còn sống; workflow4. Sau này dùng identifier test mới nếu cần tạo device khác.

## Workflow 4 — Password Change

Chỉ đổi password account test. **Không dùng shared SUPER_ADMIN để thử nghiệm đổi password.**

1. **POST /api/auth/login**, Auth: Không, body `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}` → **200**; hoàn tất MFA nếu cần. Lưu OLD_ACCESS/OLD_REFRESH, Authorize OLD_ACCESS. **NEXT:** bước2.
2. **POST /api/accounts/me/change-password**, Auth: TEST, body sau → **204**:

   ```json
   { "currentPassword": "<TEST_PASSWORD>", "newPassword": "RunbookChanged42!" }
   ```

   **NEXT:** thử token và password cũ ở bước3.
3. **GET /api/accounts/me** với OLD_ACCESS, không body → **401**. **NEXT:** **POST /api/auth/refresh**, Auth: Không, `{"refreshToken":"<OLD_REFRESH>"}` → **401**. **NEXT:** login password cũ đúng một lần → **401**; tránh lặp gây lockout.
4. **POST /api/auth/login**, Auth: Không, `{"email":"<TEST_EMAIL>","password":"RunbookChanged42!"}` → **200**; hoàn tất MFA nếu có, thay TEST_PASSWORD và token pair mới, Authorize lại. **NEXT:** workflow7 hoặc workflow6 nếu có delivery adapter.

## Workflow 5 — Register a Normal Account

**5.1** **POST /api/auth/register**, Auth: Không. Thay TEST_EMAIL_NEW bằng mailbox test mà team kiểm soát nếu sau này cần nhận email:

```json
{
  "email": "<TEST_EMAIL_NEW>",
  "password": "RunbookRegister42!",
  "displayName": "Disposable Runbook Account",
  "phone": null
}
```

Mong đợi **201**, lưu `accountId` → ACCOUNT_ID; status=`PENDING_VERIFICATION`. Account chưa dùng được cho các workflow yêu cầu ACTIVE/verified.

**NEXT:** **BLOCKED: DELIVERY** trong local hiện tại. `UnconfiguredAccountActionMessageSender` không gửi hoặc capture raw token. CapturingSender chỉ nằm trong test host, không có endpoint Swagger lấy token. Dừng workflow ở đây; chuyển sang workflow10 bằng admin nếu chưa có verified test account khác.

**Chỉ tiếp tục khi delivery thật/adapter được phép đã cung cấp raw token:**

| Bước | Gọi | Auth; body | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- | --- |
| 2, tùy chọn | `POST /api/auth/resend-verification` | Không; `{"email":"<TEST_EMAIL_NEW>"}` | `202`; sau cooldown lấy token mới nhất qua delivery → VERIFY_TOKEN | **NEXT:** bước3 |
| 3 | `POST /api/auth/verify-email` | Không; `{"token":"<VERIFY_TOKEN>"}` | `204`, account ACTIVE/verified | **NEXT:** bước4 |
| 4 | `POST /api/auth/login` | Không; `{"email":"<TEST_EMAIL_NEW>","password":"RunbookRegister42!"}` | `200`; account mới không có mandatory role thường nhận token pair trực tiếp | **NEXT:** Authorize, GET /api/accounts/me →200; lưu TEST_EMAIL/TEST_PASSWORD rồi workflow3 |

Không copy `token_hash` từ PostgreSQL; không UPDATE DB để bỏ verification. Không lưu raw token vào tài liệu/report.

## Workflow 6 — Forgot / Reset Password

Precondition: test account ACTIVE + verified, biết TEST_PASSWORD; không dùng shared admin.

1. **POST /api/auth/login**, Auth: Không, `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}` → **200**, xử lý MFA; giữ OLD_ACCESS/OLD_REFRESH để kiểm revoke sau reset. **NEXT:** bước2.
2. **POST /api/auth/forgot-password**, Auth: Không, `{"email":"<TEST_EMAIL>"}` → **202**, thông báo chung; không có reset token trong response. **NEXT:** lấy RESET_TOKEN từ delivery hợp lệ.
3. **BLOCKED: DELIVERY** ở local hiện tại. AccountActionToken chỉ lưu token hash; không dùng hash làm raw token. Dừng ở đây nếu không có adapter; **NEXT:** workflow7 bằng session test còn sống.
4. Chỉ khi có RESET_TOKEN: **POST /api/auth/reset-password**, Auth: Không:

   ```json
   { "token": "<RESET_TOKEN>", "newPassword": "RunbookReset42!" }
   ```

   Mong đợi **204**; token single-use. **NEXT:** kiểm OLD_ACCESS/OLD_REFRESH/password cũ.
5. **GET /api/accounts/me**, Auth: OLD_ACCESS, không body → **401**. **NEXT:** **POST /api/auth/refresh**, Auth: Không, `{"refreshToken":"<OLD_REFRESH>"}` → **401**. **NEXT:** login password cũ một lần → **401**.
6. **POST /api/auth/login**, Auth: Không, `{"email":"<TEST_EMAIL>","password":"RunbookReset42!"}` → **200**; hoàn tất MFA nếu có, cập nhật TEST_PASSWORD, ACCESS/REFRESH. Reset password không tắt MFA. **NEXT:** Authorize mới; workflow7.

## Workflow 7 — Refresh Token / Reuse

Thao tác cuối sẽ cố ý revoke **session test**, nên không dùng ADMIN_ACCESS/REFRESH của workflow dài đang chạy.

| Bước | Gọi | Auth; body | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- | --- |
| 1 | `POST /api/auth/login` | Không; `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}` | `200`, hoàn tất MFA nếu có; lưu ACCESS1/REFRESH1 | **NEXT:** bước2 |
| 2 | `POST /api/auth/refresh` | Không; `{"refreshToken":"<REFRESH1>"}` | `200`; lưu accessToken→ACCESS2, refreshToken→REFRESH2; thay cả cặp | **NEXT:** bước3 |
| 3 | `GET /api/accounts/me` | ACCESS2; không body | `200`, cặp mới hoạt động | **NEXT:** bước4, intentional reuse |
| 4 | `POST /api/auth/refresh` | Không; gửi lại `{"refreshToken":"<REFRESH1>"}` | `401`; reuse detection revoke session và refresh descendants | **NEXT:** bước5 |
| 5 | `GET /api/accounts/me` | ACCESS2; không body | `401` dù JWT chưa hết hạn | **NEXT:** POST /api/auth/refresh với REFRESH2 |
| 6 | `POST /api/auth/refresh` | Không; `{"refreshToken":"<REFRESH2>"}` | `401`, token con cũng đã bị revoke | **NEXT:** login/MFA mới; workflow8 hoặc9 |

Trong sử dụng bình thường chỉ gửi một refresh tại một thời điểm, không retry token cũ. Không ghi các token test vào report.

## Workflow 8 — Logout

Chạy khi xong phần cần token, hoặc chuẩn bị login lại ngay sau đó. Swagger không tự thay/xóa token khi server revoke; phải Authorize lại.

**8A — Một session:** login account test hai lần bằng body login ở workflow7, hoàn tất MFA từng lần →200, lưu ACCESS_A/REFRESH_A và ACCESS_B/REFRESH_B. **NEXT:** Authorize ACCESS_A → **POST /api/auth/logout**, không body → **204**. **NEXT:** **GET /api/accounts/me** với ACCESS_A →401; **POST /api/auth/refresh** không Bearer với `{"refreshToken":"<REFRESH_A>"}` →401. **NEXT:** Authorize ACCESS_B → **GET /api/accounts/me** →200; sessionB vẫn sống.

**8B — Toàn bộ sessions:** dùng ACCESS_B vừa kiểm tra → **POST /api/auth/logout-all**, không body → **204**. **NEXT:** **GET /api/accounts/me** lần lượt với ACCESS_A/ACCESS_B →401; **POST /api/auth/refresh** với mỗi REFRESH_A/REFRESH_B →401. **NEXT:** login/MFA test lại trước workflow9; khi trở về quản trị thì Authorize ADMIN_ACCESS còn hạn hoặc login/MFA admin lại.

## Workflow 9 — MFA Management

Dùng account test **không có mandatory-MFA role**, đã login và Authorize TEST_ACCESS. **SUPER_ADMIN/ASSOCIATION_ADMIN không được disable MFA**; không dùng admin chung cho workflow này. Các API trong bảng cần Auth: **TEST**; GET không body.

| Bước | Gọi / body | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- |
| 1 | `GET /api/accounts/me/mfa` | `200`; đọc enabled/requiredByPolicy/recoveryCodesRemaining. requiredByPolicy=true thì đổi account test | **NEXT:** enabled=false → bước2; enabled=true → bước5 |
| 2 | `POST /api/accounts/me/mfa/totp/setup`; `{"currentPassword":"<TEST_PASSWORD>"}` | `200`; lưu FACTOR_ID=`factorId`, MANUAL_KEY=`manualKey`; thêm khóa vào Authenticator Time based | **NEXT:** lấy OTP mới và bước3 |
| 3 | `POST /api/accounts/me/mfa/totp/confirm`; `{"factorId":"<FACTOR_ID>","code":"<OTP_6_SO>"}` | `200`, recoveryCodes + requiresReauthentication=true; lưu codes riêng, token đang dùng bị revoke | **NEXT:** bước4 |
| 4 | `POST /api/auth/login`; Auth: Không; `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}` rồi `POST /api/auth/mfa/verify` với JSON nhánhB workflow2 | `200` cho mỗi request; chờ OTP mới sau confirm; lưu ACCESS/REFRESH mới, Authorize TEST_ACCESS | **NEXT:** bước5 |
| 5 | `GET /api/accounts/me/mfa` | `200`, enabled=true; nếu cần test optional disable phải có requiredByPolicy=false | **NEXT:** bước6 |
| 6 | `POST /api/accounts/me/mfa/reverify`; `{"code":"<OTP_6_SO_MOI>"}` | `204`, recent MFA được làm mới | **NEXT:** bước7 |
| 7 | `POST /api/accounts/me/mfa/recovery-codes/regenerate`; `{"currentPassword":"<TEST_PASSWORD>"}` | `200`, recoveryCodes mới; codes cũ vô hiệu; session vẫn dùng được | **NEXT:** bước8 reset TOTP |
| 8 | `POST /api/accounts/me/mfa/totp/reset`; `{"currentPassword":"<TEST_PASSWORD>"}` | `200`; lưu FACTOR_ID/MANUAL_KEY mới, thêm entry Authenticator mới; factor cũ vẫn active trước confirm | **NEXT:** bước9 |
| 9 | `POST /api/accounts/me/mfa/totp/reset/confirm`; `{"factorId":"<FACTOR_ID_MOI>","code":"<OTP_TU_KHOA_MOI>"}` | `200`, recoveryCodes mới + requiresReauthentication=true; factor/codes/session cũ bị revoke | **NEXT:** login/MFA lại theo bước4, nhưng dùng Authenticator mới |
| 10 | `GET /api/accounts/me/mfa` sau login lại | `200`, enabled=true; đang dùng token mới | **NEXT:** bước11 hoặc giữ MFA và chuyển workflow10 |
| 11, optional disable | `DELETE /api/accounts/me/mfa/totp`; body `{"currentPassword":"<TEST_PASSWORD>"}` | `204`, revoke factor/recovery codes/sessions; chỉ làm với requiredByPolicy=false | **NEXT:** login lại; GET /api/accounts/me/mfa →200, enabled=false; chuyển workflow10 |

**Recent MFA:** regenerate, reset/setup, reset/confirm và disable yêu cầu MFA trong10 phút. Nếu `401 MFA_REAUTHENTICATION_REQUIRED`, reverify bằng OTP mới như bước6 rồi tiếp tục bước bị lỗi. Setup pending hết hạn15 phút thì setup lại; dùng factorId mới. OTP đã dùng không dùng lại ngay ở request tiếp theo.

Lưu recovery codes mới nhất ở nơi riêng; không đưa chúng/OTP/manualKey vào Git, screenshot chia sẻ hay báo cáo. **NEXT:** Authorize ADMIN_ACCESS để đọc permission catalog.

## Workflow 10 — Read Permission Catalog

Authorize **ADMIN_ACCESS** còn hợp lệ. Hai GET không body; scopeId để trống vì PLATFORM.

| Bước | Gọi | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- |
| 1 | `GET /api/permissions?scopeType=PLATFORM` | `200`, **catalog** các permission; xem code/isCustomAssignable/allowedScopes | **NEXT:** bước2 |
| 2 | `GET /api/accounts/me/permissions?scopeType=PLATFORM` | `200`, **quyền hiệu lực của chính account đang Authorize**, không phải catalog | **NEXT:** chuẩn bị TENANT_ID thật, workflow11 |

Catalog có permission không có nghĩa account khác cũng có quyền đó. Staff phải kiểm me/permissions bằng token của chính staff và đúng TENANT_ID.

## Workflow 11 — Create a Custom Tenant Role

Chỉ SYSTEM SUPER_ADMIN (mọi Tenant) và ASSOCIATION_ADMIN (Tenant của mình) được tạo/sửa/activate/deactivate CUSTOM role và PUT RolePermission. Association CUSTOM staff luôn bị từ chối các thao tác này, kể cả role cũ chứa iam.roles.manage/iam.role_permissions.manage. Hai permission này không được delegate vào CUSTOM role; PUT/grant/invitation chứa chúng trả403 PERMISSION_NOT_ASSIGNABLE. Authorized Association manager vẫn được quản lý staff assignment/invitation đúng TENANT/UNIT nếu có đủ scoped permissions và mọi quyền cần delegate; BUSINESS_OWNER không có quyền này.

Precondition: **TENANT_ID thật** từ Tenant/Membership test data. Chưa có → **BLOCKED: TENANT_ID**, dừng workflow11–13 phần tenant; không tự sinh UUID để giả làm tenant. Auth các bước sửa định nghĩa role: **SYSTEM SA/AA**, đã MFA và đúng phạm vi. Dùng role test mới, chưa được account khác sử dụng.

**11.1** **POST /api/roles**:

```json
{
  "code": "STAFF_TEST",
  "name": "Staff test",
  "description": "Swagger runbook test",
  "ownerScopeType": "TENANT",
  "ownerScopeId": "<TENANT_ID>"
}
```

Mong đợi **201**; copy `roleId` → ROLE_ID, `version` → VERSION. Nếu code đã tồn tại, dùng code test mới như STAFF_TEST_02 hoặc chỉ reuse role test đã xác minh; không sửa nhầm role thật.

**NEXT:** **GET /api/roles/{ROLE_ID}**, không body →200, cập nhật VERSION. **NEXT:** **GET /api/roles/{ROLE_ID}/permissions**, không body →200, role mới thường có `[]`. **NEXT:** chọn permission tenant.

**11.2** **GET /api/permissions?scopeType=TENANT&scopeId=<TENANT_ID>**, không body →**200**; xác nhận `iam.roles.read` có trong catalog, custom-assignable và được admin delegate. **NEXT:** **GET /api/roles/{ROLE_ID}** →200 để lấy VERSION mới nhất, rồi PUT dưới đây.

**11.3** **PUT /api/roles/{ROLE_ID}/permissions** (thay số0 bằng VERSION vừa GET):

```json
{ "version": 0, "permissionCodes": ["iam.roles.read"] }
```

Mong đợi **200**, thay VERSION bằng `version` trả về. **NEXT:** **GET /api/roles/{ROLE_ID}/permissions** →200, phải có iam.roles.read. **NEXT:** **GET /api/roles/{ROLE_ID}** →200, cập nhật VERSION để rename.

**11.4** **PATCH /api/roles/{ROLE_ID}**:

```json
{ "version": 0, "name": "Staff test renamed", "description": "Runbook role" }
```

Mong đợi **200**, cập nhật VERSION. **NEXT:** **GET /api/roles/{ROLE_ID}** →200, kiểm name/version; chuẩn bị deactivate.

**11.5** **POST /api/roles/{ROLE_ID}/deactivate**, body `{"version":0}` với version mới nhất →**200**. **NEXT:** **GET /api/roles/{ROLE_ID}** →200, status=INACTIVE; quyền từ role này không hiệu lực cho assignment nếu có. Lưu VERSION mới. **NEXT:** activate.

**11.6** **POST /api/roles/{ROLE_ID}/activate**, body `{"version":0}` thay version vừa GET →**200**. **NEXT:** **GET /api/roles/{ROLE_ID}** →200, status=ACTIVE; **GET /api/roles?ownerScopeType=TENANT&ownerScopeId=<TENANT_ID>&page=1&pageSize=20** →200, tìm ROLE_ID. GET không body. **NEXT:** workflow12.

## Workflow 12 — Role Assignment

Preconditions: ACCOUNT_ID là account test **ACTIVE + verified**, ROLE_ID là CUSTOM/ACTIVE của đúng TENANT_ID; admin có quyền grant/delegate. Chưa có account đạt điều kiện → **BLOCKED: TEST_ACCOUNT**. Không grant SYSTEM SUPER_ADMIN qua API này.

**12.1** Authorize ADMIN_ACCESS → **POST /api/role-assignments**:

```json
{
  "accountId": "<ACCOUNT_ID>",
  "roleId": "<ROLE_ID>",
  "targetScopeType": "TENANT",
  "targetScopeId": "<TENANT_ID>",
  "effectiveFrom": null,
  "expiresAt": null
}
```

Mong đợi **201**; lưu `assignmentId` → ASSIGNMENT_ID, `version` → VERSION của assignment. **NEXT:** admin gọi **GET /api/role-assignments?scopeType=TENANT&scopeId=<TENANT_ID>&accountId=<ACCOUNT_ID>&roleId=<ROLE_ID>&page=1&pageSize=20**, không body →200; kiểm row đúng ID, lấy `items[].version` của row đó.

**12.2** **POST /api/auth/login**, Auth: Không, body `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}` →200, hoàn tất MFA nếu có. Authorize **TEST_ACCESS**, không dùng token admin để kiểm quyền của staff.

**NEXT:** **GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=<TENANT_ID>**, không body →**200**; `permissions` chứa iam.roles.read. **NEXT:** **GET /api/roles?ownerScopeType=TENANT&ownerScopeId=<TENANT_ID>&page=1&pageSize=20**, không body →200. **NEXT:** revoke bằng admin.

**12.3** Đổi Authorize về **ADMIN_ACCESS**. Gọi lại list assignments ở12.1 →200, lấy VERSION mới nhất của ASSIGNMENT_ID. **NEXT:** **POST /api/role-assignments/{ASSIGNMENT_ID}/revoke**:

```json
{ "version": 0, "reason": "Runbook assignment complete" }
```

Mong đợi **200**, status=REVOKED, lưu version mới. **NEXT:** Authorize TEST_ACCESS còn sống → **GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=<TENANT_ID>** →200, quyền cấp qua role vừa revoke biến mất ngay, không cần login lại. Một account chỉ có một ACTIVE role; gọi GET roles cùng tenant →403 nếu không còn iam.roles.read. **NEXT:** Authorize ADMIN_ACCESS; workflow13.

## Workflow 13 — Access Invitation

Cần ROLE_ID CUSTOM/ACTIVE, TENANT_ID thật, inviter SA/AA/authorized Association manager có đủ scoped permissions; BUSINESS_OWNER không được invite. Có thể dùng TENANT với TENANT_ID thật và role owner TENANT, không trộn scope/tenant ID. Dùng email test mới, hoặc account có sẵn đúng email nhưng không có bất kỳ ACTIVE role assignment nào.

**13.1** **POST /api/access-invitations**, Auth: ADMIN:

```json
{
  "inviteeEmail": "<INVITEE_EMAIL>",
  "roleId": "<ROLE_ID>",
  "targetScopeType": "TENANT",
  "targetScopeId": "<TENANT_ID>"
}
```

Mong đợi **201**; lưu `invitationId` → INVITATION_ID, `version` → VERSION; response không có raw token.

**NEXT:** **GET /api/access-invitations/{INVITATION_ID}**, ADMIN, không body →200; cập nhật VERSION. **NEXT:** **GET /api/access-invitations?targetScopeType=TENANT&targetScopeId=<TENANT_ID>&page=1&pageSize=20**, ADMIN, không body →200, invitation có trong items.

**NEXT:** **BLOCKED: DELIVERY** nếu chưa có invitation delivery adapter. Local hiện chỉ warning, không gửi/capture token. Dừng accept/inspect tại đây; vẫn có thể quản lý resend/cancel ở13.4. Không lấy token_hash từ DB.

### 13.2 Path A — Invitee đã có account

Chỉ khi delivery đã đưa INVITE_TOKEN hợp lệ:

| Bước | Gọi | Auth; body | Mong đợi / lưu | NEXT |
| --- | --- | --- | --- | --- |
| 1 | `POST /api/access-invitations/inspect` | Không; `{"token":"<INVITE_TOKEN>"}` | `200`, valid=true, accountExists=true, email/role/scope đúng | **NEXT:** login đúng invitee |
| 2 | `POST /api/auth/login` | Không; `{"email":"<INVITEE_EMAIL>","password":"<INVITEE_PASSWORD>"}` | `200`, hoàn tất MFA theo workflow2 nếu cần, lưu token invitee | **NEXT:** Authorize invitee rồi bước3 |
| 3 | `POST /api/access-invitations/accept` | INVITEE; `{"token":"<INVITE_TOKEN>"}` | `200`, lưu assignmentId/accountId, accountCreated=false | **NEXT:** bước4 |
| 4 | `GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=<TENANT_ID>` | INVITEE; không body | `200`, quyền của role được cấp | **NEXT:** chuyển ADMIN_ACCESS; workflow14 hoặc cleanup invitation test |

Account pending/unverified phải hoàn tất verification trước khi login/accept; không đổi sang accept/register để nâng account có sẵn. Token và invitee email phải khớp.

### 13.3 Path B — Invitee chưa có account

**B1. POST /api/access-invitations/inspect**, Auth: Không, `{"token":"<INVITE_TOKEN>"}` →**200**, kiểm accountExists=false. **NEXT:** B2.

**B2. POST /api/access-invitations/accept/register**, Auth: Không:

```json
{
  "token": "<INVITE_TOKEN>",
  "password": "RunbookInvited42!",
  "displayName": "Disposable Invited Account",
  "phone": null
}
```

Mong đợi **201**, accountCreated=true; lưu `accountId`, `assignmentId`. Email lấy từ invitation, không thêm email vào body. **NEXT:** **POST /api/auth/login**, Auth: Không, `{"email":"<INVITEE_EMAIL>","password":"RunbookInvited42!"}` →200; xử lý MFA nếu có. **NEXT:** Authorize invitee → **GET /api/accounts/me** →200, rồi **GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=<TENANT_ID>** →200; cả hai GET không body. **NEXT:** giữ credential test riêng hoặc chuyển ADMIN_ACCESS để workflow14.

### 13.4 Resend / cancel — nhánh quản lý riêng

Chỉ dùng invitation test chưa accept; không resend/cancel rồi tiếp tục dùng token cũ ở13.2/13.3.

1. ADMIN gọi **GET /api/access-invitations/{INVITATION_ID}**, không body →200, lưu VERSION. Chờ cooldown mặc định5 phút. **NEXT:** resend.
2. **POST /api/access-invitations/{INVITATION_ID}/resend**, ADMIN, body `{"version":0}` thay0 bằng VERSION →**201**. Lưu **invitationId mới + version mới**; token cũ bị vô hiệu. **NEXT:** nếu delivery có sẵn, lấy INVITE_TOKEN mới rồi quay lại inspect; nếu không, vẫn `BLOCKED: DELIVERY`.
3. Để cleanup thay vì accept: **GET /api/access-invitations/{INVITATION_ID}** với ID mới →200, cập nhật VERSION; **NEXT:** **POST /api/access-invitations/{INVITATION_ID}/cancel**, ADMIN, `{"version":0}` thay version →**200**, CANCELLED. **NEXT:** workflow14.

Không lưu invitation/reset/verification token vào report, log hoặc screenshot công khai; ghi status/code/ID không bí mật để theo dõi.

## Workflow 14 — Admin Account Management

**Chỉ chọn disposable TEST ACCOUNT. Không lock/suspend/deactivate `tienanhhaha@gmail.com`. Không thử last-admin bằng cách phá admin duy nhất. DEACTIVATE PHẢI CUỐI CÙNG vì API hiện tại không phục hồi được.**

Auth cho mọi admin request: **ADMIN_ACCESS**. Login test luôn Auth: Không; body `{"email":"<TEST_EMAIL>","password":"<TEST_PASSWORD>"}`, xử lý MFA nếu200 có challenge. Giữ admin token và test token riêng để đổi Authorize khi kiểm JWT test.

**14.1** **GET /api/admin/accounts?page=1&pageSize=20**, không body →**200**; chọn account test từ `items`, lưu ACCOUNT_ID. **NEXT:** **GET /api/admin/accounts/{ACCOUNT_ID}**, không body →200; xác nhận email khác admin chung, `account.status=ACTIVE`, `account.emailVerified=true`, lấy **account.version → VERSION**.

**NEXT:** login test như body trên →200 và giữ TEST_ACCESS/TEST_REFRESH để kiểm revoke. Đổi lại Authorize ADMIN_ACCESS; GET detail lại lấy version rồi lock.

Body dùng cho lock/unlock/suspend/reactivate/deactivate, **mỗi lần thay0 bằng account.version mới nhất**:

```json
{ "version": 0, "reason": "Disposable account runbook test" }
```

| Bước | Gọi và kiểm tra theo thứ tự | Mong đợi / copy | NEXT |
| --- | --- | --- | --- |
| 2 — LOCK | ADMIN `POST /api/admin/accounts/{ACCOUNT_ID}/lock` với body trên | `200`, LOCKED; login test →403. TEST_ACCESS cũ gọi `GET /api/accounts/me` →401 | **NEXT:** Authorize ADMIN; GET detail →200 lấy account.version; bước3 |
| 3 — UNLOCK | ADMIN `POST /api/admin/accounts/{ACCOUNT_ID}/unlock` với version mới | `200`, ACTIVE; login test →200, MFA nếu cần, lấy token mới | **NEXT:** ADMIN GET detail →200 lấy version; bước4 |
| 4 — SUSPEND | ADMIN `POST /api/admin/accounts/{ACCOUNT_ID}/suspend` với version mới | `200`, SUSPENDED; login test →403; token test cũ →401 | **NEXT:** ADMIN GET detail →200 lấy version; bước5 |
| 5 — REACTIVATE | ADMIN `POST /api/admin/accounts/{ACCOUNT_ID}/reactivate` với version mới | `200`, ACTIVE; login test →200, hoàn tất MFA, giữ token mới | **NEXT:** bước6 bằng ADMIN |
| 6 — REVOKE SESSIONS | `POST /api/admin/accounts/{ACCOUNT_ID}/sessions/revoke`; body `{"reason":"Runbook revoke test sessions"}`, không cần version | `200`, xem revokedSessionCount. TEST_ACCESS vừa tạo gọi GET me →401; TEST_REFRESH gửi refresh →401 | **NEXT:** login test lại →200 nếu muốn xác nhận account vẫn active; rồi ADMIN GET detail →200 lấy version |
| 7 — DEACTIVATE, cuối cùng | ADMIN `POST /api/admin/accounts/{ACCOUNT_ID}/deactivate` với version mới và reason | `200`, DEACTIVATED; login test →403. Không có public API reactivate từ DEACTIVATED | **NEXT:** bước8 |
| 8 — Kiểm sau cùng | ADMIN `GET /api/admin/accounts/{ACCOUNT_ID}` rồi `GET /api/accounts/me` | Mỗi GET200; test account DEACTIVATED, account hiện tại vẫn là admin chung ACTIVE | **NEXT:** GET /health/ready →200; logout các session test còn sống ở workflow8 |

Ở các bước kiểm JWT, `GET /api/accounts/me` không body. Kiểm refresh dùng **POST /api/auth/refresh**, Auth: Không, `{"refreshToken":"<TEST_REFRESH>"}`. Mỗi lần kiểm xong phải **đổi Authorize lại ADMIN_ACCESS** trước admin request tiếp theo. Chỉ làm từng cặp lock→unlock, suspend→reactivate khi chưa sẵn sàng deactivate account test.

# Recommended Full Swagger Execution Order

Các workflow bên trên chứa body/copy/status/NEXT tương ứng. Gặp BLOCKED thì ghi lý do và chỉ bỏ qua nhánh phụ thuộc dữ liệu đó; không coi skipped step là PASS.

**PHASE A — Startup**

1. `GET /api/system/info` →200. **NEXT:** 2.
2. `GET /health` →200. **NEXT:** 3.
3. `GET /health/live` →200. **NEXT:** 4.
4. `GET /health/ready` →200. **NEXT:** 5;503 thì sửa DB/config trước.

**PHASE B — Authenticate SUPER_ADMIN**

5. `POST /api/auth/login` với LOGIN-DEMO. **NEXT:** 6 theo nhánh response.
6. Enrollment: `POST /api/auth/mfa/enroll/totp/setup` → `POST /api/auth/mfa/enroll/totp/confirm`; hoặc `POST /api/auth/mfa/verify`. TokenPair ngay thì bỏ qua. **NEXT:** 7.
7. Authorize access token thuần, lưu ADMIN_ACCESS. **NEXT:** 8.
8. `GET /api/accounts/me`. **NEXT:** 9.
9. `GET /api/accounts/me/permissions?scopeType=PLATFORM`. **NEXT:** 10.
10. `GET /api/admin/accounts?page=1&pageSize=20`. **NEXT:** 11.

**PHASE C — Safe self-service**

11. `GET /api/accounts/me`; chỉ `PATCH /api/accounts/me` nếu đã đổi sang disposable test account (workflow3). **NEXT:** 12.
12. `GET /api/accounts/me/sessions?page=1&pageSize=20`. **NEXT:** 13.
13. `GET /api/accounts/me/devices?page=1&pageSize=20`; muốn DELETE test session/device thì làm workflow3 sau khi có account test; không xóa session admin. **NEXT:** 14.

**PHASE D — Account lifecycle**

14. `POST /api/auth/register` account test mới. **NEXT:** 15.
15. Nếu có delivery: `POST /api/auth/verify-email`; có thể `POST /api/auth/resend-verification` trước. Thiếu delivery → BLOCKED; dùng verified test account có sẵn cho các bước sau hoặc bỏ qua chúng. **NEXT:** 16 nếu đã verified; nếu chưa có test account →21.
16. `POST /api/auth/login` test, MFA nếu cần; Authorize TEST_ACCESS. **NEXT:** 17.
17. `POST /api/auth/forgot-password` → delivery → `POST /api/auth/reset-password`, kiểm/login lại (workflow6); không có delivery thì dừng nhánh reset. **NEXT:** 18 nếu account test vẫn dùng được.
18. `POST /api/accounts/me/change-password`, kiểm revoke và login lại theo workflow4. **NEXT:** 19.
19. `POST /api/auth/refresh`, intentional reuse, kiểm GET me rồi login lại theo workflow7. **NEXT:** 20.
20. MFA tùy chọn: workflow9 (`GET /api/accounts/me/mfa` → setup/confirm → reverify/regenerate/reset/disable); sau đó `POST /api/auth/logout` và `POST /api/auth/logout-all` theo workflow8. **NEXT:** Authorize ADMIN_ACCESS còn hạn hoặc login/MFA lại, bước21.

**PHASE E — Authorization**

21. `GET /api/permissions?scopeType=PLATFORM` và `GET /api/accounts/me/permissions?scopeType=PLATFORM`. **NEXT:** 22 nếu có TENANT_ID thật; nếu thiếu → BLOCKED tenant flows, sang31 nếu có account test.
22. `POST /api/roles`; save ROLE_ID/version. **NEXT:** 23.
23. `GET /api/roles/{ROLE_ID}` → `PUT /api/roles/{ROLE_ID}/permissions` → `GET /api/roles/{ROLE_ID}/permissions`; rename/deactivate/activate theo workflow11, để role ACTIVE. **NEXT:** 24.
24. `POST /api/role-assignments` cho ACCOUNT_ID verified; `GET /api/role-assignments?scopeType=TENANT&scopeId=<TENANT_ID>&accountId=<ACCOUNT_ID>`. **NEXT:** 25.
25. Login test rồi `GET /api/accounts/me/permissions?scopeType=TENANT&scopeId=<TENANT_ID>`. **NEXT:** 26 bằng ADMIN.
26. `POST /api/role-assignments/{ASSIGNMENT_ID}/revoke`; kiểm effective permissions bằng TEST_ACCESS. **NEXT:** 27 bằng ADMIN.

**PHASE F — Invitation**

27. `POST /api/access-invitations` → `GET /api/access-invitations/{INVITATION_ID}` → list invitations (workflow13). **NEXT:** 28 nếu có token delivery; nếu không → BLOCKED: DELIVERY, dùng resend/cancel management hoặc sang31.
28. `POST /api/access-invitations/inspect`. **NEXT:** 29, chọn accountExists.
29. Existing: login đúng invitee → `POST /api/access-invitations/accept`; new: `POST /api/access-invitations/accept/register`. **NEXT:** 30.
30. `POST /api/auth/login` invited account, MFA nếu cần → `GET /api/accounts/me/permissions?scopeType=COMPANY&scopeId=<COMPANY_ID>`. **NEXT:** 31 bằng ADMIN.

**PHASE G — Admin lifecycle, chỉ account test**

31. `GET /api/admin/accounts/{ACCOUNT_ID}`, xác nhận đúng disposable account, lấy account.version. **NEXT:** 32.
32. `POST /api/admin/accounts/{ACCOUNT_ID}/lock` → kiểm login → GET detail/version → `POST /api/admin/accounts/{ACCOUNT_ID}/unlock` → login lại. **NEXT:** 33.
33. GET detail/version → `POST /api/admin/accounts/{ACCOUNT_ID}/suspend` → kiểm login → GET detail/version → `POST /api/admin/accounts/{ACCOUNT_ID}/reactivate` → login lại. **NEXT:** 34.
34. `POST /api/admin/accounts/{ACCOUNT_ID}/sessions/revoke`, kiểm JWT/refresh test. **NEXT:** 35 nếu muốn bỏ hẳn account test; nếu giữ account →36.
35. GET detail/version → `POST /api/admin/accounts/{ACCOUNT_ID}/deactivate` **cuối cùng, không thể phục hồi bằng public API**. **NEXT:** 36.

**PHASE H — Cleanup / verification**

36. ADMIN `GET /api/accounts/me` + `GET /api/admin/accounts/{ACCOUNT_ID}`: không làm hỏng admin, test account đúng trạng thái dự định. Cancel invitation test còn PENDING bằng `POST /api/access-invitations/{INVITATION_ID}/cancel` sau GET lấy version. **NEXT:** 37.
37. `GET /health/ready` →200. **NEXT:** 38.
38. `POST /api/auth/logout` cho session test còn sống; `POST /api/auth/logout-all` chỉ khi chủ động kết thúc mọi session của đúng test account. Session đã revoke/deactivate sẽ401 là dự kiến. **NEXT:** xóa token khỏi Swagger/local working values; ghi kết quả không có secret.

# If a Step Fails

| Status | Ý nghĩa thực tế / làm gì tiếp |
| --- | --- |
| 400 | Sai JSON/field/query/scope/password policy/token action hoặc thiếu version. Xem `code`, so body với checklist; GET version mới nếu cần. |
| 401 | Login sai credential; access/challenge hết hạn, sai loại, OTP/recovery sai/replayed, session revoked, hoặc recent MFA quá cũ. Xem `code`: login/MFA lại hoặc reverify bằng OTP mới; không refresh loop khi refresh đã invalid. |
| 403 | Thiếu permission/scope, account pending/locked/suspended/deactivated, device revoked, hoặc mandatory MFA không cho disable. Kiểm đúng actor, account state và scope; không retry cùng dữ liệu liên tục. |
| 404 | ID không tồn tại/ngoài quyền đọc, UUID path sai, hoặc pending MFA factor không thuộc account/hết hạn. Lấy ID đúng từ response mới; không đổi sang ID account khác để thử vượt quyền. |
| 409 | Trùng email/role/grant/invitation; version cũ, state transition sai, resend cooldown, last-admin/self-disable guard. GET lại resource/version; chọn đúng state hoặc đợi cooldown. |
| 413 | Body vượt request size limit16KiB ở controller cấu hình giới hạn. Giảm body; không tăng server limit chỉ để test. |
| 415 | Content-Type không hỗ trợ. Gửi JSON với `Content-Type: application/json`. |
| 423 | Login lockout tạm sau sai password nhiều lần; mặc định15 phút. Ngừng thử sai, chờ lockout hết; khác với account.status=LOCKED trả403. |
| 429 | Rate limit. Chờ window theo cấu hình, dùng Retry-After nếu response có; không gửi vòng lặp nhanh. |
| 503 | `/health/ready` báo DB/schema chưa sẵn sàng. Kiểm PostgreSQL, connection config và migration hiện hữu trước API tiếp theo. `/health`200 không giải quyết lỗi này. |

**NEXT sau khi xử lý:** chạy lại đúng bước lỗi, lấy các giá trị mới rồi mới sang bước kế tiếp. Ghi status/code/correlationId khi cần hỗ trợ; che mọi token, OTP, password và recovery code.

## Known current blockers và đối chiếu contract

- **BLOCKED: DELIVERY:** IAM runtime dùng `UnconfiguredAccountActionMessageSender` và `UnconfiguredAccessInvitationMessageSender`; không provider thật, không local capture endpoint. Verify/reset/inspect/accept cần raw token chỉ tiếp tục sau legitimate adapter. `CapturingSender` là test-only, không phải tính năng Swagger local.
- **BLOCKED: TEST_ACCOUNT:** register đơn thuần chưa tạo ACTIVE/verified account; thiếu delivery và không có verified test account thì dừng các workflow phụ thuộc nó. Không bypass verification bằng UPDATE DB.
- **BLOCKED: COMPANY_ID/TENANT_ID:** phải lấy ID thật từ service/dữ liệu test chủ sở hữu. Không tạo UUID giả trong IAM runbook.
- **BLOCKED: RELATIONSHIP:** UNIT→TENANT dùng `IScopeRelationshipValidator`; implementation hiện tại `UnverifiedScopeRelationshipValidator` trả false. Không giả định quan hệ dựa trên UUID.
- **SYSTEM role provisioning:** ordinary Swagger role/assignment API chỉ mutate CUSTOM; không có endpoint tự grant SYSTEM SUPER_ADMIN/ASSOCIATION_ADMIN/BUSINESS_OWNER.
- **Khác biệt với attachment:** attachment ghi HTTP direct/Gateway downstream; cấu hình hiện tại là HTTPS5100. Runbook theo code và checklist, Docker vẫn HTTP8080 bên trong.
- **Đối chiếu checklist:** chưa phát hiện khác biệt về endpoint/DTO/auth/MFA/version trong các workflow đã đối chiếu. Làm rõ `mfaChallengeToken` (response) → `challengeToken` (request), enrollment trả `tokens.*`, admin detail version là `account.version`.
- **Phạm vi kiểm chứng tài liệu:** đối chiếu toàn bộ checklist, controller/DTO, Swagger security config và delivery/relationship registrations. Không chạy manual API, không sửa implementation/schema/database/tests/port/credential, không stage/commit/push trong task này.

Tra ca lỗi/giá trị biên từng endpoint tại [IAM-SWAGGER-TEST-GUIDE.md](IAM-SWAGGER-TEST-GUIDE.md); runbook này chỉ dẫn thứ tự thực hiện.

## RBAC run order sau migration

1. Start IAM (workflow1), login Development SUPER_ADMIN và hoàn tất MFA (workflow2).
2. GET /api/permissions?scopeType=PLATFORM →200.
3. SUPER_ADMIN POST /api/roles ownerScopeType=TENANT, ownerScopeId=TENANT_ID thật →201 (workflow11); thử Tenant B cũng201. Không tạo PLATFORM custom role.
4. Trusted Platform/Tenant integration cấp ASSOCIATION_ADMIN @ TENANT cho account zero-role. Không có public Swagger SYSTEM grant; chưa có integration/test fixture thì dừng phần này. Login AA + MFA.
5. AA tạo own-Tenant role theo workflow11 →201; foreign Tenant →403/404. PUT permissions chỉ quyền ACTIVE/custom-assignable phù hợp.
6. AA tạo invitation TENANT/UNIT theo workflow13. UNIT chỉ chạy khi authoritative relationship adapter sẵn sàng; không giả UUID quan hệ.
7. Recipient nhận token qua delivery hợp lệ, account zero-role login/accept →200 hoặc accept/register →201; provider chưa cấu hình thì BLOCKED: DELIVERY, không lấy hash làm token.
8. GET /api/role-assignments?scopeType=TENANT&scopeId=TENANT_ID&accountId=ACCOUNT_ID&status=ACTIVE bằng AA →đúng một row.
9. Grant role thứ hai →409 ROLE_ALREADY_ASSIGNED. Invitation khác cho account đang có role cũng409; shared SUPER_ADMIN đang có role nên không được nhận staff role.
10. Trusted Company integration cấp BUSINESS_OWNER @ COMPANY cho một account zero-role khác; login, GET /api/accounts/me/permissions?scopeType=COMPANY&scopeId=COMPANY_ID →200 với COMPANY authority. Scope khác →rỗng.
11. BO POST /api/roles owner TENANT →403; owner COMPANY →400; staff assignment/invitation TENANT →403; invitation COMPANY →400. Business không có custom RBAC.
12. Trusted revoke BO rồi grant khác được phép; không tự revoke khi grant xung đột. App chỉ có một active role, không role switcher. MembershipInvitation nằm ở service Company & Membership.
## Kiểm tra CUSTOM staff và delivery

Dùng token CUSTOM staff: thử POST role, PATCH, activate/deactivate, PUT permissions trong Tenant đọc được →403, kể cả có mapping cũ. Staff đọc role hoặc quản lý assignment/invitation chỉ khi đủ delegated scope/permissions; không thử cấp hai quyền quản lý định nghĩa role vào CUSTOM.

**Current runtime: SMTP / Notification delivery NOT CONFIGURED / NOT VERIFIED.** Notification chưa triển khai delivery/configuration flow. Kiến trúc tương lai: SUPER_ADMIN cấu hình Platform SMTP operational values lúc runtime; Notification lưu mutable email configuration và có thể lưu SMTP credential được mã hóa at rest trong notification_db. Encryption/master key luôn nằm ngoài database và source code. Notification sở hữu email template/provider/delivery. IAM tiếp tục sở hữu action-token purpose/expiry/single-use/invalidation và credential-reset authority; không chuyển quyền reset credential cho Notification. Đây là kiến trúc dự kiến, không phải tính năng đã triển khai/kiểm chứng.
