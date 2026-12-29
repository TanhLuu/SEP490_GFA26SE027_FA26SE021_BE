# Kiểm chứng B2B biệt lập

CI/CD của backend: `build-images.yml` chọn service bằng `select_images.py` rồi gọi khuôn chung `service-ci.yml` (build, unit/integration test, đẩy image); `deploy-vps.yml` triển khai lên VPS sau khi build đạt. Mọi job chạy trên máy GitHub `ubuntu-24.04`, không cần runner local. Kết quả test ghi vào run summary; cache Docker dùng GHCR. Tổng quan và cách chạy tay: [docs/van-hanh/CI-CD.md](../../docs/van-hanh/CI-CD.md).

`run_b2b_tests.py` là bộ kiểm chứng B2B riêng, không được gọi bởi workflow CI/CD service hiện tại. Chỉ chạy sau khi có quyền tạo/dọn tài nguyên test:

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/ci/run_b2b_tests.py --authorized
```

Runner tạo PostgreSQL 18 và Redis 8.2 biệt lập trên cổng loopback ngẫu nhiên; mật khẩu sinh riêng và không in ra. Role PostgreSQL chỉ có CREATEDB, không có SUPERUSER/CREATEROLE. Fixture tạo và dọn DB tự sinh trên server này. Redis backplane không dùng Redis ứng dụng. Cuối lượt, runner kiểm tra ID và nhãn trước khi dọn đúng container test của nó. Kết quả TRX và summary nằm trong `.artifacts/codex-g1/b2b-postgres/`; báo cáo chỉ tính TRX mới của lượt hiện tại. Không dùng artifact cũ làm bằng chứng đạt. Nếu process bị kill cứng, người vận hành kiểm tra container có nhãn `bizconnect.purpose=codex-g1-b2b-tests` trước khi dọn, không dùng lệnh xóa hàng loạt.

Fixture HTTP không tự chạy worker lifecycle hoặc gửi thông báo từ cấu hình Development của máy. Các test expiry/dispatcher gọi nghiệp vụ đó trực tiếp với đồng hồ và upstream được kiểm soát. Không bỏ assertion về quyền, rollback, serializable hoặc race một thắng/một xung đột để ép test xanh.

Kiểm tra cấu hình CI/CD tại local:

```powershell
cd deploy/ci; ../../services/ai-service/.venv/Scripts/python.exe -m unittest test_workflows test_select_images
powershell -NoProfile -ExecutionPolicy Bypass -File deploy/ci/test-integration-runner.ps1
```

Kiểm tra workflow cần PyYAML trong môi trường Python dùng để chạy. Bộ kiểm tra runner dùng command giả để xác nhận chọn suite, truyền `NoBuild`, xử lý test lỗi/thiếu kết quả và bảo vệ cleanup; không gọi Docker hay DB thật và không thay thế kết quả Integration thực tế.
