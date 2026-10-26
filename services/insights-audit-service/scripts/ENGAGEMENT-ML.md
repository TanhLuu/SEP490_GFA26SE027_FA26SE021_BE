# Engagement ML — đã ngừng sử dụng

Ngày 26/10/2026 đã gỡ API `/internal/ai/engagement/risk/v2`, mô hình ML, script huấn luyện, nhánh sinh CSV mô phỏng và optional dependency `ml`. Không còn lệnh huấn luyện hoặc cấu hình artifact cần vận hành.

Migration AI `f2a6c0d4e818` (public) và `e2a6c0d4e818` (association) bỏ bảy cột chuyên dùng cho chấm điểm cũ trong `ai_engagement_analyses`: membership_id, numeric_score, risk_level, available_points, risk_probability, ml_model_version, ml_status. Các bản ghi phân tích và thực thi được giữ; chỉ dữ liệu của các cột bị bỏ cần khôi phục từ backup nếu muốn lấy lại.

Luồng hiện hành là hỗ trợ hội viên bằng LLM, lưu `assessment_json` với `observations` và `suggested_actions`. Xem [hợp đồng hiện hành](../../../contracts/api/insights-engagement-dashboard.md). Migration lịch sử vẫn được giữ để dựng DB mới và đối chiếu lịch sử triển khai.
