# Cấu hình thông báo Firebase cho Android

FCM dùng cho Business trên Mobile Android. Không cần thêm SHA để nhận thông báo. Web tiếp tục dùng chuông thông báo hiện có.

## Cấu hình trên Web SA

Sau khi cập nhật code, áp migration `20261016112551_ManagedFirebaseConfiguration` rồi restart Notification một lần. DB local máy hiện tại đã được áp migration này.

1. Đăng nhập SA → **Thông báo → Cấu hình Firebase** (`/admin/notifications/firebase`).
2. Chọn **Nhập file JSON tài khoản dịch vụ** — file Firebase Admin SDK, không phải `google-services.json`.
3. Project ID, email và khóa riêng được đọc tự động; khóa không hiện lại trên màn hình.
4. Chọn bật/tắt gửi thông báo Android → **Lưu cấu hình**.
5. Bấm **Kiểm tra kết nối**. Đây là FCM `validate_only`, không gửi thông báo thật.

Cấu hình DB được ưu tiên hơn biến môi trường, kể cả khi tắt. Những lần lưu sau có hiệu lực với các lần gửi tiếp theo, không cần restart. Khi chưa lưu DB, cấu hình máy chủ bên dưới vẫn được dùng để tương thích.

Khóa Firebase trong DB được mã hóa bằng Data Protection. Phải giữ key ring tại `Push:Fcm:DataProtectionKeysPath` bên ngoài DB/repo; sao chép đúng key ring khi chuyển máy/VPS. Không chia sẻ key ring hoặc service account JSON công khai. Đổi Firebase project sẽ thu hồi đăng ký thiết bị Android cũ; cần thay `google-services.json`, build lại app và bật nhận thông báo lại.

## Cấu hình máy chủ dự phòng hiện có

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
2. Vào **Thông báo**, bật nhận thông báo trên thiết bị rồi cho phép quyền Android.
3. Đưa app xuống nền. AA mở khảo sát hoặc công bố sự kiện mà Business đủ điều kiện nhận.
4. Kiểm tra thông báo BizConnect trên điện thoại và bấm để mở nội dung.

Chỉ gửi push cho thông báo mới sau khi thiết bị đã đăng ký. Khi app đang mở, kiểm tra inbox/chuông; không chờ thêm popup hệ thống. Chat B2B chưa có luồng gửi thông báo qua Notification nên chưa có push chat.

## Lưu ý

- Không đưa khóa Backend lên Git hoặc gửi nội dung khóa qua chat. JSON Mobile và khóa Backend có vai trò khác nhau.
- Trang quản trị dùng bảng `fcm_configuration`, thêm bởi migration `ManagedFirebaseConfiguration`.
- User-secrets chỉ dùng Development. Server/Docker dùng secret mount hoặc danh tính dịch vụ cùng các biến `Push__Fcm__Enabled`, `Push__Fcm__ProjectId`, `Push__Fcm__DataProtectionKeysPath`, `GOOGLE_APPLICATION_CREDENTIALS`.
- Chưa có điện thoại/emulator kết nối nên chưa xác nhận nhận push thực tế trên thiết bị.
- Nếu build gặp lỗi Kotlin incremental cache trên Windows, xem [hướng dẫn chi tiết](FCM-MOBILE-ANDROID.md).
