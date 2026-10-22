# Kiểm thử tải qua Gateway

`business.js` chạy k6 thật. Origin chỉ được là Gateway localhost ở Development; không gọi thẳng service hoặc chạy vào VPS/production. HTTPS cần CA được trust đúng; không bật bỏ qua xác minh TLS. Không dùng `--http-debug`, không ghi response/header/tài khoản vào báo cáo.

Chuẩn bị runtime ngoài Git:

- Tài khoản Business test có quyền thực qua IAM; email/mật khẩu qua `LOAD_EMAIL`, `LOAD_PASSWORD`. Không bỏ qua MFA, rate limit hoặc kiểm tra gói/quyền.
- `LOAD_FIXTURE_FILE` là JSON gồm `testOnly: true`, `tenantId` của hiệp hội test. `companyId` được lấy từ quyền live của IAM, không lấy từ fixture.
- `LOAD_BASE_URL` là origin Gateway đang chạy. `BIZCONNECT_ENVIRONMENT=Development`.
- `LOAD_REPORT` trỏ file JSON tổng hợp ngoài Git; không ghi vào file dùng chung của bên khác.
- Mặc định 5 VU/2 phút, nghĩ 1 giây giữa các vòng; đổi `LOAD_VUS` (1–20), `LOAD_DURATION`, `LOAD_THINK_SECONDS` theo năng lực máy. Không tăng tải khi chưa có baseline thành công.

```powershell
& <đường-dẫn-k6-đã-xác-minh> run tests/load/business.js
```

Luồng mặc định: health Gateway, đăng nhập, xác nhận Business qua IAM, đọc tin hội viên, bài B2B, gợi ý đối tác đã lưu; đóng phiên khi xong. Một kịch bản đăng nhập riêng chạy thêm đúng một lần rồi logout để không gây bão đăng nhập/khóa tài khoản. Hai mẫu login không đại diện tải xác thực lớn.

Các luồng có ghi/gọi AI phải bật riêng:

- `LOAD_PAYMENT=1`: fixture có `invoiceId` test chưa thanh toán và `LOAD_PAYMENT_PROVIDER_CONFIRMED=LOCAL_SIMULATOR`. Người vận hành phải xác nhận Billing đang trỏ provider dev cục bộ trước khi đặt biến này. Chỉ tạo một payment intent, dùng client request ID ổn định trong lượt chạy. Không dùng hóa đơn thật, không gọi hoàn tiền, không gửi webhook tự động.
- `LOAD_AI=1`: `LOAD_AI_QUESTION` là câu hỏi bám tài liệu test. Chỉ một câu qua endpoint SSE. Đo đến câu trả lời cuối; HTTP 200 chứa `event: error`, thiếu `done`, thiếu nội dung hoặc FAILED/CANCELLED đều không được tính thành công. Phát sinh quota/token nên không lặp tự động.
- `LOAD_MATCHING_AI=1`: fixture có `needId` bài test; chạy đúng một lần tính lại gợi ý. Đây là AI mới, khác với GET gợi ý đã lưu trong luồng mặc định.

Ngưỡng P95 500 ms áp dụng riêng login/feed/B2B/gợi ý đã lưu/thanh toán. AI hỏi đáp và AI matching có metric riêng, không trộn vào P95 nghiệp vụ. Ngưỡng success 100% giúp tránh coi phản hồi lỗi nhanh là đạt hiệu năng. Có ít mẫu hoặc không có mẫu thì không kết luận P95 vận hành. Sau mỗi lượt cần xem cả số mẫu, tỷ lệ lỗi, cấu hình VU và mức nóng/lạnh cache.

## G2 — đo lại trên seed mới ngày 22/10/2026

Sau khi thêm 20 doanh nghiệp demo và 20 bài BUY/SELL (tổng cộng 27 doanh nghiệp trong DB), chạy tuần tự 1 VU và 5 VU, mỗi lượt 2 phút, qua HTTP Gateway 5001 bằng Docker `--rm`:

| Metric | P95 1 VU/2 phút | P95 5 VU/2 phút | Mẫu ở lượt 5 VU |
|---|---:|---:|---:|
| Tin hội viên | 108,65 ms | 132,81 ms | 410 |
| Bài B2B | 374,50 ms | 367,68 ms | 410 |
| Gợi ý đã lưu | 174,96 ms | 206,21 ms | 410 |
| Đăng nhập | 177,14 ms | 259,71 ms | 2 |

Hai lượt đạt threshold; lượt 5 VU có 1.230 request nghiệp vụ thành công 100%. Không đo thanh toán, AI hỏi đáp, AI matching mới hoặc HTTPS. Hiện vẫn chỉ có một hiệp hội ACTIVE; seed chưa đáp ứng điều kiện hai hiệp hội ACTIVE. Số mẫu login vẫn quá ít để kết luận tải xác thực. Máy local còn chạy các service/worker phát triển, kết quả không đại diện VPS hay dữ liệu lớn.

Báo cáo mới: `RESULTS-2026-10-22.json`; bằng chứng `.artifacts/codex-g2/load/demo20-1vu/` và `demo20-5vu/`. Dữ liệu lượt cũ được giữ nguyên phía dưới.

## G2 — baseline ban đầu ngày 21/10/2026

Đã chạy image chính thức `grafana/k6:2.3.0` bằng Docker `--rm` qua HTTP Gateway 5001. Mật khẩu/tài khoản chỉ truyền qua env file tạm, không nằm trong báo cáo. Docker daemon gặp lỗi registry EOF; `pull_k6.py` tải nguyên image từ registry chính thức qua HTTPS trên host, kiểm tra manifest, blob và diff_id trước khi `docker load`, không thay bằng image giả.

| Metric | P95 1 VU/30s | P95 5 VU/2 phút | Mẫu ở lượt 5 VU |
|---|---:|---:|---:|
| Tin hội viên | 105,10 ms | 204,93 ms | 429 |
| Bài B2B | 318,36 ms | 323,80 ms | 429 |
| Gợi ý đã lưu | 222,49 ms | 274,12 ms | 429 |
| Đăng nhập | 225,80 ms | 310,80 ms | 2 |

Hai lượt đạt threshold; lượt 5 VU có 1.287 request nghiệp vụ thành công 100%. Số mẫu login quá ít để kết luận khả năng chịu tải đăng nhập. Chưa đo HTTPS, thanh toán, AI hỏi đáp hay AI matching mới. Dataset hiện có 7 doanh nghiệp và một hiệp hội ACTIVE; chưa phải seed D1 ≥20 doanh nghiệp. Đây là baseline trên máy local, không suy ra hiệu năng VPS hoặc kho dữ liệu lớn.

Báo cáo tổng hợp: `RESULTS-2026-10-21.json`; dữ liệu chi tiết riêng tại `.artifacts/codex-g2/load/`. Chạy lại sau khi được phép:

```powershell
services/ai-service/.venv/Scripts/python.exe tests/load/run_local_docker.py --authorized --runtime <JSON-riêng-email-password-tenantId> --vus 1 --duration 30s --output <thư-mục-kết-quả-mới>
services/ai-service/.venv/Scripts/python.exe tests/load/run_local_docker.py --authorized --runtime <JSON-riêng-email-password-tenantId> --vus 5 --duration 2m --output <thư-mục-kết-quả-mới>
```

Runner đặt `LOAD_DOCKER=1` để chấp nhận đúng `host.docker.internal`, được ánh xạ về host bằng Docker. Guard Development vẫn bắt buộc; không chấp nhận hostname production. Không chạy hai baseline cùng lúc và không restart BE trong lượt đo.

## Ghi nhận G1 trước khi runtime sẵn sàng

- k6 v2.3.0 lấy từ release chính thức và xác minh checksum nội bộ; không in digest.
- 3 kiểm thử harness đạt: đủ các kịch bản/metric, SSE 200 chứa lỗi phải làm lượt chạy thất bại, Production bị chặn trước HTTP. Harness chạy với máy chủ HTTP giả lập trên loopback; số đo của harness không đại diện BizConnect.
- **Chưa có P95 hệ thống thật:** tại lúc kiểm tra, Gateway 5000/5001, Web 5173 và Traefik 8088 không lắng nghe. Không khởi chạy thay antigravity, không tạo container.
- Còn cần antigravity bàn giao runtime và fixture có provider thanh toán dev. Sau đó chạy baseline 1 VU trước, rồi 5 VU/2 phút, lưu report và đối chiếu 500 ms. Nếu chỉ bật read thì báo rõ chưa đo thanh toán và AI.

## Kiểm thử chính bộ script

```powershell
$env:K6_TEST_BINARY = '<đường-dẫn-k6-đã-xác-minh>'
services/ai-service/.venv/Scripts/python.exe -m unittest discover -s tests/load -p test_*.py -v
```

Không dùng số đo hoặc nội dung mock làm báo cáo hiệu năng của ứng dụng.
