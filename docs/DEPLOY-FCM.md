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

## Khi có VPS: bật bằng GitHub Actions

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
