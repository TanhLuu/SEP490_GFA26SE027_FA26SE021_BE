# Huấn luyện phân loại hội viên

Mô hình đoán khả năng một hội viên **không gia hạn**. Mô hình được huấn luyện trên máy dev từ một file CSV cố định,
rồi đi kèm mã nguồn ai-service. Hệ thống đang chạy không huấn luyện, không kích hoạt và không lấy dữ liệu hiệp hội để học.

| Thành phần | Vị trí |
| --- | --- |
| Dữ liệu | `services/ai-service/training/engagement/member_engagement.csv` |
| Lệnh tạo dữ liệu mô phỏng | `services/ai-service/training/engagement/simulate.py` |
| Lệnh huấn luyện | `services/ai-service/training/engagement/train.py` |
| Mô hình đang dùng | `services/ai-service/app/features/engagement/renewal_model.json` |

## Dữ liệu

CSV có 20.000 dòng: 9.478 doanh nghiệp mô phỏng, mỗi doanh nghiệp từ 1 đến 5 kỳ hội viên, kỳ cuối kết thúc không muộn hơn 30/11/2026. Cột `source` là `SYNTHETIC`.
Chỉ số đo trên file này cho biết mô hình học được dữ liệu mô phỏng đến đâu, **không** phải độ chính xác với hội viên thật.

Bộ CSV được mô phỏng theo cơ hội tham gia từng kênh, mức độ gắn kết, xu hướng hoạt động (giảm dần, tăng dần, giữ đều),
lợi ích cảm nhận và áp lực ngân sách. Chạy lại `simulate.py` với seed mặc định cho ra đúng file này.
Các kỳ sau khi không gia hạn có khoảng gián đoạn. Huấn luyện chỉ đọc CSV. Seed cố định dùng để tái lập
cách chia tập, thử nghiệm thiếu kênh hoạt động và quá trình học.

Khi có dữ liệu thật, dùng CSV cùng các cột với `source=OBSERVED` (cả file một nguồn). Nguồn này cần thêm ngày quan sát,
ít nhất ba ngày khác nhau. Không đưa tên doanh nghiệp hay thông tin cá nhân vào file.

## Huấn luyện lại

```powershell
cd services/ai-service
uv sync                                                   # cài scikit-learn (nhóm dev)
uv run python -m training.engagement.simulate             # tạo lại CSV mô phỏng (chỉ khi đổi cách mô phỏng)
uv run python -m training.engagement.train                # huấn luyện từ CSV có sẵn
uv run python -m training.engagement.train --csv <file>   # dùng CSV khác
```

Lệnh chỉ ghi `renewal_model.json` khi mô hình đạt điều kiện. Chạy test, commit CSV cùng file mô hình rồi triển khai ai-service.
Muốn quay lại bản cũ thì hoàn tác file mô hình trong git và triển khai lại.

## Cách chọn mô hình và ngưỡng

- Đề tài nêu Random Forest / Logistic Regression; nhóm chọn Logistic Regression (LR). So trên CSV mô phỏng này, 10 lần chia doanh nghiệp:
  AUC trung bình LR 0,832, RF 0,833, gần như ngang nhau; LR gọn và giải thích được lý do gắn cờ. Dữ liệu mô phỏng sinh theo công thức logistic nên có lợi cho LR.
- Chia doanh nghiệp 70/15/15 cho học, chọn ngưỡng và kiểm tra; một doanh nghiệp chỉ nằm ở một tập.
  Với OBSERVED còn chia theo thời gian: học trên quan sát cũ, kiểm tra trên quan sát mới nhất.
- Thử ngưỡng 5–95%, bước 1%. Mục tiêu mặc định: cảnh báo đúng từ 65%, phát hiện từ 50%, gắn cờ tối đa 40%.
  Trong các ngưỡng đạt mục tiêu, chọn ngưỡng có F1 cao nhất; nếu bằng nhau thì ưu tiên cảnh báo đúng rồi đến phát hiện.
- Mỗi tập chọn ngưỡng và kiểm tra cần ít nhất 30 dòng, 20 doanh nghiệp và 10 mẫu cho mỗi kết quả.
- Bản đang dùng có ngưỡng 50%; trên tập kiểm tra: AUC 0,830, cảnh báo đúng 67,7%, phát hiện 66,5%.
- Mô hình có 11 đầu vào. `long_change` so 30 ngày qua với trung bình hai kỳ 30 ngày trước đó; doanh nghiệp chưa đủ dữ liệu
  hai kỳ trước thì coi là không đổi.
- Kiểm tra chiều: tăng hoạt động ở bất kỳ kênh nào, hoặc cùng mức hiện tại mà trước đó hoạt động ít hơn, thì xác suất
  không gia hạn không được tăng. Sai một trường hợp là không ghi mô hình.
- Ngày hết kỳ vẫn là đầu vào nhưng không hiện trong phần lý do; giao diện có ô riêng cho ngày này.
- Điều kiện ghi mô hình: ít nhất 3 lượt kiểm định chéo hợp lệ, AUC trung bình và AUC chọn ngưỡng đều trên 0,5,
  đạt các mục tiêu và qua kiểm tra độ ổn định. Tập kiểm tra chỉ để báo cáo.
- `metrics` gồm `validation`, `test`, `cross_validation`, `quality`, `baseline` và `data` (số dòng từng tập).

## Khi hệ thống chạy

SA đặt lịch chạy tại *Quản trị AI → Phân loại hội viên* (`PUT /api/admin/insights/engagement-schedule`).
Ngưỡng gắn cờ nằm trong file mô hình, **dùng chung cho mọi hiệp hội** và không chỉnh trên giao diện. Muốn đổi ngưỡng thì
huấn luyện lại rồi triển khai ai-service; kết quả cũ giữ nguyên, ngưỡng mới áp dụng từ lần phân loại tiếp theo.
Bảng `threshold_curve` trong file mô hình ghi kết quả ở từng ngưỡng, là căn cứ chọn ngưỡng.

ai-service đọc và kiểm tra file mô hình một lần khi dùng lần đầu. Nếu file thiếu hoặc hỏng, ai-service trả
`AI_ENGAGEMENT_MODEL_UNAVAILABLE`; Insights vẫn lưu số liệu với xác suất null, lý do `MODEL_NOT_READY` và không cảnh báo mới.
Các quy tắc có bằng chứng trực tiếp như đã gia hạn vẫn áp dụng. Lỗi mạng hoặc sai hợp đồng vẫn là lỗi.

## Nâng cấp từ bản có trang huấn luyện

Sao lưu `ai_db` và `insights_audit_db` trước. Migration bỏ bảng `ai_engagement_models` và `engagement_tenant_settings`;
các bản huấn luyện cũ, ngưỡng riêng và lựa chọn chia sẻ của hiệp hội không được chuyển sang.
Migration `DropEngagementThreshold` của Insights bỏ cột `threshold` trong `engagement_schedule_settings`.
Kết quả phân loại đã lưu không đổi. Cấu hình `EngagementTraining__*` của Platform không còn tác dụng, có thể xóa.
Triển khai ai-service, Insights, Company-Membership, Platform và Web cùng đợt.
