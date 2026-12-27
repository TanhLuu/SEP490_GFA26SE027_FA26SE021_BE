# Bật FCM cho Mobile Android

FCM chỉ dùng cho BUSINESS_OWNER trên Android. Web không cần Firebase. Chưa có file cấu hình thì app và BE vẫn chạy, chuông SignalR/polling vẫn hoạt động.

## 1. Hai file cần lấy

Tạo **một Firebase project**, thêm Android app với package name:

```text
vn.bizconnect.bizconnect_mobile
```

- Tải `google-services.json`, đặt tại repo Mobile: `android/app/google-services.json`.
- Trong Firebase Console → Project settings → Service accounts → Generate new private key: lưu service account JSON **ngoài mọi repo**, chỉ máy chạy Notification được đọc. Không đưa file này vào Android.
- Bật Firebase Cloud Messaging HTTP v1 API trong Firebase/Google Cloud Console nếu chưa bật.

Không cần Firebase Authentication, APNs hoặc VAPID cho phạm vi Android này. Giữ đăng nhập IAM hiện tại. SDK hiện dùng FID (`register/onRegistered/unregister`), không dùng API token cũ đã deprecated.

## 2. Cấu hình Notification BE

Firebase chỉ cấu hình phía máy chủ bằng các biến bên dưới (hoặc `Push:Fcm:CredentialsPath` trỏ tới file JSON tài khoản dịch vụ); không có màn hình SA và không lưu khóa trong DB. Xem [hướng dẫn ngắn](CAU-HINH-FCM.md).

Mở PowerShell tại thư mục gốc repo BE. Đường dẫn dưới đây là ví dụ, thay bằng file của bạn:

```powershell
$env:Push__Fcm__Enabled = 'true'
$env:Push__Fcm__ProjectId = 'PROJECT_ID_TRONG_FIREBASE'
$env:GOOGLE_APPLICATION_CREDENTIALS = 'C:\BizConnectSecrets\firebase-admin.json'
$env:Push__Fcm__DataProtectionKeysPath = 'C:\BizConnectSecrets\notification-push-keys'

dotnet run --project services/notification-service/src/BizConnect.Notification.API/BizConnect.Notification.API.csproj
```

Tạo thư mục secrets/keys và giới hạn quyền đọc cho tài khoản chạy service. Biến môi trường chỉ áp dụng cho tiến trình mở từ PowerShell này. Nếu chạy Visual Studio hoặc Docker, đặt cùng các biến cho chính tiến trình/container đó. Docker cần mount credential và thư mục keys bền vững. Không sửa/ghi private key vào appsettings, Git hoặc gửi lên chat.

`ProjectId` phải cùng project với `google-services.json`. Cấu hình thay đổi cần restart Notification. Mặc định `Push:Fcm:Enabled=false` nên không gọi Google. `MessageLifetimeMinutes` mặc định 1440, `MaxAttempts` mặc định 8. Thư mục Data Protection keys phải giữ lại khi restart/deploy để BE giải mã FID đã lưu. Không đưa thư mục này vào Git; bảo vệ bằng quyền truy cập/volume của server.

## 3. Chạy Mobile

Trong repo Mobile:

```powershell
flutter pub get
flutter run --dart-define=API_GATEWAY_URL=https://DIA_CHI_GATEWAY
```

Cần build lại sau khi thêm/đổi `google-services.json`. Gradle tự áp dụng Google Services plugin khi có file; thiếu file vẫn build được với push không khả dụng. Nếu muốn tắt hẳn trên bản build: thêm `--dart-define=FCM_ENABLED=false`.

Dùng điện thoại Android có Google Play services hoặc emulator Google Play/Google APIs. Android 13+ cần cấp quyền thông báo. Đăng nhập Business: lần đầu trên máy, app tự hỏi quyền một lần → chọn **Cho phép**. Bật/tắt lại ở trang **Thông báo**. Câu hỏi và nút chỉ xuất hiện khi Firebase và BE hỗ trợ push.

## 4. Kiểm tra sau khi có credential

1. Bật cấu hình BE, restart Notification và chạy lại APK đã có JSON.
2. Đăng nhập Business, cho phép thông báo khi Android hỏi.
3. Để app chạy nền. Dùng nghiệp vụ đang tạo thông báo trong hệ thống, ví dụ AA mở khảo sát đúng đối tượng hoặc xuất bản sự kiện cho hội viên ACTIVE.
4. Điện thoại hiện thông báo BizConnect. Bấm vào: app tải thông báo của đúng tài khoản rồi mở trang tương ứng.
5. Khi app đang mở: inbox/badge cập nhật, không tạo thêm popup hệ thống cạnh SignalR.
6. Tắt thông báo hoặc đăng xuất: thiết bị được thu hồi. Đăng xuất mọi nơi sẽ thu hồi mọi thiết bị của tài khoản. Đăng xuất máy này từ một máy khác (**Tài khoản → Phiên & thiết bị**): sau vài giây máy này ngừng nhận thông báo dù app đang đóng.

Push chỉ được tạo cho thông báo mới sau khi bật BE và đăng ký thiết bị, không gửi lại toàn bộ lịch sử. Tin nhắn B2B cũng có push: máy người nhận báo sau vài giây, chỉ hiện tên doanh nghiệp gửi, không hiện nội dung tin.

## 5. DB và kiểm tra

Dùng lại `device_token`, `outbox_message`, `notification_recipient` (bảng `notification_preference` đã bỏ ngày 10/11/2026 vì không có API ghi); migration `RememberPushDeviceSession` thêm cột `session_id` vào `device_token`. FID được mã hóa; push mang tiêu đề, nội dung của thông báo trong ứng dụng và mã để app đọc lại qua API, không mang nội dung chat. Lịch sử gửi/retry nằm ở outbox, mã lỗi được làm sạch. FCM là kênh bổ sung, inbox DB là nguồn lịch sử chính.

Khi chưa có JSON/credential: có thể build, test logic và kiểm tra API bằng fake; chưa xác nhận được Google chấp nhận credential hoặc điện thoại nhận push thật.

Tài liệu chính thức: https://firebase.google.com/docs/cloud-messaging/flutter/get-started và https://firebase.google.com/docs/admin/setup

## Nếu build Android báo lỗi incremental cache Kotlin trên Windows

Máy kiểm tra đã build APK debug thành công bằng lệnh dưới đây, không sửa cấu hình Gradle toàn cục:

```powershell
flutter build apk --debug --no-android-gradle-daemon --android-project-arg=kotlin.incremental=false --android-project-arg=kotlin.compiler.execution.strategy=in-process --dart-define=API_GATEWAY_URL=https://DIA_CHI_GATEWAY
```

Có thể cần khai báo ANDROID_HOME theo nơi cài Android SDK của từng máy. SDK firebase_core hiện có cảnh báo chuyển đổi Kotlin Gradle Plugin, nhưng APK hiện tại build được; không tự sửa mã package trong Pub cache.
