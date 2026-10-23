# Kết quả triển khai ngày 23/10/2026

Đã áp đúng hai SQL được người dùng duyệt: AI-UPGRADE.sql và PLATFORM-CATALOG-UPGRADE.sql. Không tạo bảng, DB hay container. AI public ở migration `d7c1e5f9a233`; bốn schema hiệp hội vẫn ở `c6b0d4e8f122`.

## Hành vi đã hoàn thiện

- **Trợ lý AI** chỉ quản chat hội viên và `AI_QUESTIONS_PER_MEMBER_MONTH`.
- **Phân tích nâng cao** quản báo cáo/tính điểm và `AI_ANALYSES_PER_MONTH`. Chỉ giải thích mới bằng model thành công tiêu lượt; tính điểm quy tắc/ML không tiêu lượt. Không cần bật Trợ lý AI để giải thích.
- **B2B** cấp quyền matching và giải thích matching độc lập. Không có hạn mức tổng lượt theo tháng; vẫn áp tần suất mỗi doanh nghiệp và số lời gọi model đồng thời của chính sách SA. Cache/replay/embedding lồng nhau kiểm tra đúng quyền của thao tác.
- SA thấy lượt giải thích dưới Phân tích nâng cao. Catalog cung cấp quan hệ tính năng–hạn mức và yêu cầu model; Web theo catalog, BE kiểm tra lại. B2B mới cần CHAT và EMBEDDING; hai phần AI có mức 0 không bắt chọn model chỉ để tính điểm.
- Lịch ngày/tháng, hạn mức sự kiện và các kỳ gói mới tính theo Việt Nam UTC+7. Web/mobile hiển thị và nhập biểu mẫu theo Việt Nam dù thiết bị ở múi giờ khác. HTTP/gRPC báo cáo nhận cửa sổ ngày Việt Nam; không trộn snapshot ngày UTC cũ.
- DB/API, chữ ký, TTL và so sánh thời điểm vẫn dùng UTC. Không dịch thời điểm hay tự dựng lại thống kê lịch sử; ngày kết thúc các kỳ gói đã mua giữ nguyên.

## An toàn dữ liệu và runtime

Hai DB AI và Platform được sao lưu mới, kiểm tra archive/manifest trước khi áp. Evidence: `.artifacts/ai-capability-time/deployment/backups-verified.json` và các archive cùng thư mục.

So sánh trước/sau SQL khi service dừng xác nhận giữ nguyên số hội thoại, tin nhắn, phân tích, execution; dữ liệu của bốn bảng phiên bản gói/quyền/quota/subscription cũng giữ nguyên. Hai hạn mức 0 của **Vip1** và **Gói phát triển Hiệp hội - Mẫu** không đổi. Không tự cấp chức năng chưa mua.

Đã restart đúng cổng: AI 5901, Platform 5201, Company 5301, Community 5401, B2B 5501, Billing 5601, Insights 5801. Cả 10 service gồm Gateway/IAM/Notification đạt readiness sau triển khai.

## Kiểm thử

| Bộ | Kết quả |
|---|---|
| Platform | 159 đạt; 42 test PostgreSQL chưa chạy do môi trường fixture riêng |
| Company | 394 đạt |
| Community | 130 đạt, gồm ranh giới tháng/năm Việt Nam |
| B2B | 83 đạt |
| Billing | 224 đạt |
| Insights | 144 đạt, gồm dịch truy vấn Npgsql lọc mốc ngày |
| AI | 602 đạt, 2 skip; 25 ca DB bị guard `AI_TEST_ISOLATED_DB` chặn trước khi truy cập DB, không coi là đã đạt |
| Web | 63/63; typecheck, lint không lỗi, build đạt |
| Mobile | 51/51; analyze không lỗi/cảnh báo |
| API đang chạy | 27/27 đạt |

API thật xác nhận ba projection riêng; chat bằng 0 vẫn matching được; 10 yêu cầu matching được nhận và yêu cầu thứ 11 trả `AI_RATE_LIMITED`; giải thích bằng 0 trả `AI_ANALYSIS_LIMIT_REACHED`; câu hỏi quá dài bị chặn trước execution; usage theo tháng Việt Nam. Cả HTTP và gRPC của Company, Community, B2B, Billing nhận ngày bắt đầu 17:00Z và từ chối cửa sổ cũ bắt đầu 00:00Z.

gRPC kiểm tra qua HTTPS và chứng thư public localhost đang có, giữ xác minh TLS; không hạ kiểm tra chứng thư. Lần thử đầu bằng HTTP/1 báo UNAVAILABLE là lỗi chọn cổng của script kiểm thử; sau khi dùng cổng HTTPS/HTTP2 đúng, toàn bộ 16 ca cửa sổ HTTP/gRPC đạt.

Log, kết quả JSON và script kiểm tra cục bộ tại `.artifacts/ai-capability-time/`. Không ghi token, mật khẩu hoặc khóa vào báo cáo. `git diff --check` đạt ở cả ba repo. Không commit/push.

## Giới hạn kiểm chứng

- Không bật fixture reset cho DB ứng dụng. 25 ca AI và 42 ca Platform cần chạy tiếp trên môi trường PostgreSQL dùng riêng trước khi gọi toàn bộ suite là xanh.
- Không có phiên trình duyệt/thiết bị kết nối để thao tác UI trực tiếp; frontend được kiểm bằng test, phân tích tĩnh và build. Không tuyên bố đã bấm thử trên mobile thật.
- Web còn hai cảnh báo lint có sẵn ở BenefitDefinitionsPage/SupportPages và cảnh báo bundle lớn; không phát sinh lỗi build.
- Do người dùng giữ hai hạn mức AI bằng 0, không mở lượt hay thay gói chỉ để thử một giải thích model dương trên runtime. Quyền độc lập được kiểm qua unit và nhánh chặn đúng hạn mức trên API thật.
