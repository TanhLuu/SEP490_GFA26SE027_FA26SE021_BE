# Cấu hình thông báo Firebase cho Android

FCM dùng cho Business trên Mobile Android. Không cần thêm SHA để nhận thông báo. Web tiếp tục dùng chuông thông báo hiện có.

## Firebase chỉ cấu hình phía máy chủ

Không có màn hình SA để nhập khóa Firebase. Notification đọc cấu hình `Push:Fcm` khi khởi động:

| Khóa | Ý nghĩa |
|---|---|
| `Push:Fcm:Enabled` | Bật/tắt gửi thông báo Android |
| `Push:Fcm:ProjectId` | Firebase project, phải trùng `project_id` trong file khóa và `google-services.json` của Mobile |
| `Push:Fcm:CredentialsPath` | Đường dẫn file JSON tài khoản dịch vụ (Firebase Admin SDK). Để trống thì dùng `GOOGLE_APPLICATION_CREDENTIALS` |
| `Push:Fcm:DataProtectionKeysPath` | Key ring mã hóa token thiết bị, giữ cố định giữa các lần chạy |

Đổi cấu hình thì restart Notification. Khóa không lưu trong DB; migration `DropFcmConfiguration` xóa bảng `fcm_configuration` cũ.
Đổi Firebase project sẽ làm đăng ký thiết bị Android cũ hết tác dụng; cần thay `google-services.json`, build lại app và bật nhận thông báo lại.

## Cấu hình hiện có trên máy local

- Firebase project: `fir-prj-ee2cb`.
- Mobile: `android/app/google-services.json` đã được đặt đúng chỗ.
- Khóa Backend: `%LOCALAPPDATA%\BizConnect\Firebase\firebase-admin.json`, nằm ngoài repo.
- Notification: đã bật FCM bằng **user-secrets Development**; biến môi trường người dùng trỏ đến file khóa.
- Khóa mã hóa thiết bị: `%LOCALAPPDATA%\BizConnect\Firebase\notification-push-keys`. Giữ thư mục này khi khởi động lại.
- Google đã chấp nhận yêu cầu kiểm tra FCM `validate_only`; kiểm tra này **không gửi thông báo**.

**Đóng rồi mở lại Visual Studio/VS Code/terminal** để nhận biến môi trường mới, sau đó chạy lại Notification Service ở môi trường **Development**. Chỉ chạy một bản service để tránh trùng cổng.

## Cấu hình trên máy teammate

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

## Chạy và thử trên Mobile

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

## Lưu ý

- Không đưa khóa Backend lên Git hoặc gửi nội dung khóa qua chat. JSON Mobile và khóa Backend có vai trò khác nhau.
- User-secrets chỉ dùng Development. Docker: đặt file JSON vào `deploy/firebase/` (hoặc thư mục `FIREBASE_CREDENTIALS_DIR`), đặt `FCM_ENABLED=true`, `FCM_PROJECT_ID`, và `FIREBASE_CREDENTIALS_FILE` nếu tên file khác `firebase-admin.json`. Thư mục này đã nằm trong `.gitignore`.
- Với entry point demo/GHCR ở gốc repo, dùng `compose.fcm.yml` theo [hướng dẫn FCM cho GHCR](DEPLOY-FCM.md); cấu hình này bật FCM sau khi nạp environment snapshot đang tắt FCM.
- Chưa có điện thoại/emulator kết nối nên chưa xác nhận nhận push thực tế trên thiết bị.
- Nếu build gặp lỗi Kotlin incremental cache trên Windows, xem [hướng dẫn chi tiết](FCM-MOBILE-ANDROID.md).
