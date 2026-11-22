# FCM khi chạy BE từ GHCR

Chưa cần VPS để tạo image GHCR hoặc kiểm tra cấu hình Firebase. Trong repo BE trên
GitHub, **Settings → Secrets and variables → Actions** chỉ cần hai giá trị:

| Loại | Name | Giá trị |
| --- | --- | --- |
| Secret | `FIREBASE_SERVICE_ACCOUNT_JSON` | Toàn bộ Firebase Admin service-account JSON |
| Variable | `FCM_PROJECT_ID` | `fir-prj-ee2cb`, phải trùng `project_id` trong JSON và Mobile |

Workflow **Check FCM Configuration** kiểm tra cấu trúc JSON, các trường tài khoản
dịch vụ và project ID. Workflow chạy khi push thay đổi cấu hình FCM; sau khi có trên
default branch, có thể chọn **Actions → Check FCM Configuration → Run workflow**.
Kết quả xanh xác nhận cấu hình hợp lệ về cấu trúc, chưa xác nhận quyền gửi của Google
hoặc thông báo đã đến điện thoại. Workflow không ghi key ra file hay artifact.

## Chạy Docker trên máy của bạn

Image service đã có Firebase Admin SDK. Key được nạp khi container chạy, nằm ngoài
image GHCR. Từ thư mục gốc repo BE, tạo cấu hình local bằng Python 3.12:

```powershell
python deploy/fcm/prepare.py deploy/.secrets/firebase --credentials-file "C:\Users\luuan\Downloads\fir-prj-ee2cb-firebase-adminsdk-fbsvc-900994130a.json" --project-id fir-prj-ee2cb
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
luồng thông báo hiện có. Xem hướng dẫn [FCM Android](CAU-HINH-FCM.md).

## Khi có VPS

Copy riêng Firebase Admin key đến thư mục runtime trên VPS, chạy lại lệnh chuẩn bị
cấu hình bằng đường dẫn Linux và dùng `compose.fcm.yml`. Chỉ cần cấu hình SSH trong
GitHub nếu sau này muốn GitHub Actions tự deploy lên VPS.
