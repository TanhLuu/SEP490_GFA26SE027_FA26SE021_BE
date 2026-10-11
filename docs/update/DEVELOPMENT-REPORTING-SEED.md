# Dữ liệu Development cho báo cáo Insights

## Phạm vi và kết quả

Dataset `reporting-activity-v1`, ngày neo UTC **2026-10-11**. Đã chạy trên PostgreSQL local `localhost:5432`, schema `public`, trong các database có sẵn. Đây là **dữ liệu mô phỏng**, không phải số liệu vận hành hoặc giao dịch thật.

Dùng hai hiệp hội hiện có:

- `de900000-0000-4000-8000-000000000101` — Development Association A.
- `de900000-0000-4000-8000-000000000102` — Development Association B.

Giữ ba Company ACTIVE, account/role/permission và ba Membership ACTIVE hiện có. Không đổi tên hoặc trạng thái các bản ghi cũ.

| Nhóm dữ liệu mới | Số lượng | Nội dung |
|---|---:|---|
| Sự kiện | 16 | 8 COMPLETED, 2 OPEN, 2 PUBLISHED, 2 DRAFT, 2 CANCELLED |
| Lịch trình | 32 | Hai nội dung chương trình cho mỗi sự kiện |
| Đăng ký | 15 | CONFIRMED; chỉ dùng hội viên ACTIVE của đúng tenant; sự kiện miễn phí |
| Điểm danh | 9 | MANUAL cho sự kiện đã diễn ra; có đăng ký nhưng không tham dự |
| Danh mục nội dung | 2 | Một danh mục mẫu cho mỗi hiệp hội |
| Bài viết | 6 | 4 PUBLISHED, 2 DRAFT |
| Khảo sát | 4 | 2 CLOSED, 2 OPEN, không ẩn danh |
| Câu hỏi / phản hồi / câu trả lời | 8 / 6 / 12 | Rating 1–5 và nhu cầu hỗ trợ doanh nghiệp |
| Nhu cầu B2B / scope | 6 / 6 | Tìm nhà cung cấp và dịch vụ quản lý kho; ACTIVE/CLOSED |
| Cơ hội thương mại | 4 | 2 OPEN, 2 DRAFT |
| Kết nối / context / conversation | 1 / 1 / 1 | Hai Company cùng là hội viên ACTIVE của hiệp hội A |
| Lịch sử kết nối | 2 | PENDING → CONNECTED |
| Lịch hẹn / người tham gia / lịch sử | 3 / 6 / 3 | 2 COMPLETED, 1 PROPOSED; có phản hồi ACCEPTED/PENDING |
| Kết quả kết nối | 2 | FOLLOW_UP và POTENTIAL_PARTNER; không tuyên bố ký hợp đồng thật |
| Membership nhập mẫu / lịch sử | 3 / 3 | ADMIN_IMPORT, PENDING_FEE; chưa kích hoạt |
| Quy tắc phí hội viên | 2 | YEARLY; A 600.000, B 900.000; không sửa rule cũ |
| Hóa đơn / dòng hóa đơn / lịch sử | 3 / 3 / 7 | 2 ISSUED, 1 OVERDUE; paid_amount = 0 |

**Tổng cộng: 166 bản ghi nguồn mới**, gồm Community 110, B2B 35, Company 6, Billing 15.

Đánh dấu `[SEED DEV]` trong tiêu đề, mô tả hoặc lịch sử phù hợp. Invoice number bắt đầu `SEED-DEV-20261011`. UUID được sinh xác định từ namespace + ngày neo + thực thể.

## Cách chạy lại

Script: `tools/development/seed_reporting_activity.py`. Sử dụng Python venv AI hiện có với `asyncpg`. Không thêm dependency vào service khác.

Cấu hình tạm `BIZCONNECT_LOCAL_PG_PASSWORD` ở môi trường của process. Username mặc định `postgres`, có thể đặt `BIZCONNECT_LOCAL_PG_USER` cho role local được cấp quyền. Script chỉ kết nối localhost:5432 và các database đã nêu; không hỗ trợ host từ xa.

Xem kế hoạch, chỉ đọc:

```powershell
& services/ai-service/.venv/Scripts/python.exe tools/development/seed_reporting_activity.py --environment Development --anchor-date 2026-10-11
```

Chạy insert-only:

```powershell
& services/ai-service/.venv/Scripts/python.exe tools/development/seed_reporting_activity.py --environment Development --anchor-date 2026-10-11 --apply
```

**Luôn giữ cùng ngày neo để chạy lại dataset này.** Ngày khác sinh dataset khác, không phải thao tác refresh. Không chạy thường xuyên hoặc tích hợp tự động vào startup.

Script kiểm tra các hiệp hội/account/hội viên nguồn đang ACTIVE, dùng transaction và advisory lock. Toàn bộ insert phải qua các constraint hiện có trước khi bắt đầu commit từng database. Không có distributed transaction: nếu lỗi trong giai đoạn commit, kiểm tra evidence và chạy lại cùng ngày neo. Bản ghi đã tồn tại luôn được giữ nguyên, kể cả khi đã được người dùng sửa; script không UPDATE, DELETE, DROP hoặc TRUNCATE.

Các Membership mới là bản ghi nhập lịch sử phục vụ Development, không phải chứng cứ đã chạy qua luồng nộp/duyệt hồ sơ. Không tạo tài liệu đăng ký giả hay gọi email invitation.

## Đồng bộ và kiểm chứng

Đã chạy adapter `--sync-insights` hiện có cho Company, Community, B2B và Billing ở cả hai tenant, kỳ **2026-09-12T00:00Z đến 2026-10-12T00:00Z**. Adapter đọc dữ liệu nguồn bằng S2S và ghi projection; không chèn trực tiếp số liệu báo cáo tùy ý.

- 8 lượt đồng bộ PASS, 322 snapshot được capture/update, 40 audit evidence mới.
- Chạy seed lần hai: **0 insert**, 166 bản ghi đã tồn tại được giữ nguyên.
- Hash các bản ghi nguồn trước seed: giữ nguyên sau seed.
- Metadata schema các database nguồn: không đổi.
- Liên kết đăng ký với hội viên ACTIVE đúng tenant, thời gian điểm danh, scope B2B và hóa đơn PENDING_FEE: PASS. Mỗi tier chỉ có một rule phí đang hiệu lực.
- Không tạo account, database, schema hoặc migration.
- Không phát Outbox, gửi email, tạo PaymentTransaction, gọi MoMo/VNPAY/Refund hoặc giả lập PAID.
- Không tạo điểm engagement AI giả; phần này cần AI thực thi theo entitlement và nguồn hoạt động hiện có.

Evidence local: `.artifacts/insights-hardening/seed-report.json`, `seed-idempotence.json`, `seed-preservation.json`, `seed-link-verification.json`.

Đã đọc kết quả bằng `ReportingStore` trong transaction READ ONLY: 3 Membership ACTIVE, 6 Membership tạo trong kỳ (3 cũ + 3 mới), 16 Event tạo trong kỳ, 15 đăng ký CONFIRMED, 9 điểm danh, 6 phản hồi khảo sát, 5 bài PUBLISHED (1 cũ + 4 mới), 6 nhu cầu B2B, 4 cơ hội, 1 kết nối, 3 lịch hẹn, 2 outcome. PAYMENT của A/B lần lượt có 1/2 invoice chưa thanh toán, 0 PAID. Render 4 nhóm PLATFORM/MEMBERSHIP/EVENT_AND_COMMUNICATION/TRADE_PROMOTION × CSV/XLSX/PDF: 12 lượt PASS; chưa chạy browser/download E2E.

## Lưu ý khi xem báo cáo

Chọn kỳ từ **12/09/2026 đến 11/10/2026**, hoặc kỳ tương ứng theo UTC. Snapshot đếm trạng thái hiện tại; EVENT_CREATED, ATTENDANCE_RECORDED, SURVEY_RESPONSES và OUTCOMES đếm hoạt động theo ngày trong kỳ.

Insights tổng hợp tenant A/B trên Backend. PAYMENT của từng tenant hiển thị hóa đơn chưa thanh toán; không có PAYMENT_COLLECTED vì chưa có giao dịch được xác thực. Doanh thu phí nền tảng và báo cáo AI không được giả lập để làm màn hình đầy dữ liệu.

Process Community/Platform đang dùng build cũ có thể chưa phát EVENT_TOTAL/TENANTS_TOTAL mới; nạp lại build service nếu cần hai chỉ số đó. Các chỉ số hoạt động đã được đồng bộ từ source đang chạy.

Không commit/push trong task seed này. Chỉ thêm script Development và tài liệu; không sửa business logic hoặc Web/Mobile.
