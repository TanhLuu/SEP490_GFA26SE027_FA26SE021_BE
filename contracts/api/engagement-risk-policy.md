# Cơ chế tính điểm hội viên — đã ngừng sử dụng

Không còn API quản trị chính sách/trọng số, bộ tính điểm, lịch tự động hoặc thông báo nguy cơ trong Insights. Báo cáo/xuất báo cáo ENGAGEMENT cũng đã ngừng; không dùng dữ liệu điểm cũ làm nhận xét AI.

Hợp đồng hiện hành: [Hỗ trợ hội viên bằng AI](insights-engagement-dashboard.md). Migration RetireMemberScore bỏ hai cột score và risk_level sau duyệt SQL. Migration RemoveUnusedEngagementPolicies đã được duyệt và áp DB thật ngày 24/10/2026: bỏ ba bảng metadata policy/weight/signal và entity/mapping/seed tương ứng; không còn đưa các bảng đó vào model hiện hành.
