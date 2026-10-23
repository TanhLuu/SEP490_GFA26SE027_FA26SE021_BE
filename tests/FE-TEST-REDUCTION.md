# Bộ test FE đại diện — cập nhật 23/10/2026

Theo yêu cầu giảm mạnh số test, Web/mobile hiện chỉ giữ **bộ smoke cho luồng chính**. Đây không phải bộ hồi quy chi tiết cho mọi chức năng. Ba mẫu Report 5 vẫn chỉ dùng test BE.

## Số lượng thực tế

| Giao diện | Ban đầu | Trước đợt này | Hiện tại | Kết quả |
|---|---:|---:|---:|---|
| Web | 737 | 109 | **60** | 60/60 đạt |
| Mobile Business | 267 | 101 | **50** | 50/50 đạt |
| Tổng | 1.004 | 210 | **110** | Đạt |

Đợt này bỏ trực tiếp 100 ca trong source: 49 Web và 51 mobile. Web còn 29 file có test; mobile còn 20 file. Đây là số ca công cụ thu thập khi chạy, không phải số hàm hoặc assertion. Không dùng `skip`, bộ lọc CI hoặc gộp nhiều luồng độc lập vào một test để giảm con số.

## Phạm vi giữ lại

- Đăng nhập, MFA, phiên/refresh, quyền truy cập và ngữ cảnh hiệp hội; Mobile vẫn chỉ dành cho Business.
- Hồ sơ/giấy tờ bắt buộc, một số luồng mua gói và thanh toán do BE xác nhận, giữ request khi cần thử lại.
- Khảo sát, bình chọn, đăng ký sự kiện; Mobile giữ kiểm tra QR đại diện.
- AI: đổi hiệp hội, request/hội thoại, đầu ra đã kiểm tra; Web giữ kiểm tra quản trị token đại diện.
- Kết nối, chat, chặn/bỏ chặn, gửi tệp, gợi ý đối tác và realtime.
- Thông báo; Web giữ dashboard/ML/biểu đồ, Mobile giữ push và một luồng hỗ trợ.

Đã bỏ thêm nhiều ca CRUD/cấu hình phụ, nhãn/định dạng, biến thể lỗi và kiểm tra riêng của từng trang. Một số màn hình AA/SA, danh mục, cấu hình, tài liệu và lịch hẹn không còn test FE riêng. Khi thay đổi những phần đó cần kiểm tra thủ công hoặc bổ sung ca thực sự cần thiết. Không tuyên bố mọi ca bị bỏ đều trùng hoặc có test BE tương đương.

Đã dọn import, fixture/helper và nhóm rỗng sau khi xóa ca. Không thay đổi chức năng ứng dụng, API, DB hoặc cấu hình CI trong đợt này. Bản sửa `HealthTrendChart.tsx` ở đợt trước được giữ nguyên.

## Kiểm chứng mới nhất

- Toàn bộ Web: **60/60 đạt**, 0 ca/nhóm lỗi, 0 bỏ qua, đủ 29 file; một worker, 92 giây.
- Web lint, typecheck, build: exit 0. Còn hai warning hooks cũ và cảnh báo bundle lớn hơn 500 kB; không tắt kiểm tra hoặc nâng ngưỡng để che cảnh báo.
- Toàn bộ mobile: **50/50 đạt**; analyze không có vấn đề.
- `git diff --check` hai FE sạch. Không sửa source ứng dụng Mobile hoặc thêm thay đổi ứng dụng Web trong đợt này.

Chạy từ repo tương ứng:

```powershell
# Web: chạy toàn bộ ca còn lại
npx.cmd vitest run --maxWorkers=1
npm.cmd run lint
npm.cmd run typecheck
npm.cmd run build

# Mobile: chạy toàn bộ ca còn lại
flutter test --concurrency=1
flutter analyze
```

## Bằng chứng và báo cáo

Quyết định giữ/bỏ, bản sao trước chỉnh, kết quả JSON và log riêng nằm trong `.artifacts/fe-test-reduction/round5/`: `selection.json`, `changes.json`, `mobile-changes.json`, `before/`, `web-results.json`, `web-checks.json`, `mobile-checks.json`, `static-checks.json`. Giữ bằng chứng các đợt trước; biên bản cũ được lưu tại `round5/audit-before.md`. Không đưa log thô vào báo cáo.

Report 5 giữ nguyên **36 ca BE** tại `tests/report5/catalog.py`: 20 Unit, 8 API, 8 hệ thống/hạ tầng. Không lấy 110 ca FE điền báo cáo BE. Không sửa ba file mẫu trường, không commit/push hoặc restart service ứng dụng.
