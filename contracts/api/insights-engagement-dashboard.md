# Hỗ trợ hội viên bằng AI

AA: `GET /insights-audit/api/insights/tenants/{tenantId}/engagement?page=1&size=20` qua Gateway.
Quyền `INSIGHTS_REPORT_READ`, đúng hiệp hội và gói có `ADVANCED_ANALYTICS`. Danh sách lấy roster hội viên từ Company, không phụ thuộc đã từng chạy công thức cũ.

Chăm sóc hội viên chỉ dành cho `ASSOCIATION_ADMIN` hoặc nhân sự `CUSTOM` đúng TENANT có quyền tương ứng. `SUPER_ADMIN` không được đọc danh sách, tạo AI analysis hoặc đọc trạng thái/kết quả job, kể cả khi có `INSIGHTS_REPORT_READ` hoặc yêu cầu nhắm đúng một TENANT; các API này trả `403 FORBIDDEN` cho SA. SA không có menu/route `/admin/insights/engagement`, chỉ quản trị AI tại các trang model/provider, chính sách và thống kê hiện có.

Trang có đúng hai cột nội dung:
- **Tình hình tham gia được ghi nhận**: tên/ngành nghề doanh nghiệp, các sự việc AI tổng hợp, kỳ số liệu và thời điểm phân tích.
- **Gợi ý hỗ trợ hội viên**: hành động AI đề xuất để ban quản trị xem xét; nút **AI phân tích**.

Không có điểm tổng/thành phần, thanh điểm, mức tương tác, nhãn/thống kê/bộ lọc nguy cơ hoặc khung chi tiết điểm. Không đổi sang công thức 4 × 25.
Response `{items,page,size,total,evaluatedAt}`; không có `summary`.
Dòng có `{companyId,membershipId,companyName,industries,analyzedAt,observations,analysisVersion,recommendation,canExplain,assessment,facts}`.
`assessment`: `{observations:[string],suggestedActions:[string]}`. Chỉ nhận hai trường này, không nhận score hoặc mức phân loại.
`recommendation.rationaleText` ghép từ `suggestedActions`. `engagementLevel=UNKNOWN` chỉ là tương thích envelope lưu trữ cũ, không là đánh giá model và không hiển thị.
`facts`: snapshot định danh, khoảng thời gian đo, tên/ngành nghề, hạn hội viên/trạng thái gia hạn, bài chào bán, hóa đơn được cấp quyền và bốn hoạt động `{code,count,opportunities,available}`.

Bốn nguồn hoạt động: EVENTS_ATTENDED, COMMUNITY_PARTICIPATIONS, B2B_POSTS_PUBLISHED, B2B_CONNECTIONS_MADE. Không đọc đăng nhập IAM, không gửi trọng số/ngưỡng.
Cửa sổ 30 ngày kết thúc ở đầu phút hoàn tất gần nhất; FE hiện giờ Việt Nam.
Không có cơ hội/quyền tham gia thì mô tả là không áp dụng/chưa đủ dữ liệu; không kết luận ý thức, quan tâm hoặc ý định gia hạn từ số lượt.
B2B đếm lần kết nối đầu tiên được chấp nhận trong kỳ, có context hiệp hội từ trước/lúc chấp nhận, distinct theo kết nối. Chặn/đóng sau đó không xóa lịch sử; kết nối lại không cộng thêm.
Nguồn lỗi không đổi thành số 0. Billing là ngữ cảnh tùy quyền tài chính, lỗi thì giữ null/chưa biết. Không dùng nội dung tin nhắn/lá phiếu.

Chỉ POST `/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` với `{clientRequestId}` tạo job.
GET `/api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}` chỉ đọc của đúng người gửi/tenant; kiểm lại quyền tài chính và quyền gói.
Khi xếp hàng, đóng băng raw facts và subjectVersion có phiên bản hợp đồng; expectedLevel=UNKNOWN. Worker gọi LLM qua quota/idempotency/cache hiện có. Prompt `support-v1` yêu cầu hai danh sách nhận xét/gợi ý, không chấm điểm, không dự đoán ý định, không bịa số liệu.
BE kiểm schema, số lượng/độ dài câu, tiếng Việt và số liệu phải có trong facts. Model lỗi → FAILED, không dùng điểm công thức hoặc câu cố định để báo thành công.
Kết quả và facts lưu cùng nhau trong job `assessment_json`, version `member-support-v2`. Trang chỉ đọc kết quả cùng phiên bản, membership và phạm vi tài chính. Kết quả chấm điểm cũ không hiển thị hoặc dùng lại cho trang mới; không tự chạy lại hàng loạt.
Mở trang, phân trang và Tải lại chỉ đọc dữ liệu. Chỉ AI phân tích tạo yêu cầu; idempotency chống trừ hai lần. Cache/replay hợp lệ không tạo lời gọi model hoặc tính lượt mới.

SA quản model/provider, quyền AI của gói và chính sách/hạn mức tại quản lý AI; không cấu hình trọng số chấm điểm.
Worker cộng điểm và API cấu hình công thức đã ngừng trên luồng này. Không còn báo cáo/xuất báo cáo ENGAGEMENT; mã đọc/ghi score và risk_level cùng bộ tính điểm/worker/thông báo/cấu hình runtime cũ đã gỡ. API trả REPORT_NOT_SUPPORTED cho báo cáo cũ; status/download của tệp ENGAGEMENT cũ trả 410.
Không cần migration mới cho thay đổi 24/10 bỏ chấm điểm: tái dùng cột JSON nullable đã được duyệt (Insights `20261024150000_MemberAiAssessment`, AI public `e8a4c2b6d110`, association `d1a5e9f3b711`). Không tạo bảng/xóa dữ liệu.
Gợi ý chỉ để người quản trị xem xét; AI không tự gửi lời mời, thay đổi membership/hóa đơn hoặc thu tiền.

## Xóa hai cột điểm cũ

Migration Insights `20261024170000_RetireMemberScore` bỏ `EngagementRiskProjection.score`, `risk_level` và constraint `ck_risk_level`. SQL review: `services/insights-audit-service/scripts/retire-member-score-up.sql`; Down ở file cùng tên `-down.sql` chỉ khôi phục schema, không phục hồi điểm đã xóa. Không xóa bảng/hội viên/job/assessment_json. Đã áp vào DB thật ngày 24/10/2026 sau khi người dùng duyệt SQL; head 20261024170000_RetireMemberScore, hai cột/constraint không còn và dữ liệu còn lại giữ nguyên. Các cột/bảng khác ngoài hai cột này giữ nguyên.

Migration `20261024180000_RemoveUnusedEngagementPolicies` loại ba bảng cấu hình policy/weight/signal và mapping/seed tương ứng. SQL Up đã được người dùng duyệt và áp vào DB thật ngày 24/10/2026; Down giữ để phục hồi cấu trúc rỗng. Các cột snapshot/ML ngoài phạm vi ba bảng giữ nguyên.
