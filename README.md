# BizConnect Backend

Để máy mới tự có dữ liệu như máy hiện tại: chuyển gói riêng `bundle.zip`, giải nén theo [hướng dẫn demo snapshot](deploy/demo-snapshot/README.md), rồi chạy `docker compose up -d --build`. Entry point ở gốc đợi phục hồi đủ 9 DB và file trước khi khởi động API.

Hướng dẫn đầy đủ từ máy mới đến khởi động và sử dụng hệ thống nằm ở [deploy/README.md](deploy/README.md).

Tài liệu giải thích cách cài Docker trên Ubuntu, chuẩn bị cấu hình và pgvector, container/database/volume được tạo, mật khẩu Grafana, hai model AI, Super Admin, cách chạy k6, kiểm tra lỗi, dừng/chạy lại và các override GPU/database.

Sau khi hoàn tất bước chuẩn bị trong hướng dẫn, chạy tại thư mục gốc BE:

```bash
docker compose up -d --build
```

Các tài liệu liên quan:

- [Mục lục toàn bộ tài liệu](docs/README.md).
- [API Design của chín service: controller .NET, router HTTP và gRPC AI](docs/api-design/README.md).
- [Vòng đời hiệp hội: khởi tạo, đình chỉ, đóng, mở lại và sơ đồ luồng](docs/nghiep-vu/VONG-DOI-HIEP-HOI.md).
- [Vòng đời tin tức, thông báo, khảo sát, biểu quyết, sự kiện và sơ đồ luồng](docs/nghiep-vu/VONG-DOI-CONG-DONG.md).
- [Cấu hình backend lần đầu và các khóa/trust](docs/cai-dat/CAU-HINH-BACKEND-LAN-DAU.md).
- [Database startup và migration](docs/cai-dat/DATABASE-STARTUP.md).
- [Vận hành model AI](docs/ai/AI-MODEL-RUNTIME.md).
- [Fixture, credentials và kết quả k6](tests/loadtests/README.md).
- [Theo dõi VPS hằng ngày: container, autoheal, blue-green, sao lưu, tự cập nhật](docs/van-hanh/THEO-DOI-VPS.md).

Cấu hình Compose hiện tại dùng môi trường Development. Web/Mobile được chạy hoặc triển khai từ repository frontend riêng.
