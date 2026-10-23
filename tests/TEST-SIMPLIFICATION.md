# Rà soát và tối giản test — 22/10/2026

**Đính chính 23/10/2026:** nội dung “36 ca BE” dưới đây là phạm vi smoke/báo cáo v1, **không đáp ứng yêu cầu mới là rút gọn source BE rồi ghi đủ mọi ca còn giữ vào ba mẫu**. Đợt cũ mới giảm 56 ca BE .NET/AI, chưa biến toàn bộ BE thành 36 ca. Đã đọc lại ba mẫu và đơn đồ án, lập [khung v2 gồm 202 ca / 24 nhóm](../../plans/report5-tc-scope-20261023.md); đây mới là thiết kế, chưa xóa/sửa source và chưa có kết quả chạy v2. Giữ nguyên số liệu lịch sử bên dưới để không sửa lại bằng chứng cũ.

**Phạm vi mới nhất người dùng chốt:** ba mẫu Report 5 chỉ kiểm thử BE. Bộ báo cáo đã chuyển từ 50 ca có Web/mobile sang 36 ca BE (20 Unit, 8 tích hợp API, 8 hệ thống/hạ tầng). Phần quét/gộp Web/mobile dưới đây là lịch sử đợt trước; không tiếp tục mở rộng test giao diện để phục vụ báo cáo.

**Cập nhật tiếp theo:** theo yêu cầu giảm trực tiếp số test FE, đã chọn lại bộ Web/mobile gọn hơn và xóa các ca không giữ. Xem [biên bản Web/mobile](FE-TEST-REDUCTION.md) để biết số lượng, phạm vi và kết quả mới nhất. Các con số 737 Web/267 mobile ở dưới là kết quả trước lần rút gọn này; đợt mới không thay đổi bộ Report 5 BE.

Đã quét cấu trúc **466 file có khai báo test** C#, Python, TypeScript và Dart trong BE, Web, mobile; đọc các nhóm dữ liệu ứng viên trước khi gộp. Đây là kiểm kê nguồn bằng cú pháp và rà các nhóm ứng viên, không phải tuyên bố đã đọc thủ công từng assertion. Không coi số test là số yêu cầu nghiệp vụ, không xóa test chỉ để khớp số dòng của Excel.

## Thay đổi trong test hiện có

| Phần | Nhóm được chỉnh | Số ca bớt đi |
|---|---|---:|
| BE .NET | SĐT IAM; biên số tiền Billing; mã check-in sai; JSON FCM sai; chuẩn hóa IP; timeout Insights sai | 28 |
| AI | Chính sách token sai; embedding sai; thông tin gia hạn sai; hợp nhất kiểm tra đuôi tệp từ hai file | 28 |
| Web | Trường hồ sơ doanh nghiệp; SĐT; đường dẫn quay về thanh toán; biên số tiền | 49 |
| Mobile | SĐT tài khoản; mã số thuế và SĐT doanh nghiệp | 18 |
| **Tổng do đợt này chỉnh** | **Gộp theo quy tắc, giữ dữ liệu thử** | **123** |

Các file/nhóm trực tiếp được chỉnh có **243 ca trước, 120 ca sau**. Đây là số ca trong các nhóm đó, không phải tổng test của ba repo. Từng giá trị thử vẫn được kiểm tra: .NET dùng `Assert.Multiple`, Web dùng `expect.soft`, Dart kiểm tra toàn bộ kết quả trong danh sách, Python giữ bảng dữ liệu trong từng hàm test.

Hai hàm kiểm tra loại tệp trong `test_association_document_policy.py` được bỏ vì cùng gọi một quy tắc đã có trong `test_knowledge_scale.py`. Toàn bộ tên tệp cũ được đưa sang nhóm chung; nhóm từ chối vẫn kiểm tra cả mã lỗi và HTTP 415. Các kiểm tra số trang, metadata Word, đọc DOC thật, tệp giả dạng, giới hạn dung lượng và timeout vẫn giữ.

Không thay đổi code nghiệp vụ, API, DB, bộ lọc mặc định của CI hoặc thêm `skip`. Không gộp các luồng độc lập về vai trò, tenant, thanh toán, hội thoại hay xử lý đồng thời thành một ca chung.

## File test đã chỉnh

- .NET, trong `services/<service>/tests/<project>/`: IAM và Billing `InputHardeningTests.cs`; Community `VenueCodeTests.cs`; Notification `FcmConfigurationTests.cs`; Insights `AuditIpTests.cs`, `EngagementTimeoutTests.cs` (đều thuộc project UnitTests tương ứng).
- AI, trong `services/ai-service/tests/`: `test_usage_policy.py`, `test_completion_contracts.py`, `test_engagement_risk_contract.py`, `test_association_document_policy.py`, `test_knowledge_scale.py`.
- Web, trong `tests/features/`: `companyProfileValidation.test.ts`, `inputHardening.test.ts`, `paymentRecovery.test.tsx`.
- Mobile: `test/features/auth/input_hardening_test.dart`, `test/features/company/company_profile_validation_test.dart`.

## Các nhóm phải giữ

- Đăng nhập, MFA, phiên, phân quyền SA/AA/Business, không lộ bí mật.
- Cách ly hiệp hội: RLS, schema, scope HTTP, tên miền, truy cập chéo và ghi trái quyền.
- Đơn gia nhập, gói hội viên, kỳ trả trước, nhắc gia hạn, duyệt hồ sơ.
- Hóa đơn, chữ ký PayOS, callback, chống trùng, đối soát và trạng thái do BE xác nhận.
- Sự kiện, điều kiện người nhận, khảo sát, bình chọn, QR/check-in và ranh giới thời gian.
- B2B, chat, chặn/bỏ chặn, catalog, điều kiện ghép đối tác và lịch hẹn.
- AI: nguồn bằng chứng, phạm vi tài liệu, câu nối tiếp, dữ liệu riêng, ngân sách token, cache, xóa tài liệu và chống ghi lại dữ liệu đã xóa.
- Engagement ML: đặc trưng/nhãn, phiên bản, dự phòng, không suy diễn xác suất khi thiếu dữ liệu.
- Redis, broker, retry, idempotency, backup/restore, reverse proxy, triển khai và kiểm tra bộ chạy tải.

Test ngăn tính năng cũ quay lại vẫn có mục đích; không tự động coi chúng là code chết. Không phát hiện bản sao hoàn toàn trong cùng file/ngữ cảnh bằng quét cú pháp; điều này không chứng minh không còn mọi trùng lặp về ý nghĩa giữa các file.

## Bằng chứng và giới hạn

Bằng chứng trước/sau, TRX, JUnit XML và Vitest JSON của đợt này nằm trong `.artifacts/test-simplification/`. Log thô là dữ liệu chẩn đoán riêng, không đưa nguyên văn vào báo cáo.

Số kiểm kê cú pháp chỉ dùng tìm ứng viên; `Theory`, `each`, vòng lặp đăng ký test và fixture sinh động có thể khiến số test thu thập thực tế khác số hàm trong source. `inventory.csv` ghi số khai báo/ước lượng theo file; `summary.json` ghi kết quả từ công cụ chạy test.

Các thay đổi System Health/observability do bên khác làm song song được giữ nguyên và không tính vào mức giảm 123 ca. Không dùng kết quả cũ để bù cho lượt chạy lỗi hoặc thiếu môi trường.

## Kết quả chạy trong đợt này

| Bộ | Kết quả |
|---|---|
| IAM unit | 73 đạt |
| Company unit | 387 đạt |
| Billing unit | 224 đạt |
| Community unit | 127 đạt |
| B2B unit | 83 đạt |
| Notification unit | 72 đạt |
| Insights unit | 150 đạt |
| Platform đầy đủ, PostgreSQL/Redis tạm | 228 đạt |
| Gateway | 51 đạt, 2 test Redis bỏ qua do thiếu cấu hình riêng |
| AI đầy đủ, PostgreSQL/pgvector tạm | **651 đạt, 1 test Redis bỏ qua**; 5 file AI chỉnh trực tiếp có 74 ca đạt |
| Web Vitest đầy đủ | **737 đạt** |
| Web lint | 0 lỗi, 2 warning có sẵn ở BenefitDefinitionsPage/SupportPages |
| Web typecheck và build | **Chưa đạt**: TS2532 trong HealthTrendChart.tsx dòng 122 và 124, file đang thuộc phần Claude; đã ghi yêu cầu phối hợp |
| Mobile đầy đủ và analyze | **267 test đạt**, analyze không có vấn đề |
| Công cụ backup, Traefik, webhook dev, CI, seed, bộ chạy Report5 và k6 | 63 test chính đạt sau khi cung cấp đường dẫn k6; 14 subtest đạt, không cộng thành ca nghiệp vụ |
| Đối chiếu SQL RLS với mẫu chuẩn | 1 đạt; đây là kiểm tra nguồn, không phải diễn tập RLS trên DB thật |

Tổng unit .NET đã chạy là **1.116 ca đạt**; không cộng các lần chạy riêng trùng lặp vào tổng. Không tuyên bố đã chạy mọi integration test của mọi service: các bộ Company/IAM/Billing/Community/B2B/Notification/Insights tích hợp chuyên biệt và các ca ST trên thiết bị/hạ tầng thật không được chạy lại toàn bộ trong đợt này.

Lượt AI đầy đủ đầu tiên thiếu cấu hình DB test nên có lỗi môi trường. Sau khi cấp PostgreSQL biệt lập, có hai test hết thời gian chờ khi nhiều bộ cùng chạy; hai test đó đạt khi chạy riêng. Sau đó **chạy lại nguyên bộ AI** với tải máy thấp hơn: 651 đạt, 1 bỏ qua. Giữ cả bằng chứng lượt lỗi, lượt chạy riêng và lượt xác nhận đầy đủ; không tăng timeout, không tắt kiểm tra. K6 harness ban đầu thiếu `K6_TEST_BINARY`; ba test đạt khi trỏ đúng k6 2.3.0 đã có trên máy. Các test harness này không đo hiệu năng ứng dụng thật.

Đã dùng container/DB kiểm thử được người dùng cho phép; các container do lượt AI/Platform tạo đã được dọn theo đúng ID/nhãn của lượt chạy. Không thay đổi DB ứng dụng, không restart service ứng dụng.

Trong lúc kiểm thử, HEAD của cả ba repo được tiến trình khác cập nhật và đã chứa các chỉnh sửa test này. Codex không chạy lệnh commit/push và không hoàn tác các commit phát sinh song song.
