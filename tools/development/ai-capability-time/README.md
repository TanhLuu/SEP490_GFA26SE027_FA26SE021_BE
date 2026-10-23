# Ba điểm: quyền AI độc lập và lịch Việt Nam — đã triển khai

Người dùng đã duyệt và triển khai ngày 23/10/2026. Đã sao lưu/xác minh, áp đúng hai SQL, restart bảy service đúng cổng và kiểm tra API thật. Chi tiết: [kết quả kiểm chứng](VALIDATION.md).

## Thay đổi

| Chức năng gói SaaS | Phạm vi | Hạn mức |
|---|---|---|
| Trợ lý AI (`AI_ACCESS`) | Chatbox của hội viên | `AI_QUESTIONS_PER_MEMBER_MONTH` |
| Phân tích nâng cao (`ADVANCED_ANALYTICS`) | Dashboard/tính điểm và AI giải thích cho AA | `AI_ANALYSES_PER_MONTH`, chỉ giải thích mới thành công tính lượt; 0 tắt giải thích, vẫn tính điểm |
| Xúc tiến và kết nối B2B (`B2B_NETWORKING`) | Matching AI, giải thích matching | Không hạn mức tổng lượt; vẫn chính sách tần suất mỗi doanh nghiệp và số lời gọi model đồng thời |

- Catalog là nguồn phân nhóm hạn mức và yêu cầu model cho Web; phân tích không còn yêu cầu Trợ lý AI. Gói có chat hoặc giải thích bằng 0 không phải chọn model chỉ để tính điểm; B2B yêu cầu CHAT/EMBEDDING để matching đầy đủ.
- Platform cấp ba projection riêng vào cùng bảng đang có. AI kiểm tra đúng chức năng ở thực thi, embedding lồng nhau, cache và replay. Không tạo bảng, không nhân dữ liệu hội thoại. gRPC sử dụng trường capability string đã có, không cần thêm field.
- Giữ các số 0 người dùng đã đặt cho Vip1/Gói phát triển Hiệp hội - Mẫu; không sửa giá, quyền lợi hay kỳ gói đã mua. Không tự cấp chức năng chưa được mua.
- Lịch nghiệp vụ và UI dùng giờ Việt Nam: hạn mức sự kiện/tháng, kỳ AI, cộng tháng/năm của kỳ gói mới, ngày thống kê/báo cáo, bộ lọc, biểu mẫu sự kiện/lịch hẹn/giao hàng/hết hạn bài và nhóm tin nhắn. Thời điểm DB, chữ ký, TTL, webhook và API vẫn dùng UTC. So sánh thời điểm/đếm khoảng thời gian không cộng thêm 7 giờ.
- Không dịch ngày hoặc số liệu lịch sử đã lưu. Báo cáo ngày Việt Nam không cộng lẫn snapshot ngày UTC cũ. Dữ liệu thiếu được ghi nhận là thiếu, không bịa lại số liệu; worker đồng bộ cửa sổ ngày Việt Nam mới.

## SQL đã được duyệt và áp dụng

1. [AI-UPGRADE.sql](AI-UPGRADE.sql), migration `d7c1e5f9a233` sau `c5a9d3e7f021`: mở CHECK của `public.ai_entitlement_projections.capability_code` cho ba chức năng. Tắt projection cũ và bỏ giới hạn phân tích gắn nhầm AI_ACCESS; Platform cấp lại lease riêng đúng quyền sau restart. Không xóa hội thoại/kết quả, không thêm bảng/cột. [Down](AI-DOWNGRADE.sql) xóa hai loại projection mới rồi khôi phục CHECK cũ; projection có thể đồng bộ lại từ owner.
2. [PLATFORM-CATALOG-UPGRADE.sql](PLATFORM-CATALOG-UPGRADE.sql): chỉ cập nhật tên/mô tả catalog hiện có. Parent quota lấy từ manifest; không có cột quan hệ cần chuyển. [Down metadata](PLATFORM-CATALOG-DOWNGRADE.sql) khôi phục tên/mô tả được đọc trước khi áp.

Không có migration cho bốn schema hiệp hội. Không tạo/xóa DB/container, không reset dữ liệu. Đã sao lưu AI/Platform và xác minh, dừng service phụ thuộc trong lúc áp, restart đúng cổng và kiểm tra quyền đồng bộ. Tệp SQL vẫn có guard phiên bản cũ để tránh chạy lại nhầm; không áp lần nữa trên DB đã nâng cấp.

## Kiểm chứng

API thật 27/27, Web 63/63, Mobile 51/51; các bộ nghiệp vụ liên quan đạt. AI 602 đạt, 25 ca DB bị guard chặn và 2 skip; Platform 159 đạt, 42 test DB chưa chạy. Không coi toàn bộ DB suite là xanh. Evidence nguồn tại `.artifacts/ai-capability-time/`; xem [VALIDATION.md](VALIDATION.md) để biết đầy đủ kết quả và giới hạn.
