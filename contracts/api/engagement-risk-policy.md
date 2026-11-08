# Cơ chế tính điểm hội viên — đã ngừng sử dụng

Không còn API quản trị chính sách/trọng số, bộ tính điểm, lịch tự động hoặc thông báo nguy cơ trong Insights. Báo cáo/xuất báo cáo ENGAGEMENT cũng đã ngừng; không dùng dữ liệu điểm cũ làm nhận xét AI.

Hợp đồng hiện hành: [Hỗ trợ hội viên bằng AI](insights-engagement-dashboard.md). Migration RetireMemberScore bỏ hai cột score và risk_level sau duyệt SQL. Migration RemoveUnusedEngagementPolicies đã được duyệt và áp DB thật ngày 24/10/2026: bỏ ba bảng metadata policy/weight/signal và entity/mapping/seed tương ứng; không còn đưa các bảng đó vào model hiện hành.

Ngày 26/10/2026: đã gỡ nốt API AI risk/v2, mã ML/huấn luyện/CSV mô phỏng và bảy cột chấm điểm trong ai_engagement_analyses; giữ kết quả LLM hiện hành và lịch sử thực thi. Migration public f2a6c0d4e818, association e2a6c0d4e818.

Ngày 08/11/2026: phân loại hội viên có khả năng không gia hạn được làm lại bằng mô hình Logistic Regression / Random Forest có kiểm định, không dùng lại công thức điểm cũ. Xem [Hỗ trợ hội viên bằng AI](insights-engagement-dashboard.md#phân-loại-hội-viên-có-khả-năng-không-gia-hạn-08112026).
