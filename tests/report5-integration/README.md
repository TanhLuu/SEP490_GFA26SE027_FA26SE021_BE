# Report 5 — BE Integration, đợt đầu 29/10/2026

Source đã được ghép vào repo BE trên nhánh `feature/capstone-completion` cùng bộ Unit. Chạy chung/riêng bằng [runner của repo](../README.md).

Rà đủ **195 ca dự kiến → 122 kịch bản Integration + 2 ca chuyển FE/E2E**. Xem [đối chiếu từng ca](audit-195.md) và [kế hoạch JSON](reduced-plan.json).

**46 test tự động trong đợt đầu** gồm 8 service .NET, AI và Gateway. Đây là bộ đã triển khai, không phải toàn bộ 122 kịch bản đã xong. Trạng thái chi tiết nằm trong `reduced-plan.json`; không đánh dấu pass thay cho phần chưa làm.

| Suite | Test mới |
|---|---:|
| IAM | 5 |
| Platform-Tenant | 6 |
| Company-Membership | 5 |
| Billing-Payment | 11 |
| Community-Event | 4 |
| B2B-Networking | 4 |
| Notification | 3 |
| Insights-Audit | 3 |
| AI | 3 |
| Gateway | 2 |
| **Tổng** | **46** |

## Chạy Integration riêng

Có thể chọn đúng một service bằng `-Service`; xem [CI/CD và ví dụ chạy từng service](../README.md#cicd). Service .NET không cần Python; Gateway không cần PostgreSQL/Docker. AI cần Python 3.12 đã cài runtime AI + pytest. Bỏ `-Service` (mặc định `All`) để chạy toàn bộ với .NET 8, Docker và Python như trước. Từ gốc repo BE:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./tests/report5-integration/run.ps1 `
  -Python 'E:/Project/SEP490/SEP490_GFA26SE027_FA26SE021_BE/services/ai-service/.venv/Scripts/python.exe' `
  -Docker 'E:/WorkDev/Docker/DockerDesktop/resources/bin/docker.exe'
```

Đường dẫn Python/Docker là môi trường hiện tại; máy khác truyền đường dẫn tương ứng. Python dùng dependencies của venv, nhưng `app` phải được import từ source của worktree đang kiểm thử.

Runner tạo container `pgvector/pgvector:pg18` riêng, cổng loopback ngẫu nhiên, không mount dữ liệu ứng dụng. Mỗi fixture tạo DB `report5_it_<guid>`, chạy migration hiện có rồi xóa DB đó. Cuối lượt chạy runner kiểm nhãn ownership trước khi xóa đúng container đã tạo. Không đọc connection string ứng dụng để chọn DB kiểm thử, không reset/seed/sửa DB chương trình.

Riêng B2B và Insights giữ tên `b2b_networking_db`, `insights_audit_db` trong container kiểm thử vì production DI bắt buộc đúng tên. Fixture chỉ được xóa DB nếu chính lần khởi tạo của nó đã tạo thành công; gặp DB có sẵn sẽ dừng và không xóa. Đây vẫn là DB trong cluster tạm, không phải DB ứng dụng.

API dùng composition/middleware thật qua WebApplicationFactory. Các hosted worker được tắt trong HTTP fixtures; các phép kiểm consumer/worker chưa viết không được coi là đã chạy. Factory kiểm connection string của DbContext trước khi cho gửi HTTP. IAM dùng RSA sinh trong bộ nhớ; AI dùng RSA fixture để kiểm chữ ký thật. Billing test payer thay duy nhất port xác minh IAM bằng identity fixture, giữ pipeline và repository thực. Settlement tests giữ actual PayOsClient/HMAC; chỉ thay runtime merchant và HTTP transport bằng fixture. Company chạy consumer handler/store thật với Billing read port fixture, chưa kiểm RabbitMQ delivery/ACK. Gateway chạy Ocelot thật với Kestrel downstream cục bộ. Không gọi PayOS/FCM/SMTP/model thương mại.

## Phạm vi và phần còn thiếu

- Giữ nguyên nội dung **295 Unit** của Antigravity. Chạy riêng Unit bằng `tests/run-tests.ps1 -Suite Unit`; 42 Unit Platform nay thuộc project Unit riêng.
- Không thay schema/code sản phẩm, không commit/push. Các migration cũ chỉ chạy trong DB kiểm thử tạm.
- Có kiểm tra webhook settlement, consumer handler replay và concurrent ballot với DB thật. Các kiểm tra unique/CHECK/FK nền **không tự thay thế** những luồng chưa làm như quota, private-file authorization, broker delivery hoặc worker lease.
- Hai tập biến thể thuần logic không viết lại: cửa sổ QR/khác sự kiện, và validate kiểu/min-max policy AI. Vẫn giữ kiểm nối HTTP/DB, version conflict và side effect.
- Hai ca chuyển tầng: deep link notification mất quyền; redirect trình duyệt báo thành công. Giữ yêu cầu kiểm thử ở FE/E2E, chưa tạo/chạy E2E trong lượt này.
- Ưu tiên tiếp: checkout create/recovery và merchant config; event consumer và tranh chỗ/hạn mức; authority AA/NS/SA và tệp riêng; broker/worker lease, cache/realtime và streaming. Xem trạng thái từng dòng trong audit, không suy coverage từ số test.

Kết quả chạy, log/TRX/JUnit và ghi nhận lỗi được lưu ngoài source theo `ResultsDirectory` của runner.
