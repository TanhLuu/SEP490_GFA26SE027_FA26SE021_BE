# CI/CD BizConnect

Mọi job BE, Web và Mobile chạy trên **GitHub-hosted runner `ubuntu-24.04`**. Không cần bật máy
local hoặc container runner local. Các bước deploy kết nối SSH tới VPS; ứng dụng vẫn chạy trên VPS.
Repo private dùng hạn mức phút Actions của tài khoản GitHub. Kết quả test nằm ở trang tóm tắt,
không upload build/test artifact của Actions; cache Docker vẫn dùng tag `buildcache` trên GHCR.

```
push main ──► máy GitHub ──► build + test ──► image lên GHCR ──► Deploy VPS ──► container mới
bấm tay   ──┘ (chọn service / all / no_cache)     (cache chung tag buildcache)   (blue-green, rollback)
                                                                     cron 10 phút trên VPS = dự phòng
```

## Kiểm tra trước khi gộp (cả ba repo)
PR vào `develop` hoặc `main` tự chạy test, không đẩy image, không deploy. BE chỉ test service bị sửa
(workflow **Pull Request Checks**); Web và Mobile chạy lại đúng phần kiểm tra của mình. PR từ `develop`
sang `main` được bỏ qua vì code đã được kiểm tra lúc vào `develop`; push `main` vẫn test lại trước khi
đẩy image. Chỉ sửa file `.md` thì không workflow nào chạy.

Trên `main`, lượt đang chạy không bị hủy khi có push mới, vì có thể nó đang cập nhật VPS. Các push đến
sau xếp hàng và chỉ lượt mới nhất chạy. Build Images so với lần push gần nhất đã xuất bản thành công,
nên service của lượt bị lỗi hoặc bị thay thế vẫn được build ở lượt sau.

## Repo Backend

| Workflow | Tự chạy | Chạy tay (Actions > Run workflow) |
|---|---|---|
| **Build Images** | push `main` có sửa code service, `building-blocks`, `contracts`, `Directory.Build.*`, `.dockerignore` hoặc CI | `services`: `changed` / `all` / `iam,gateway,ai`; `no_cache`: build lại từ đầu |
| **Pull Request Checks** | PR vào `develop`, `main` có sửa code service | kiểm tra nhánh đang chọn so với `main` |
| **Deploy VPS** | sau khi Build Images hoặc Backup Image đạt trên `main` | `action`: `update` / `restart` (kèm `services`, ví dụ `iam-service,notification-service`) / `status` |
| Deployment CI | push hoặc PR sửa `deploy/**`, `compose*.yml`, workflow | có |
| Backup Image | push sửa `deploy/backup/**` | có |
| Demo Data Image | push sửa compose/demo-snapshot | có (`force`) |
| Backend Tests | không | toàn bộ unit + integration test |
| Deploy FCM to VPS | không | bật Firebase trên VPS |
| Cleanup Images | 14:00 Chủ nhật (giờ VN) | có (mặc định chỉ liệt kê) |

Build Images chạy tối đa 6 service cùng lúc. Mỗi service .NET trong Build Images: build Release → unit test → mọi project `*IntegrationTests.csproj`
của service → đẩy image (`latest`, `branch-main`, `sha-…`). Hiện có integration test ở cả tám service
.NET. Gateway chỉ chạy các project test thực sự có trong thư mục của nó. AI chạy `ruff`, unit và
integration `pytest` với PostgreSQL Testcontainers. Test model Ollama thật vẫn opt-in, không phụ thuộc
Ollama hoặc DB trên máy local. Bước build/test lỗi thì image của service đó không được xuất bản.

## Repo Web — Web CI/CD
lint → typecheck → test → build → image (chỉ khi các bước trước đạt) → triển khai lên VPS.
Chạy tay: `no_cache`, `deploy`.

## Repo Mobile — Mobile CI
```
checks: định dạng → phân tích → test ─┐
                                      ├─► publish: gắn latest → GitHub Release → triển khai lên VPS
apk: APK đã ký → image sha-<commit> ──┘
```

Test và build APK chạy song song. APK được chuyển giữa các job bằng chính image trang tải (tag
`sha-…`), không qua Actions artifact; chỉ khi cả hai đạt thì image đó mới được gắn `latest`. Số APK là
số thứ tự lượt chạy của workflow, lượt kiểm tra PR cũng được đếm, nên số APK có thể cách quãng. CI đặt
Gradle heap 2 GB và hai worker trong user Gradle properties của máy GitHub, không sửa cấu hình local.
Runner GitHub đã có Android SDK; Flutter 3.44.0 và Java 17 được cài tường minh trong workflow.

Các trigger tự động và nút **Run workflow** được giữ. Việc chuyển runner có hiệu lực sau khi các
workflow mới được đẩy lên GitHub. Những run cũ đã queued theo nhãn local cần được chạy lại bằng
workflow mới. Không tự xóa hoặc khởi động runner local khi đổi cấu hình này.

Tham khảo: [GitHub-hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners)
và [phần mềm Ubuntu 24.04](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2404-Readme.md).

## Cài đặt một lần cho Deploy VPS
Trên VPS (thư mục repo BE):
```bash
bash deploy/vps/authorize-deploy.sh <IP-public-của-VPS>
```
Chép kết quả vào **Settings > Secrets and variables > Actions** của repo BE (và Web, Mobile nếu muốn
chúng tự triển khai): secret `VPS_DEPLOY_SSH_KEY`, `VPS_SSH_KNOWN_HOSTS`, variable `VPS_SSH_TARGET`.
Khóa này chỉ chạy được `deploy/vps/remote-deploy.sh` (update / restart / status), không mở được shell.
Thiếu các giá trị này thì bước triển khai tự động chỉ cảnh báo và bỏ qua; cron trên VPS vẫn cập nhật
trong vòng 10 phút. Thu hồi: xóa dòng `bizconnect-github-deploy` trong `~/.ssh/authorized_keys`.

## An toàn khi triển khai
- `flock`: Deploy VPS và cron không chạy chồng; Deploy VPS chờ tối đa 15 phút thay vì bỏ qua.
- Gateway/web: blue-green, slot mới phải khỏe mới nhận traffic; `deploy/deploy.sh rollback gateway|web`.
- `restart` từ chối các slot blue-green, chỉ tạo lại service backend được chọn.
