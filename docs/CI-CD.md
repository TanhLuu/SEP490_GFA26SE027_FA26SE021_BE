# CI/CD BizConnect

Mọi job chạy trên **runner tự host** (nhãn `bizconnect-ci-local`), không tốn phút GitHub và không dùng
artifact/cache của GitHub (kết quả test nằm ở trang tóm tắt của mỗi lần chạy).

```
push main ──► runner tự host ──► build + test ──► image lên GHCR ──► Deploy VPS ──► container mới
bấm tay   ──┘ (chọn service / all / no_cache)     (cache chung tag buildcache)   (blue-green, rollback)
                                                                     cron 10 phút trên VPS = dự phòng
```

## Repo Backend

| Workflow | Tự chạy | Chạy tay (Actions > Run workflow) |
|---|---|---|
| **Build Images** | push `main` có sửa code service, `building-blocks`, `contracts`, `Directory.Build.*`, `.dockerignore` hoặc CI | `services`: `changed` / `all` / `iam,gateway,ai`; `no_cache`: build lại từ đầu |
| **Deploy VPS** | sau khi Build Images hoặc Backup Image đạt trên `main` | `action`: `update` / `restart` (kèm `services`, ví dụ `iam-service,notification-service`) / `status` |
| Deployment CI | push sửa `deploy/**`, `compose*.yml`, workflow | có |
| Backup Image | push sửa `deploy/backup/**` | có |
| Demo Data Image | push sửa compose/demo-snapshot, release | có (`force`) |
| Backend Tests | không | toàn bộ unit + integration test |
| Deploy FCM to VPS | không | bật Firebase trên VPS |
| Cleanup Images | 14:00 Chủ nhật (giờ VN) | có (mặc định chỉ liệt kê) |

Mỗi service trong Build Images: build Release → unit test → integration test (billing-payment,
company-membership, community-event) → AI: `ruff` + `pytest` → đẩy image (`latest`, `branch-main`,
`sha-…`). Bước nào lỗi thì không có image, VPS không nhận gì.

## Repo Web — Web CI/CD
lint → typecheck → test → build → image (chỉ khi các bước trước đạt) → triển khai lên VPS.
Chạy tay: `no_cache`, `deploy`.

## Repo Mobile — Mobile CI
định dạng → phân tích → test → APK đã ký → image trang tải APK → GitHub Release → triển khai lên VPS.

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
