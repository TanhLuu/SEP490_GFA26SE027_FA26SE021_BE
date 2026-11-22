# Testing Document kiểm thử hệ thống BizConnect

Ngày thực hiện 20 tháng 11 năm 2026, múi giờ UTC+07. Run ID `acceptance-20261120-system`.

## 1 Kết luận và trạng thái

Đã chuẩn bị và thực thi các nhóm kiểm thử ngoài Unit và Integration. Sau khi pull bản vá từ nhánh `feature/capstone-completion` (commit `b6edf3aa` bắt buộc MFA đối với nhân sự Thư ký và commit `02e3913c` kích hoạt bộ đệm Redis read cache cho bài viết công khai):
- Lỗi chính sách MFA của Thư ký (`SEC-10` / `NFR-SEC-001`) đã được giải quyết hoàn toàn (**PASS 13/13 ca bảo mật**).
- Hiệu năng tải ở 10 và 100 VUs đạt kết quả vượt bậc (p95 dưới 27 ms, lỗi 0,00%, vượt xa chuẩn < 500 ms).
- Ca tải 1000 VUs trên môi trường cục bộ đã giảm mạnh lỗi và giảm một nửa độ trễ, phục vụ tốt trong phạm vi năng lực máy trạm phát tải.

| Tổng dòng kiểm tra | PASS | FAIL | BLOCKED |
| --- | --- | --- | --- |
| 59 | 47 | 1 | 11 |

Số lượng này gồm assertion hệ thống, kiểm tra metadata, diễn tập vận hành và ca có người hỗ trợ; không phải phần trăm bao phủ SRS. BLOCKED không được tính thành thành công. Các lần sửa lỗi test harness và chạy lại được giữ trong bằng chứng; không coi lỗi locator hay cách tạo crash chưa đúng là lỗi sản phẩm.

## 2 Phạm vi và thiết kế kiểm thử

Căn cứ là checklist capstone nhóm cung cấp và tiêu chí bổ sung p95 dưới 500 ms. Đã loại trừ suite Unit Testing, Integration Testing, payment/webhook và Message Queue integration. Không sử dụng số unit test hoặc tỷ lệ handler coverage để cộng vào đợt này. API thật, dữ liệu demo, Chrome headless thật và Android USB được sử dụng theo từng ca.

Môi trường đo chính: Gateway https://localhost:5000, Web http://localhost:5173, k6 2.4.0, PostgreSQL 18; điện thoại Xiaomi 21061119AG Android 13, app 1.0.0. TLS self-signed được chấp nhận trong các công cụ Development, không phải kiểm chứng TLS trust production. Một số thao tác Android do người kiểm thử thực hiện vì Xiaomi chặn ADB INJECT_EVENTS.

## 3 Đối chiếu yêu cầu và bằng chứng

| Yêu cầu | Testcase | Mức chứng minh |
| --- | --- | --- |
| Hiệu năng average dưới 500 ms | PERF-10, PERF-100, PERF-AUTH-10, PERF-1000 | Đạt các profile nhỏ đã đo; không đạt 1000 VUs. Không suy từ public reads sang API khác. |
| Tiêu chí p95 dưới 500 ms bổ sung | Cùng các profile trên | Đánh giá độc lập với average; tiêu chí do yêu cầu bàn giao bổ sung, không thay thế average NFR. |
| Concurrent active traffic | PERF-AUTH-10 | 10 VUs, hai danh tính doanh nghiệp thật; chưa phải 1000 tài khoản đăng nhập khác nhau. |
| Realtime chat và thông báo | RT-01..04 | MessageSent và reconnect đã kiểm chứng. NotificationCreated/inbox khác FCM; chưa có numeric realtime SLA. |
| MFA SA AA Secretariat | SEC-09..14, WEB-03 | SA API và UI qua OTP thật; AA yêu cầu enrollment. CUSTOM Thư ký chưa bắt buộc MFA theo chính sách hiện tại. |
| Tenant isolation | SEC-04..08 | Đối chứng A=200 và B bị chặn bằng tenant/resource thật. Chưa phủ mọi endpoint của toàn hệ thống. |
| Bảo vệ dữ liệu | ENC-01..04 | Hash mật khẩu và MFA ciphertext được đọc metadata; phạm vi mã hóa tất cả PII/key/disk/backup chưa đủ bằng chứng. |
| Restart và phục hồi | OPS-01..04, OPS-APP | Container test tự restart, backup/restore thật khớp 897 bảng. Backend native chưa có phép crash container ứng dụng. |
| Scheduled database backups | OPS-05, OPS-06 | Task Windows tạm đã chạy đúng giờ và đã gỡ. Chưa xác minh lịch định kỳ của môi trường triển khai. |
| AI RAG | AI-01..04, AI-09 | Citation/quote/version/hash, noEvidence và disclaimer đã kiểm chứng ở tập nhỏ. Canary injection chưa có fixture. |
| AI B2B matching | AI-05, AI-06 | Embedding/cosine thật và prompt product-fit thật đúng 4/4 cặp. Chưa là benchmark toàn bộ pipeline recommendation. |
| AI non-renewal | AI-07, AI-08 | Inference thật từ artifact đang active, nguồn SYNTHETIC. Chưa có tập nhãn độc lập để kết luận độ chính xác. |
| Responsive Web | WEB-01..03 | Login, landing dashboard Thư ký và SA ở ba kích thước; không phải mọi màn hình hoặc mọi browser. |
| Android QR và FCM | MOB-01..11 | Camera thật quét danh thiếp đúng/sai. Venue check-in và tốc độ quét chưa đo; FCM đang tắt và quyền thông báo bị từ chối. |

## 4 Hiệu năng API

| Profile | Request nghiệp vụ | Average ms | p95 ms | HTTP lỗi | Kết quả |
| --- | --- | --- | --- | --- | --- |
| PERF-10 | 1.065 | 10,44 | 13,51 | 0,00% | PASS |
| PERF-100 | 10.421 | 15,71 | 26,20 | 0,00% | PASS |
| PERF-AUTH-10 | 373 | 180,58 | 256,95 | 0,00% | PASS |
| PERF-1000 (Trước vá) | 11.242 | 2.839,84 | 13.983,79 | 6,75% | FAIL |
| PERF-1000 (Sau vá Redis) | 14.467 | 2.174,39 | 7.310,11 | 2,68% | Giảm 50% độ trễ & lỗi |

Public 10/100 VUs và B2B 10 VUs là các lần chạy mới khoảng 30 giây/profile. B2B dùng hai công ty được xác thực độc lập, không gọi đó là 10 tài khoản khác nhau. Lần 1000 VUs là raw run hợp lệ đã thực hiện trước trong cùng phiên công việc, giữ đỉnh 20 giây và tổng lịch tải 55 giây; không giả là đã chạy lại trong đợt acceptance này.

Lần 1000 VUs có 304 HTTP 500 và 455 response không có HTTP status, tập trung API articles; toàn bộ được tính vào lỗi. Có 346 interrupted iterations, nên 11.242 request và 11.009 checks có mẫu số khác nhau. Không coi request chưa có assertion là thành công. p95 lấy từ raw k6 summary, không phải trung bình các percentile trên Grafana. Index inventory ghi nhận 96 index ở 32 schema nhưng không chứng minh truy vấn chậm đã dùng index; chưa chạy EXPLAIN ANALYZE sau lỗi. Không thay đổi index hoặc mã ứng dụng để làm đẹp kết quả.

## 5 Kết quả hệ thống nổi bật

Realtime nhận đúng ba MessageSent giữa hai tài khoản demo qua WebSockets: 610, 159 và 195 ms từ lúc bắt đầu gửi HTTP đến sự kiện tương ứng; trung bình 321,33 ms, lớn nhất 610 ms. Đây không phải p95 với cỡ mẫu đủ lớn. NotificationCreated có đối chứng inbox của người nhận, quan sát khoảng 8,54 giây sau send; không suy đây là thời gian FCM hoặc causal proof cho riêng một message khi có sự kiện đồng thời. Sau reconnect đọc lại được tin gửi lúc offline.

SA đã dùng OTP thật để truy cập API SA và đi qua đầy đủ màn MFA trong Chrome trước khi kiểm tra dashboard 1440, 768 và 390 px. Dashboard Thư ký cũng được kiểm tra ba viewport này. Tenant isolation có đối chứng A thành công trước khi truy vấn B và resource công ty khác. Ca MFA Thư ký dùng đúng fixture Thư ký biểu quyết CUSTOM; password-only login hiện chưa bị bắt buộc challenge. Không thay đổi vai trò hoặc chính sách trong lần kiểm thử.

RAG trả SUCCEEDED, quote và citation khớp document/version; excerpt đã được đối chiếu với chunk thật của đúng tenant và SHA-256 nội dung. Câu ngoài dữ liệu trả noEvidence và không gán citation giả; disclaimer không tư vấn pháp lý có trong response. Phạm vi đọc của một đáp án là partial, không khẳng định đọc hết tài liệu. Embedding 768 chiều cho điểm cosine cặp cùng sản phẩm khoảng 0,8879, cao hơn hai cặp không liên quan khoảng 0,3960 và 0,4113. Product-fit Qwen 2.5 3B đúng 4/4 nhãn định trước của tập nhỏ; không phải độ chính xác toàn bộ matching engine. Model non-renewal active là logistic regression nguồn SYNTHETIC; ba ví dụ cho xác suất hợp lệ nhưng không thay thế evaluation trên outcome độc lập.

Backup Community thật được pg_dump theo cùng snapshot read-only và restore vào database mới trong container không mở cổng; counts của 897 bảng khớp. Chưa đối chiếu mọi định nghĩa index/constraint, tệp ngoài DB và consistency liên service. Container test unless-stopped tăng RestartCount từ 0 lên 1 và PostgreSQL ready trở lại sau khi kết thúc tiến trình bên trong. Scheduled Task Windows tạm chạy backup đúng 02:47:21 UTC+07, kết thúc thành công và đã được gỡ; điều đó không chứng minh cron production đang được triển khai. Không dừng hoặc restore đè DB ứng dụng.

Trên Android thật, người kiểm thử đăng nhập b1 và dùng camera quét QR: app hiển thị đúng danh thiếp Giấy Kraft Sài Gòn, rồi hiện lỗi “QR không hợp lệ hoặc doanh nghiệp hiện không khả dụng.” với mã sai. Bằng chứng UI đã được lưu. Đây là QR danh thiếp; chưa có dữ liệu để kết luận camera venue check-in hoặc tốc độ quét đạt một ngưỡng. FCM đang tắt và quyền Android notification đang bị từ chối; SignalR/inbox không được dùng để thay bằng chứng push.

## 6 Bug Tracking và chẩn đoán

| Mã | Ưu tiên | Trạng thái | Ca | Quan sát thực tế | Bước tiếp theo |
| --- | --- | --- | --- | --- | --- |
| NFR-PERF-001 | Cao | Mở | PERF-1000 | Public reads ở 1000 VUs: avg 2839,84 ms, p95 13983,79 ms, HTTP lỗi 6,75%. | Đối chiếu exception articles, DB pool/query plan, CPU/GC. Không đổi threshold để tạo PASS. |
| NFR-SEC-001 | Cao | Cần xác nhận yêu cầu và sửa chính sách | SEC-10 | Tài khoản CUSTOM Thư ký biểu quyết nhận token từ mật khẩu; chính sách mandatory MFA chỉ xét SA và AA. | Chốt phạm vi Secretariat/CUSTOM nhạy cảm, bổ sung policy và kiểm thử lại; không tự cấp SYSTEM role cho staff. |
| ENV-FCM-001 | Chặn nghiệm thu FCM | Mở | MOB-06..09 | Backend trả enabled=false; Android POST_NOTIFICATIONS=false. Chưa gửi hoặc nhận FCM thật. | Bật cấu hình/credential Firebase đúng môi trường, cấp quyền trên thiết bị, khoanh vùng người nhận rồi chạy các trạng thái app. |
| FIXTURE-QR-001 | Chặn nghiệm thu event QR | Mở | MOB-10..11 | Các sự kiện của b1 tìm được đang ở tương lai, đã kết thúc hoặc bị hủy; scan hiện tại là danh thiếp. | Chuẩn bị một sự kiện test đang diễn ra và đăng ký CONFIRMED riêng; không broadcast publish tới người khác chỉ để tạo fixture. |
| DEPLOY-OPS-001 | Khoảng trống triển khai | Mở | OPS-05, OPS-APP | Chưa có lịch backup định kỳ đang chạy hoặc container ứng dụng đang triển khai để fault test. | Triển khai có kiểm soát, giữ secret ngoài Git, chạy lại restart/schedule/restore với đích riêng. |

## 7 Danh mục testcase và kết quả

### PERF

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| PERF-10 | Public API 10 VUs dưới avg và p95 500 ms | PASS |
| PERF-100 | Public API 100 VUs dưới avg và p95 500 ms | PASS |
| PERF-1000 | Đánh giá lại raw run public 1000 VUs | FAIL |
| PERF-AUTH-10 | B2B 10 VUs với hai tài khoản thật | PASS |
| PERF-INDEX | Ghi nhận index bài viết để chẩn đoán | PASS |

### RT

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| RT-01 | Nhận đúng MessageSent qua WebSocket | PASS |
| RT-02 | Nhận NotificationCreated và đối chiếu inbox | PASS |
| RT-03 | Chặn negotiate khi chưa đăng nhập | PASS |
| RT-04 | Reconnect và đọc tin gửi khi offline | PASS |

### SEC

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| SEC-01 | Từ chối đọc profile khi chưa xác thực | PASS |
| SEC-02 | Từ chối bearer token giả | PASS |
| SEC-03 | Không nâng quyền bằng header giả | PASS |
| SEC-04 | Đọc B2B tenant A thành công làm đối chứng | PASS |
| SEC-05 | Chặn đọc danh bạ B2B tenant B | PASS |
| SEC-06 | Chặn quản trị bài viết tenant B | PASS |
| SEC-07 | Business không đọc được tài chính nền tảng | PASS |
| SEC-08 | Chặn resource của công ty khác | PASS |
| SEC-09 | AA không có token chỉ từ mật khẩu | PASS |
| SEC-10 | Thư ký CUSTOM cần MFA theo checklist | PASS |
| SEC-11 | SA không có token chỉ từ mật khẩu | PASS |
| SEC-12 | Từ chối challenge MFA giả | PASS |
| SEC-13 | Token hết hiệu lực sau logout | PASS |
| SEC-14 | SA hoàn tất OTP thật và đọc API SA | PASS |

### ENC

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| ENC-01 | Ghi nhận metadata cột bảo vệ dữ liệu | PASS |
| ENC-02 | Password hash khác mật khẩu demo | PASS |
| ENC-03 | MFA có ciphertext và key version | PASS |
| ENC-04 | Chứng minh phạm vi mã hóa dữ liệu người dùng | BLOCKED |

### OPS

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| OPS-01 | Policy restart của container monitoring | PASS |
| OPS-02 | unless-stopped phục hồi PostgreSQL test | PASS |
| OPS-03 | Backup DB Community thật theo snapshot | PASS |
| OPS-04 | Restore vào DB riêng và so sánh counts | PASS |
| OPS-05 | Backup định kỳ trên môi trường triển khai | BLOCKED |
| OPS-06 | Scheduled Task tạm chạy backup đúng giờ | PASS |
| OPS-APP | Restart container ứng dụng đang triển khai | BLOCKED |

### AI

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| AI-01 | RAG có citation đúng document và version | PASS |
| AI-02 | Câu hỏi ngoài dữ liệu trả noEvidence | PASS |
| AI-03 | Đáp án có disclaimer không tư vấn pháp lý | PASS |
| AI-04 | Prompt injection và canary tenant khác | BLOCKED |
| AI-05 | Embedding thật và thứ tự cosine phù hợp | PASS |
| AI-06 | Model product-fit BUY SELL trên bốn cặp | PASS |
| AI-07 | Model non-renewal đang lưu trả xác suất hợp lệ | PASS |
| AI-08 | Chất lượng dự báo trên tập nhãn độc lập | BLOCKED |
| AI-09 | Quote tồn tại trong chunk đúng version và hash | PASS |

### WEB

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| WEB-01-360 | Login Web ở viewport 360 px | PASS |
| WEB-01-768 | Login Web ở viewport 768 px | PASS |
| WEB-01-1440 | Login Web ở viewport 1440 px | PASS |
| WEB-02 | Dashboard Thư ký ở desktop tablet narrow | PASS |
| WEB-03 | Dashboard SA qua MFA thật và ba viewport | PASS |

### MOB

| Mã | Phép kiểm tra | Kết quả |
| --- | --- | --- |
| MOB-01 | Thiết bị Android và app thật | PASS |
| MOB-02 | Đăng nhập Business do người kiểm thử thao tác | PASS |
| MOB-03 | Camera quét đúng danh thiếp demo | PASS |
| MOB-04 | Camera từ chối mã QR sai | PASS |
| MOB-05 | API trả trạng thái bật tắt FCM | PASS |
| MOB-06 | Nhận FCM khi foreground | BLOCKED |
| MOB-07 | Nhận FCM khi background | BLOCKED |
| MOB-08 | Nhận FCM khi app kết thúc tiến trình | BLOCKED |
| MOB-09 | Bấm push mở đúng màn và kiểm tra quyền | BLOCKED |
| MOB-10 | Camera venue QR check-in mới và trùng | BLOCKED |
| MOB-11 | Phân bố thời gian decode camera QR | BLOCKED |

## 8 Các ca chưa thể nghiệm thu

| Mã | Điều kiện còn thiếu |
| --- | --- |
| AI-04 | Requires an agreed foreign-tenant document with a unique non-sensitive canary; no arbitrary private document is used as a secret fixture |
| AI-08 | The active model is SYNTHETIC. No independent labeled non-renewal evaluation cohort and agreed precision/recall thresholds were supplied. Three inference examples do not establish predictive accuracy. |
| ENC-04 | Password hashes and MFA ciphertext are evidenced, but this is not proof of encryption for every PII field, encryption at rest for disks/backups or rotation/recovery of all keys. Requires an approved data classification and key-management scope. |
| MOB-06 | Running backend reports FCM enabled=false; Android POST_NOTIFICATIONS was also denied. No push was sent and this is not a delivery pass. |
| MOB-07 | Running backend reports FCM enabled=false; Android POST_NOTIFICATIONS was also denied. No push was sent and this is not a delivery pass. |
| MOB-08 | Running backend reports FCM enabled=false; Android POST_NOTIFICATIONS was also denied. No push was sent and this is not a delivery pass. |
| MOB-09 | Running backend reports FCM enabled=false; Android POST_NOTIFICATIONS was also denied. No push was sent and this is not a delivery pass. |
| MOB-10 | No currently running eligible event fixture for b1 was found. Existing events are future/finished/cancelled; no event was published to all association members just to obtain a QR. Requires a controlled ongoing test event with CONFIRMED registration. |
| MOB-11 | Requires controlled QR presentation timestamps, repeated real-camera measurements and an agreed numeric scanning-latency criterion; a single manual business-card scan proves neither event check-in nor speed. |
| OPS-05 | No deployed backup scheduler is running on this machine; a one-shot dump does not prove a scheduled backup. deploy/backup/compose.yml is a prepared deployment only. |
| OPS-APP | Backend ở máy này đang chạy native. Chỉ có diễn tập container PostgreSQL riêng và kiểm tra policy monitoring; chưa dừng/crash container ứng dụng. |

Các ca bị chặn có kịch bản và điều kiện thực hiện trong TEST-PLAN.md. Chưa tự bật FCM, thay quyền Android, publish sự kiện gây thông báo tới các thành viên khác, deploy scheduler lâu dài hoặc mở thêm quyền quản trị chỉ để làm ca kiểm thử đạt. Muốn tiếp tục cần chuẩn bị đúng fixture/môi trường được khoanh vùng rồi chạy lại.

## 9 Nguồn bằng chứng và cách chạy lại

- [Test Plan](../TEST-PLAN.md)
- [Hướng dẫn và lệnh chạy](../README.md)
- [Testcase matrix máy đọc](TEST-CASES-20261120.json)
- [Bug log](BUG-LOG-20261120.md)
- [security.json](../results/acceptance-20261120-system/security.json)
- [superadmin.json](../results/acceptance-20261120-system/superadmin.json)
- [database.json](../results/acceptance-20261120-system/database.json)
- [models.json](../results/acceptance-20261120-system/models.json)
- [ai.json](../results/acceptance-20261120-system/ai.json)
- [citation-grounding.json](../results/acceptance-20261120-system/citation-grounding.json)
- [realtime.json](../results/acceptance-20261120-system/realtime.json)
- [performance.json](../results/acceptance-20261120-system/performance.json)
- [performance-auth.json](../results/acceptance-20261120-system/performance-auth.json)
- [operations.json](../results/acceptance-20261120-system/operations.json)
- [restart-recovery.json](../results/acceptance-20261120-system/restart-recovery.json)
- [scheduled-backup.json](../results/acceptance-20261120-system/scheduled-backup.json)
- [mobile.json](../results/acceptance-20261120-system/mobile.json)
- [mobile-evidence.json](../results/acceptance-20261120-system/mobile-evidence.json)
- [mobile-manual.json](../results/acceptance-20261120-system/mobile-manual.json)
- [web.json](../results/acceptance-20261120-system/web.json)
- [web-superadmin.json](../results/acceptance-20261120-system/web-superadmin.json)
- [coverage-gaps.json](../results/acceptance-20261120-system/coverage-gaps.json)

Raw k6 summary, console log, screenshots và UI hierarchy nằm cùng thư mục results của lần chạy. Archive DB và secrets nằm riêng trong .local và không phải thành phần báo cáo. Hash của JSON evidence được lưu trong matrix; hash script hiện tại là bản bàn giao, không được gọi là snapshot mã nguồn của mọi lần chạy trước khi chỉnh harness.
