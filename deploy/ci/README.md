# Kiểm chứng B2B biệt lập

`run_b2b_tests.py` dùng cùng đường chạy local và hai workflow B2B. Chỉ chạy sau khi có quyền tạo/dọn tài nguyên test:

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/ci/run_b2b_tests.py --authorized
```

Runner tạo PostgreSQL 18 và Redis 8.2 biệt lập trên cổng loopback ngẫu nhiên; mật khẩu sinh riêng và không in ra. Role PostgreSQL chỉ có CREATEDB, không có SUPERUSER/CREATEROLE. Fixture tạo và dọn DB tự sinh trên server này. Redis backplane không dùng Redis ứng dụng. Cuối lượt, runner kiểm tra ID và nhãn trước khi dọn đúng container test của nó. Kết quả TRX và summary nằm trong `.artifacts/codex-g1/b2b-postgres/`; báo cáo chỉ tính TRX mới của lượt hiện tại. Không dùng artifact cũ làm bằng chứng đạt. Nếu process bị kill cứng, người vận hành kiểm tra container có nhãn `bizconnect.purpose=codex-g1-b2b-tests` trước khi dọn, không dùng lệnh xóa hàng loạt.

Fixture HTTP không tự chạy worker lifecycle hoặc gửi thông báo từ cấu hình Development của máy. Các test expiry/dispatcher gọi nghiệp vụ đó trực tiếp với đồng hồ và upstream được kiểm soát. Không bỏ assertion về quyền, rollback, serializable hoặc race một thắng/một xung đột để ép test xanh.
