# Kiểm thử acceptance và phi chức năng BizConnect

Bộ này thực hiện các nhóm ngoài Unit và Integration theo checklist capstone đã cung cấp:
hiệu năng, realtime, bảo mật và tenant isolation, bảo vệ dữ liệu, backup và phục hồi,
AI, responsive Web và Android camera/FCM. Không chạy dotnet test, pytest suite,
Vitest hoặc Flutter unit/widget suite. Không kiểm thử Payment/Webhook/Message Queue integration.

## Bản chạy đã ghi nhận

Run ID: `acceptance-20261120-system`, ngày 20/11/2026, UTC+07.
Xem `reports/TESTING-DOCUMENT-20261120.md`, `reports/BUG-LOG-20261120.md`
và `reports/TEST-CASES-20261120.json`. Bằng chứng máy đọc nằm dưới `results/<runId>/`.
Thư mục results và .local được gitignore; không đưa dump DB hoặc thông tin đăng nhập vào Git.

Kết quả PASS chỉ có nghĩa phép kiểm tra được mô tả đã đạt. BLOCKED không phải PASS.
Một metadata inventory, một snapshot UI hoặc một model inference nhỏ không chứng minh toàn bộ NFR.

## Cấu hình riêng

Sao chép `config.example.json` thành `.local/config.json` rồi điền tài khoản demo thật,
tenant A có hội viên ACTIVE và tenant B không thuộc hội viên của tài khoản đó.
`foreignCompanyId` phải là công ty thật khác chủ, không dùng một UUID ngẫu nhiên để chứng minh IDOR.
SA dùng MFA thật; không sửa permission, tạo JWT giả hoặc chèn trạng thái auth giả vào frontend.

Các script chỉ in metadata kết quả; không in mật khẩu, access token, challenge hoặc mã MFA.
Không chạy với người nhận/email thật ngoài phạm vi kiểm thử đã thống nhất.
Realtime gửi một số tin nhắn `[ACCEPTANCE ...]` giữa hai doanh nghiệp demo đã có kết nối.
Chatbot tạo hội thoại kiểm thử, dùng quyền/quota thật và deactive sau khi kiểm tra.

## Chạy các nhóm

Mở PowerShell tại repo BE. Dùng RunId mới để không trộn bằng chứng cũ:

```powershell
$env:ACCEPTANCE_RUN_ID = 'acceptance-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
node tests/acceptance/security.cjs
node tests/acceptance/realtime.cjs
node tests/acceptance/ai.cjs
services/ai-service/.venv/Scripts/python.exe tests/acceptance/model_checks.py
services/ai-service/.venv/Scripts/python.exe tests/acceptance/db_checks.py
node tests/acceptance/web.cjs
node tests/acceptance/performance.cjs
node tests/acceptance/authenticated-load.cjs
```

Node: mã 1 có FAIL, mã 2 có BLOCKED, mã 0 không có lỗi/chặn.
Python lưu trạng thái vào JSON; launcher tổng hợp JSON để quyết định mã thoát toàn đợt.
`performance.cjs` mặc định chạy mới 10/100/1.000 VUs; không lấy summary cũ thay thế.
Đặt `PERF_STAGES` để chọn các mức tải, ví dụ `10,100,250,500,750,1000`.
Hướng dẫn cấu hình cache/pool và kiểm tra expiry ở mức 1.000 VUs:
[`PUBLIC-READ-PERFORMANCE.md`](../../deploy/local-dev/PUBLIC-READ-PERFORMANCE.md).
Kết quả bản sửa ngày 20/11/2026 nằm tại
[`performance-fixed-20261120-130358.html`](reports/performance-fixed-20261120-130358.html).
Đây là kiểm chứng riêng hai API public sau sửa; các báo cáo acceptance trước đó vẫn giữ kết quả lịch sử của phiên bản đã chạy.
Đổi đường dẫn bằng `ACCEPTANCE_CONFIG`, `PLAYWRIGHT_DIR`, `ADB` nếu cần.

## Diễn tập vận hành

```powershell
services/ai-service/.venv/Scripts/python.exe tests/acceptance/operations.py
services/ai-service/.venv/Scripts/python.exe tests/acceptance/restart_recovery.py
powershell -NoProfile -ExecutionPolicy Bypass -File tests/acceptance/scheduled-backup.ps1 -RunId $env:ACCEPTANCE_RUN_ID
```

Yêu cầu Docker, image local `pgvector/pgvector:pg18`, pg_dump PostgreSQL 18 và quyền
Scheduled Tasks. Backup đọc DB Community thật theo snapshot REPEATABLE READ;
restore vào container mới không mở cổng. Chỉ dọn container có đúng nhãn của đợt test.
Không restore đè hoặc dừng DB ứng dụng. Dump nhạy cảm nằm trong .local, không nằm trong báo cáo.
Restore đối chiếu số dòng từng bảng; chưa đối chiếu toàn bộ định nghĩa index/constraint,
file ngoài DB hoặc tính nhất quán liên service.

Restart dùng `unless-stopped`, chờ PostgreSQL TCP ready và cửa sổ 12 giây trước khi
kết thúc tiến trình bên trong. Không dùng docker stop/kill để suy luận crash recovery.
Đây là container test, không phải bằng chứng các backend native đã được đóng gói và phục hồi tự động.

Lịch backup tạo một Scheduled Task Windows **tạm**, chờ đúng thời điểm, kiểm tra file
và LastTaskResult, rồi gỡ đúng task đã tạo. Không thay thế kiểm tra cron định kỳ trên môi trường triển khai.
Không dùng lại RunId đã có scheduled-result.json.

## Super Admin và MFA

```powershell
node tests/acceptance/super_admin.cjs --prepare
# Nhập mã hiện tại qua biến môi trường riêng, rồi:
node tests/acceptance/super_admin.cjs --verify
Remove-Item Env:ACCEPTANCE_MFA_CODE
```

Kiểm tra Web SA đầy đủ dùng `node tests/acceptance/web_superadmin.cjs`. Khi có
`SA_BROWSER_MFA_READY`, nhập mã mới của phiên trình duyệt vào
`.local/sa-browser-code.private.txt`; script tiêu thụ và xóa file sau khi dùng.
Không tái dùng mã một lần của phiên API cho phiên browser. Tài khoản demo được giữ nguyên MFA.

## Android và các ca cần thao tác người kiểm thử

`node tests/acceptance/mobile.cjs --login` dùng thiết bị USB cụ thể trong config.
Không reset dữ liệu app, không vượt màn hình khóa. Xiaomi có thể yêu cầu bật riêng
“Gỡ lỗi USB (Cài đặt bảo mật)” để cho phép chạm; nếu không có, thao tác bằng tay
và ghi nhận bằng UI hierarchy qua ADB, không gọi đó là một lần login tự động.

QR danh thiếp dùng `qr-display.cjs` và doanh nghiệp demo được phép đọc. Không nhầm
mã danh thiếp với venue QR check-in. Một scan không tạo được p95 tốc độ camera.

Các ca event QR cần sự kiện đang trong khoảng StartsAt..EndsAt, registration CONFIRMED
chưa check-in và staff có quyền lấy venue QR. Script giao dịch API sẵn có tại
`../loadtests/02-event-qr-spike.js`; nhập fixture thật theo README của loadtests.
Không tự publish sự kiện vào hiệp hội nhiều người chỉ để lấy mã QR.

FCM cần đồng thời `Push:Fcm:Enabled`, Firebase project/key phù hợp, thiết bị đăng ký đúng
tài khoản, quyền POST_NOTIFICATIONS và đường mạng tới Google. Trước hết kiểm tra
`GET /notification/api/notifications/me/push-configuration`. In-app SignalR không phải bằng chứng FCM.
Các ca foreground/background/terminated/tap nằm trong Test Plan; chỉ đánh PASS khi có
bằng chứng nhận FCM riêng trên thiết bị đích. Không đánh PASS từ validate_only hay enabled=true.

## Điều kiện kết thúc và báo cáo lỗi

Không xác nhận đạt toàn bộ SRS khi còn FAIL hoặc BLOCKED thuộc tiêu chí bắt buộc.
Đối chiếu average <500 ms riêng với p95 <500 ms. Không nới threshold sau khi thấy kết quả.
Giữ raw summary và correlation ID, chỉ ghi bug bằng dữ liệu thực tế.
Không commit/push, không công bố dump hoặc secrets.
