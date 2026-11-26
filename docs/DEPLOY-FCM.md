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

Khóa SSH của workflow **chỉ chạy được một script** trên VPS (`deploy/fcm/remote.sh`,
dùng `restrict,command=` của OpenSSH): không mở shell, không chạy lệnh khác, không
chuyển cổng. Script nhận key qua stdin, kiểm tra bằng `prepare.py`, ghi
`deploy/.secrets/firebase`, đặt `COMPOSE_FILE` trong `.env` gốc trỏ tới `compose.fcm.yml`
rồi chỉ tạo lại `notification-service`. Nhờ `COMPOSE_FILE`, `deploy.sh` và cron về sau
vẫn giữ FCM bật. Script không in nội dung key.

### Lần đầu trên mỗi VPS (khoảng 5 phút)

1. Trên VPS, trong thư mục repo BE, đã `git pull` bản có `deploy/fcm/authorize-github.sh`:

   ```bash
   bash deploy/fcm/authorize-github.sh
   ```

   Nếu VPS có nhiều IP hoặc chạy sau NAT, truyền IP public:
   `bash deploy/fcm/authorize-github.sh 203.0.113.10`.

2. Script in 3 mục. Tạo đúng tên trong **Settings → Secrets and variables → Actions**:

   | Tab | Name | Giá trị |
   | --- | --- | --- |
   | Secrets | `VPS_SSH_KEY` | Khối `-----BEGIN OPENSSH PRIVATE KEY-----` … `END …`, chép nguyên văn |
   | Secrets | `VPS_SSH_KNOWN_HOSTS` | Một dòng `<ip> ssh-ed25519 AAAA…` |
   | Variables | `VPS_SSH_TARGET` | Ví dụ `root@203.0.113.10` |
   | Variables | `VPS_SSH_PORT` | Chỉ cần khi SSH không dùng cổng 22 |

   Khóa riêng bị xóa khỏi VPS ngay sau khi in. Chép xong, chạy `clear`.

3. **Actions → Deploy FCM to VPS → Run workflow**. Thành công khi bước cuối in `fcm=enabled`.

### Khi đổi VPS

Trên VPS mới (đã cài stack và `git pull`), chạy lại bước 1, rồi **cập nhật lại** 3 giá trị
ở bước 2 (IP và host key đã đổi), rồi Run workflow. Hai giá trị Firebase không phải đổi.

### Xem trạng thái hoặc tắt

```bash
bash deploy/fcm/remote.sh status        # compose_file, credential, fcm=enabled|disabled
```

`compose_file` in tên file mà `COMPOSE_FILE` trong `.env` đang trỏ tới, kèm `(fcm configured)`
nếu cấu hình đó bật FCM. Nếu `COMPOSE_FILE` đã trỏ tới một cấu hình bật FCM (ví dụ file
runtime riêng có thêm proxy Tailscale cho model AI), `install` và workflow **giữ nguyên** dòng
đó, chỉ cập nhật key rồi tạo lại `notification-service`. Chỉ khi chưa có `COMPOSE_FILE`, hoặc
cấu hình đang dùng tắt FCM, script mới đặt `COMPOSE_FILE` trỏ tới `compose.fcm.yml`.

Thu hồi quyền của GitHub: xóa dòng có `bizconnect-github-fcm` trong `~/.ssh/authorized_keys`.
Tắt FCM: xóa dòng `COMPOSE_FILE=` trong `.env`, rồi `docker compose up -d --no-deps notification-service`.

### Bật tay, không qua GitHub

Chép key lên VPS bằng `scp`, rồi trên VPS:
`bash deploy/fcm/remote.sh install fir-prj-ee2cb < /đường/dẫn/firebase.json` và xóa file đã chép.
