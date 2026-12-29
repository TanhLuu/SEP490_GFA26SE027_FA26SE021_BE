# Thông báo đẩy Firebase (FCM) cho Android

FCM chỉ dùng cho Business trên Mobile Android. Web dùng chuông thông báo sẵn có, không cần Firebase. Chưa cấu hình Firebase thì app và Backend vẫn chạy, chỉ không có thông báo đẩy.

| Bạn cần | Đọc mục |
|---|---|
| Lấy hai file từ Firebase | 1 |
| Chạy trên máy dev | 2, 3, 4 |
| Chạy bằng Docker/GHCR | 5 |
| Bật trên VPS | 6 |

## 1. Hai file cần lấy

Tạo **một Firebase project**, thêm Android app với package name `vn.bizconnect.bizconnect_mobile`.

- Tải `google-services.json`, đặt tại repo Mobile: `android/app/google-services.json`.
- Firebase Console → Project settings → Service accounts → Generate new private key: lưu file JSON **ngoài mọi repo**, chỉ máy chạy Notification được đọc. Không đưa file này vào Android.
- Bật Firebase Cloud Messaging HTTP v1 API nếu chưa bật.

Hai file phải cùng một project. Không cần thêm SHA, Firebase Authentication, APNs hay VAPID. Không đưa khóa Backend lên Git hoặc gửi qua chat.

## 2. Cấu hình phía máy chủ

Không có màn hình SA để nhập khóa Firebase. Notification đọc cấu hình `Push:Fcm` khi khởi động:

| Khóa | Ý nghĩa |
|---|---|
| `Push:Fcm:Enabled` | Bật/tắt gửi thông báo Android |
| `Push:Fcm:ProjectId` | Firebase project, phải trùng `project_id` trong file khóa và `google-services.json` của Mobile |
| `Push:Fcm:CredentialsPath` | Đường dẫn file JSON tài khoản dịch vụ (Firebase Admin SDK). Để trống thì dùng `GOOGLE_APPLICATION_CREDENTIALS` |
| `Push:Fcm:DataProtectionKeysPath` | Key ring mã hóa token thiết bị, giữ cố định giữa các lần chạy |

Đổi cấu hình thì restart Notification. Khóa không lưu trong DB; migration `DropFcmConfiguration` xóa bảng `fcm_configuration` cũ.
Đổi Firebase project sẽ làm đăng ký thiết bị Android cũ hết tác dụng; cần thay `google-services.json`, build lại app và bật nhận thông báo lại.

Mặc định `Push:Fcm:Enabled=false` nên không gọi Google. `MessageLifetimeMinutes` mặc định 1440, `MaxAttempts` mặc định 8. Phải giữ thư mục Data Protection keys khi restart hoặc deploy, nếu không Backend không giải mã được mã thiết bị đã lưu.

## 3. Cấu hình trên máy dev

1. Đặt file Firebase Android vào repo Mobile: `android/app/google-services.json`.
2. Đặt file service account Backend vào `%LOCALAPPDATA%\BizConnect\Firebase\firebase-admin.json`. Không đặt file này vào Mobile hoặc repo.
3. Mở PowerShell ở **thư mục gốc repo BE**, chạy:

```powershell
$notificationProject = 'services/notification-service/src/BizConnect.Notification.API/BizConnect.Notification.API.csproj'
if (!(Test-Path $notificationProject)) { throw 'Hãy mở PowerShell tại thư mục gốc repo BE.' }

$firebaseRoot = Join-Path $env:LOCALAPPDATA 'BizConnect\Firebase'
$credentialPath = Join-Path $firebaseRoot 'firebase-admin.json'
if (!(Test-Path $credentialPath)) { throw 'Chưa đặt file khóa Backend đúng vị trí.' }
$firebaseProjectId = (Get-Content $credentialPath -Raw | ConvertFrom-Json).project_id
$pushKeysPath = Join-Path $firebaseRoot 'notification-push-keys'
New-Item -ItemType Directory -Force $pushKeysPath | Out-Null

$operatorIdentity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
& icacls.exe $firebaseRoot /inheritance:r /grant:r "${operatorIdentity}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F'
if ($LASTEXITCODE -ne 0) { throw 'Không đặt được quyền thư mục khóa.' }

[Environment]::SetEnvironmentVariable('GOOGLE_APPLICATION_CREDENTIALS', $credentialPath, 'User')
$env:GOOGLE_APPLICATION_CREDENTIALS = $credentialPath

@{
    'Push:Fcm:Enabled' = 'true'
    'Push:Fcm:ProjectId' = $firebaseProjectId
    'Push:Fcm:DataProtectionKeysPath' = $pushKeysPath
    'Push:Fcm:CredentialsPath' = $credentialPath
} | ConvertTo-Json -Compress | dotnet user-secrets set --project $notificationProject
if ($LASTEXITCODE -ne 0) { throw 'Không lưu được cấu hình Notification.' }

dotnet run --project $notificationProject --launch-profile https
```

Hai file JSON phải cùng Firebase project; Android package phải là `vn.bizconnect.bizconnect_mobile`. Nếu chạy service bằng Visual Studio, mở lại Visual Studio sau bước trên. Không cần nhập khóa vào appsettings. Các cấu hình DB/email/IAM vẫn dùng cấu hình BE hiện có.

User-secrets chỉ dùng cho môi trường Development.

## 4. Chạy và thử trên Mobile

Build lại app sau khi thêm JSON. Trong repo Mobile:

```powershell
flutter pub get
# Android emulator, Gateway chạy bằng launch profile http (cổng 5001):
flutter run --dart-define=API_GATEWAY_URL=http://10.0.2.2:5001
```

Điện thoại thật dùng địa chỉ LAN/HTTPS của Gateway thay cho `10.0.2.2`. Thiết bị cần Google Play services; Android 13 trở lên cần cho phép thông báo.

1. Chạy các service liên quan và Gateway; đăng nhập Business trên Mobile.
2. Lần đăng nhập đầu tiên trên máy, app hỏi quyền thông báo: chọn **Cho phép**. Có thể bật/tắt lại ở trang **Thông báo**.
3. Đưa app xuống nền. AA mở khảo sát hoặc công bố sự kiện mà Business đủ điều kiện nhận.
4. Kiểm tra thông báo BizConnect trên điện thoại và bấm để mở nội dung.

Chỉ gửi push cho thông báo mới sau khi thiết bị đã đăng ký. Khi app đang mở, kiểm tra inbox/chuông; không chờ thêm popup hệ thống. Tin nhắn B2B cũng có push, chỉ hiện tên doanh nghiệp gửi.

- Muốn tắt hẳn push trên một bản build: thêm `--dart-define=FCM_ENABLED=false`.
- Tắt thông báo hoặc đăng xuất thì thiết bị được thu hồi. Đăng xuất máy này từ một máy khác (**Tài khoản → Phiên & thiết bị**): sau vài giây máy này ngừng nhận thông báo dù app đang đóng.

### Nếu build Android báo lỗi incremental cache Kotlin trên Windows

Máy kiểm tra đã build APK debug thành công bằng lệnh dưới đây, không sửa cấu hình Gradle toàn cục:

```powershell
flutter build apk --debug --no-android-gradle-daemon --android-project-arg=kotlin.incremental=false --android-project-arg=kotlin.compiler.execution.strategy=in-process --dart-define=API_GATEWAY_URL=https://DIA_CHI_GATEWAY
```

Có thể cần khai báo ANDROID_HOME theo nơi cài Android SDK của từng máy. SDK firebase_core hiện có cảnh báo chuyển đổi Kotlin Gradle Plugin, nhưng APK hiện tại build được; không tự sửa mã package trong Pub cache.

## 5. Chạy bằng Docker trên máy của bạn

Image service đã có Firebase Admin SDK. Key được nạp khi container chạy, nằm ngoài
image GHCR. Từ thư mục gốc repo BE, tạo cấu hình local bằng Python 3.12:

```powershell
python deploy/fcm/prepare.py deploy/.secrets/firebase --credentials-file "C:\đường-dẫn\firebase-admin.json" --project-id fir-prj-ee2cb
```

Hai file `deploy/.secrets/firebase/firebase-admin.json` và `fcm.env` được Git-ignore
và Docker-ignore bởi quy tắc `.secrets` hiện có. Không commit hoặc upload chúng lên
GitHub. Trên Linux, cho phép user `app` trong image đọc file key được bind mount:

```bash
chmod 700 deploy/.secrets/firebase
chmod 644 deploy/.secrets/firebase/firebase-admin.json
```

Directory 700 giữ file riêng trên host; file được bind mount riêng và chỉ đọc trong
container. Docker Desktop trên Windows không cần lệnh `chmod` này.

Đăng nhập GHCR theo quy trình demo hiện có, rồi chạy entry point FCM:

```bash
docker compose -f compose.fcm.yml up -d
```

Nếu stack đã chạy và chỉ cần bật FCM cho Notification Service:

```bash
docker compose -f compose.fcm.yml up -d --no-deps --wait notification-service
```

Entry point này áp dụng FCM **sau** environment snapshot đang tắt FCM, mount key
chỉ đọc và giữ volume `demo-push-keys` để giải mã device token. Project Docker và
volume DB giống `compose.yml`. Dùng `compose.fcm.yml` cho các lần khởi động/cập nhật
tiếp theo; entry point cũ `compose.yml` vẫn dùng snapshot tắt FCM.

Đăng nhập Mobile để đăng ký device token thuộc cùng Firebase project, rồi kiểm tra
thông báo theo mục 4.

## 6. Bật trên VPS bằng GitHub Actions

Trong repo BE trên GitHub, **Settings → Secrets and variables → Actions** cần hai giá trị:

| Loại | Name | Giá trị |
| --- | --- | --- |
| Secret | `FIREBASE_SERVICE_ACCOUNT_JSON` | Toàn bộ Firebase Admin service-account JSON |
| Variable | `FCM_PROJECT_ID` | `fir-prj-ee2cb`, phải trùng `project_id` trong JSON và Mobile |

Workflow **Deploy FCM to VPS** lấy key trong GitHub Secrets, gửi lên VPS qua SSH rồi bật
FCM cho Notification Service. Workflow chỉ chạy khi bấm **Run workflow**.

Workflow dùng chung khóa SSH với **Deploy VPS** (`VPS_DEPLOY_SSH_KEY`). Khóa này **chỉ chạy được
một script** trên VPS (`deploy/vps/remote-deploy.sh`, dùng `restrict,command=` của OpenSSH): không
mở shell, không chạy lệnh khác, không chuyển cổng. Script nhận key qua stdin rồi gọi
`deploy/fcm/remote.sh`: kiểm tra bằng `prepare.py`, ghi `deploy/.secrets/firebase`, đặt
`COMPOSE_FILE` trong `.env` gốc trỏ tới `compose.fcm.yml` rồi chỉ tạo lại `notification-service`.
Nhờ `COMPOSE_FILE`, `deploy.sh` và cron về sau vẫn giữ FCM bật. Script không in nội dung key.

### Các bước

1. **Deploy VPS** đã chạy được (đã có `VPS_DEPLOY_SSH_KEY`, `VPS_SSH_KNOWN_HOSTS`, `VPS_SSH_TARGET`;
   nếu chưa, chạy `bash deploy/vps/authorize-deploy.sh <ip-public>` trên VPS). Không cần khóa riêng cho FCM.
2. **Actions → Deploy FCM to VPS → Run workflow**. Thành công khi bước cuối in `fcm=enabled`.

Khi đổi VPS: cập nhật ba giá trị SSH ở bước 1 rồi chạy lại bước 2. Hai giá trị Firebase không phải đổi.

### Xem trạng thái hoặc tắt

```bash
bash deploy/fcm/remote.sh status        # compose_file, credential, fcm=enabled|disabled
```

Không cần vào VPS: mỗi lần **Deploy VPS** chạy (hoặc chọn `action=status`), phần trạng thái cũng in các dòng này.

`compose_file` in tên file mà `COMPOSE_FILE` trong `.env` đang trỏ tới, kèm `(fcm configured)`
nếu cấu hình đó bật FCM. Nếu `COMPOSE_FILE` đã trỏ tới một cấu hình bật FCM (ví dụ file
runtime riêng có thêm proxy Tailscale cho model AI), `install` và workflow **giữ nguyên** dòng
đó, chỉ cập nhật key rồi tạo lại `notification-service`. Nếu file riêng đó đang tắt FCM, script
**dừng và báo** để người vận hành tự thêm `deploy/compose.fcm.yml` vào file, vì đổi sang
`compose.fcm.yml` sẽ làm mất các service riêng. Chỉ khi chưa có `COMPOSE_FILE` hoặc đang dùng
`compose.yml` của repo, script mới trỏ `COMPOSE_FILE` tới `compose.fcm.yml`.

Nếu VPS từng cấp khóa riêng cho FCM: xóa dòng có `bizconnect-github-fcm` trong `~/.ssh/authorized_keys`.
Tắt FCM: xóa dòng `COMPOSE_FILE=` trong `.env`, rồi `docker compose up -d --no-deps notification-service`.

### Bật tay, không qua GitHub

Chép key lên VPS bằng `scp`, rồi trên VPS:
`bash deploy/fcm/remote.sh install fir-prj-ee2cb < /đường/dẫn/firebase.json` và xóa file đã chép.

## 7. Dữ liệu

Dùng lại `device_token`, `outbox_message`, `notification_recipient` (bảng `notification_preference` đã bỏ ngày 10/11/2026 vì không có API ghi); migration `RememberPushDeviceSession` thêm cột `session_id` vào `device_token`. FID được mã hóa; push mang tiêu đề, nội dung của thông báo trong ứng dụng và mã để app đọc lại qua API, không mang nội dung chat. Lịch sử gửi/retry nằm ở outbox, mã lỗi được làm sạch. FCM là kênh bổ sung, inbox DB là nguồn lịch sử chính.

Tài liệu chính thức: [FCM cho Flutter](https://firebase.google.com/docs/cloud-messaging/flutter/get-started), [Firebase Admin SDK](https://firebase.google.com/docs/admin/setup).
