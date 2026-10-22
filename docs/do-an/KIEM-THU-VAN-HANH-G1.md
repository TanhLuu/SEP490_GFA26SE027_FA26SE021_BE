# Bằng chứng G1 của Codex — 21/10/2026

Phạm vi: CI N9, test B2B Q1, Traefik T3, backup/khôi phục N6. Không commit/push. Không sửa, reset hoặc restore đè DB ứng dụng. Người dùng đã cho phép Traefik, backup, hai DB tạm và fixture DB/container test biệt lập.

## Kết quả đã đo

| Hạng mục | Bằng chứng | Kết quả và giới hạn |
|---|---|---|
| CI | `deploy/ci/test_workflows.py` | 5 test đạt. Thêm nhánh hiện tại, dependency Tenancy; lint định dạng advisory, correctness/test/build blocking. Chưa có kết quả GitHub Actions remote. |
| B2B | `.artifacts/codex-g1/b2b-postgres-rerun3/summary.json`, TRX cùng thư mục | 139/139 đạt, 0 lỗi, 0 bỏ qua; PostgreSQL 18 và Redis 8.2 thật, biệt lập. Container test đã dọn đúng ID/nhãn. |
| Độc lập ngày chạy | `MeetingTests.cs` | Vòng đời HTTP đầy đủ với TimeProvider giả năm 2020 và 2040. Tạo, chấp nhận, đổi lịch, hoàn tất và tiêu quyền lợi đều được kiểm tra. |
| Route Traefik | `deploy/traefik/test_routing.py`, `verify_native.py` | 7 unit + 4 integration native đạt: host, prefix, WebSocket, blue-green và healthcheck. Native upstream có kiểm soát; không thay cho nghiệp vụ thật. |
| Traefik container | `bizconnect-edge-traefik-1` | Healthy, UID 65532, không Docker socket/dashboard/access log. Image local dùng release chính thức vì Docker Hub bị lỗi EOF. |
| Web/Gateway qua edge | HTTP `/` và `/health/ready` với Host `localhost:8088`, `hbba.localhost:8088` | Cả bốn request trả 200. Web HTML tới đúng upstream; Gateway chạy thật. Chưa kiểm chứng đăng nhập và toàn bộ API nghiệp vụ, chưa kiểm chứng T6 của Claude. |
| Backup/cron | `deploy/backup/test_*.py` | 15 test đạt, gồm quyền file runtime, retention, integrity, single transaction và chặn đích sai/nonempty. |
| Cron thực tế | `.artifacts/codex-g1/backup-output/` | Tự tạo đủ 9 archive. Lịch diễn tập một phút đã trả về 02:00 UTC hằng ngày. Container healthy; pgpass 0600, thư mục runtime 0700. |
| Full restore PostgreSQL | `.artifacts/codex-g1/restore-full-summary.json` | Community restore vào DB tạm: 28 bảng, số dòng từng bảng và định nghĩa cột/chỉ mục khớp; 240 constraint khớp sau chuẩn hóa cách deparse cast mảng literal varchar→text của PostgreSQL 18. |
| Restore một hiệp hội | DB tạm `bizconnect_restore_g1_tenant_20261021` đã tạo, còn trống | Chưa chạy: Community chưa có schema `t_<tenantId>` sau cutover. Không dựng schema giả thay bằng chứng. |

Hai DB tạm được giữ lại: `bizconnect_restore_g1_full_20261021` và `bizconnect_restore_g1_tenant_20261021`. DB full đã có dữ liệu; guard từ chối restore lần nữa, không làm sạch nó để chạy lại. Backup và runtime có dữ liệu nhạy cảm, không đưa artifact dump/secret vào Git hoặc tài liệu demo.

## Nguyên nhân test cũ và cách xử lý

Fixture cũ thiếu boundary quyền lợi mới, scope tenant cho lịch hẹn và ConnectionContext của chat. Catalog test chưa cập nhật các migration đã có. Test quyền gói còn coi metadata kết nối như nội dung chat, trái hành vi hiện tại: metadata được giữ, chat vẫn cần quyền gói ở đúng hiệp hội.

Worker lịch quét ngay lúc khởi động, còn worker notification có thể được bật bằng user secrets trên máy. Chúng tạo transaction thứ ba hoặc ReadCommitted trong test đang đồng bộ đúng hai HTTP mutation Serializable. Fixture nay dừng lịch chạy ngầm, còn maintenance/dispatcher được kiểm tra trực tiếp. Giữ nguyên các assertion về hai connection PostgreSQL, isolation Serializable, rollback, quyền truy cập, một thao tác thắng và một xung đột. Không đổi production để test qua.

Redis test trước đây cố định cổng của Redis ứng dụng. Nay bắt buộc cổng test từ runner, không có fallback, kiểm tra gửi SignalR giữa hai server thật. Runner được dùng chung trong hai workflow B2B để tránh test Redis bị bỏ qua trên CI.

## Chạy lại và vận hành

- [CI và runner](../../deploy/ci/README.md)
- [Traefik, local và TLS/VPS chưa bật](../../deploy/traefik/README.md)
- [Backup và restore có bảo vệ đích](../../deploy/backup/RUNBOOK.md)

Gateway Development lắng nghe HTTP 5001, Web 5173 để Docker truy cập được. Chỉ Gateway/Web được mở cho smoke này; không khởi động lại service nghiệp vụ hay tự áp migration. Log/PID local nằm trong `.artifacts/codex-g1/local-upstreams/`; phối hợp antigravity trước khi đổi runtime hoặc chiếm lại cổng.

## Điều kiện còn lại để chốt G1

Claude cần xác nhận cutover Community, test hai hiệp hội cô lập và tên schema READY; sau đó Codex mới dump/restore riêng schema vào DB tạm còn trống. API ML phải thực sự trả xác suất/phiên bản model và Web hiển thị dữ liệu đó. Chưa có bằng chứng cho các mục này, nên chưa đánh dấu toàn G1 hoàn tất và chưa sang G2. N10/TLS chỉ chuẩn bị vì chưa có VPS/tên miền; k6 và P95 thuộc giai đoạn tiếp theo, chưa có số đo trong báo cáo này.
