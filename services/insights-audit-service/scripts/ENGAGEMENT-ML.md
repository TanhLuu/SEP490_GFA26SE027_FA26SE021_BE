# Engagement ML: đặc trưng, nhãn và kiểm thử

Phân biệt hai kết quả: điểm hoạt động 0–100 theo chính sách vẫn là phần giải thích/dự phòng; `risk_probability` 0–1 là ước tính **không tham gia hoạt động cộng đồng/giao thương trong 30 ngày tới khi có cơ hội**. Nhãn không phải rời hiệp hội hoặc không gia hạn. Chưa có nhãn rời hiệp hội thực tế nên không được diễn giải thành xác suất churn.

## Dữ liệu và mô hình

- Đặc trưng: năm số đếm 30 ngày OWNER_SIGNED_IN, EVENTS_ATTENDED, COMMUNITY_PARTICIPATIONS, B2B_POSTS_PUBLISHED, B2B_CONNECTIONS_MADE. Mỗi số đếm dùng log(1+count) và cờ có cơ hội/áp dụng: tổng 10 đặc trưng. Không có ID, văn bản riêng, nhãn tương lai hoặc điểm quy tắc trong đầu vào model.
- Nhãn được quan sát sau toàn bộ cửa sổ 30 ngày tiếp theo: số hoạt động có ý nghĩa bằng 0 khi có cơ hội tham gia. Chưa quan sát hết cửa sổ hoặc thiếu cơ hội thì không dùng nhãn đó. Không suy nhãn từ score/risk cũ.
- Logistic Regression có chuẩn hóa; Random Forest 120 cây, sâu tối đa 6. Chia 70/15/15 theo doanh nghiệp, mọi cửa sổ của một doanh nghiệp nằm cùng một tập. Chọn theo AUC validation, sau đó F1/Brier khi bằng nhau; không dùng test để chọn.
- Model xuất JSON hữu hạn cùng phiên bản, manifest đặc trưng, nhãn và nguồn dữ liệu. Không nạp pickle/joblib có khả năng thực thi code. Parity so với sklearn được kiểm trước khi xuất; không tự bật artifact vừa train.

Tạo **CSV mô phỏng mới**, không ghi DB và không ghi đè file:

```powershell
services/ai-service/.venv/Scripts/python.exe tools/development/seed_local_complete.py --engagement-history-csv <thư-mục-ngoài-Git>/history.csv
services/ai-service/.venv/Scripts/python.exe services/ai-service/scripts/train_engagement_model.py --input <history.csv> --output-dir <thư-mục-model>
services/ai-service/.venv/Scripts/python.exe services/ai-service/scripts/train_engagement_model.py --self-test
```

CSV quan sát thật phải cùng cột với CSV mẫu, `synthetic=false`; không trộn hai nguồn trong cùng báo cáo. Seed toàn hệ thống cũ không được dùng làm bước bắt buộc để train. Luồng xóa/chuẩn hóa dữ liệu seed cũ đã loại khỏi script, và report không còn chứa mật khẩu.

Kết quả mô phỏng 21/10/2026: 2.400 cửa sổ, 400 doanh nghiệp; train/validation/test 1.680/360/360, không trùng nhóm.

| Model | AUC validation | AUC test | F1 test | Brier test |
|---|---:|---:|---:|---:|
| Logistic Regression (được chọn) | 0,5872 | 0,5793 | 0,5870 | 0,2453 |
| Random Forest | 0,5717 | 0,5768 | 0,6120 | 0,2465 |

Chỉ số còn yếu. Đây là kiểm chứng kỹ thuật trên mô phỏng, **chưa đủ cơ sở dùng dự đoán trong vận hành**. Không đổi dữ liệu mô phỏng hoặc tinh chỉnh bằng test chỉ để làm chỉ số đẹp. Báo cáo JSON còn có baseline lớp phổ biến và sai số parity. Cần dữ liệu hoạt động thật có nhãn tương lai, đánh giá theo thời gian/hiệp hội, calibration và chi phí false positive trước khi bật vận hành. Artifact/metrics hiện nằm tại `.artifacts/engagement-ml-20261021/models/` (ngoài Git).

## Runtime và hợp đồng liên service

`engagement_ml.predict` đọc artifact theo `ENGAGEMENT_MODEL_FILE`; không có file thì RULES_ONLY, file sai thì MODEL_UNAVAILABLE, không có hoạt động áp dụng thì INSUFFICIENT_DATA. Model mô phỏng chỉ chạy khi người vận hành đặt `ENGAGEMENT_ALLOW_SYNTHETIC_MODEL=true`, và luôn bị chặn ở AI_ENVIRONMENT=production. Không sửa điểm quy tắc khi model lỗi. `calculate_probability(body)` là điểm tích hợp trong engagement_risk.py, chỉ dùng cửa sổ 30 ngày.

**Còn phụ thuộc Claude:** lưu xác suất/phiên bản/trạng thái vào analysis AI trong cùng transaction tạo analysis, trả ba trường `risk_probability`, `model_version`, `model_status`, replay đúng kết quả đã lưu khi đổi artifact. Không được tính lại probability khi replay rồi gắn vào analysis cũ. Codex không sửa app/models, schemas, db hoặc migrations của AI. Yêu cầu này đã ghi trong 12h-status.md; hiện chưa bật model trên API sống. `uv.lock` cũng cần bên sở hữu cập nhật optional dependency `ml` từ pyproject.toml.

Insights đã nhận optional ba trường từ AI, kiểm bộ giá trị nhất quán và lưu độc lập với score. Backend cũ không trả ba trường vẫn hoạt động với NULL. Web hiển thị phiên bản và cảnh báo mô phỏng, không biến NULL thành 0%.

## Migration và xác minh

Người dùng duyệt bổ sung ba cột nullable. EF migration `20261021121007_EngagementMlProbability` đã áp dụng riêng vào `insights_audit_db`, sau backup đã verify; không chạy lại migration cũ. Thêm `risk_probability numeric(9,8)`, `ml_model_version varchar(128)`, `ml_status varchar(32)`, CHECK tổ hợp trạng thái/xác suất. Xác nhận dữ liệu cũ giữ nguyên.

`verify_engagement_ml_sql.py` mặc định thử 12 tổ hợp hợp lệ/không hợp lệ trên PostgreSQL thật trong DB tạm chỉ định và rollback, không tạo DB, không lưu dòng test. Chỉ dùng `--apply-approved` cho đúng SQL ML đã được duyệt; không dùng để chạy migration khác. Không áp dụng Down khi chưa có SQL rollback được duyệt.

Kiểm thử đã đạt: 11 self-test ML, 37 test engagement AI hiện có, 158 unit Insights, 12 trường hợp constraint PostgreSQL, 53 test Web liên quan (gồm 6 test UI mới); lint/typecheck Web sạch. Một ca Web từng timeout khi chạy nhóm, sau đó đạt khi chạy riêng và chạy lại đủ nhóm; không đổi timeout hay bỏ test. Test PostgreSQL kiểm ràng buộc thật, chưa phải toàn luồng HTTP AI→Insights→Web. Test integration Insights đầy đủ cần DB test riêng đã có schema/migration được duyệt; không tự tạo/reset thêm DB để chạy.

Lịch sử huấn luyện hiện là CSV mô phỏng. Chưa chèn lịch sử mới vào DB ứng dụng trong lúc Claude triển khai chuyển schema tenant; cần chủ phần đó xác nhận nơi ghi trước khi seed, tránh ghi vào public sau thời điểm cutover.
# Hiện hành: hỗ trợ hội viên bằng LLM (24/10/2026)

Trang AA chỉ có hai cột: Tình hình tham gia được ghi nhận và Gợi ý hỗ trợ hội viên. Tên/ngành nghề nằm trong cột đầu để nhận diện doanh nghiệp.
LLM trả hai danh sách observations và suggested_actions từ snapshot hoạt động được phép. Không còn điểm tổng/thành phần, mức tương tác, dự đoán nguy cơ, thống kê phân nhóm hoặc bộ lọc/khung chi tiết điểm. Không đọc hoạt động đăng nhập.
Chỉ nút AI phân tích tạo job và dùng hạn mức phân tích; mở trang/Tải lại/phân trang không gọi model. SA quản model/provider/quyền/hạn mức, không có trọng số.
Các mục ML, công thức và số đo ở trên là lịch sử, không là nguồn dữ liệu của trang hiện hành.
Hợp đồng: contracts/api/insights-engagement-dashboard.md. Phiên bản lưu member-support-v2 và prompt support-v1 tách kết quả mới khỏi các bản chấm điểm cũ.
Tái dùng cột JSON đã duyệt; không có migration mới. Model lỗi thì job thất bại; không tạo nhận định quy tắc thay thế.

Bổ sung bỏ điểm 24/10: luồng báo cáo/xuất ENGAGEMENT và bộ tính điểm/automation/notifier/handler chính sách đã gỡ khỏi Insights. Migration RetireMemberScore chỉ bỏ hai cột score, risk_level cùng constraint liên quan sau duyệt SQL; các mục mô hình và số đo phía trên là lịch sử, không là chức năng hiện hành.
