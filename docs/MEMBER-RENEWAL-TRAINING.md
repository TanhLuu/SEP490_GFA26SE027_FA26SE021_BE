# Huấn luyện phân loại hội viên

## Nguồn dữ liệu

Insights chỉ lấy quan sát của hiệp hội đang đồng ý chia sẻ. Flag có `demoHistory=true` hoặc `demoDataset` không thuộc nguồn OBSERVED.
Không xóa các flag đó, không chỉnh kỳ hội viên/hóa đơn để tạo nhãn. Giữ kết quả lịch sử cùng thông tin mô hình tại thời điểm đánh giá.

Company-Membership sở hữu nhãn: kỳ `PAID`, có ngày hợp lệ, không bị thay thế và đã kết thúc ít nhất 30 ngày.
Kỳ PAID tiếp nối của cùng membership bắt đầu trong 30 ngày sau hạn là gia hạn; nếu không có thì là không gia hạn trong cửa sổ đó.
Đơn PENDING không chứng minh đã gia hạn. Insights không dùng việc hội viên vắng trong một lần phân tích làm nhãn.

Insights ghép nhãn với quan sát đúng membership, 15–45 ngày trước hạn (gần 30 nhất), chưa gia hạn tại thời điểm quan sát,
và khớp ngày kết thúc kỳ thật trong sai số làm tròn hai ngày. CSV có `observed_on` và `outcome_source=PAID_MEMBERSHIP_TERMS_V1`.
Khóa băm một chiều dùng companyId toàn hệ thống, để cùng doanh nghiệp thuộc nhiều hiệp hội vẫn là một nhóm khi chia tập.

Platform tải lại CSV từ API Insights bằng phiên IAM của chính SA sau khi kiểm quyền; OBSERVED không nhận CSV do trình duyệt cung cấp.
Hai API kiểm quyền SA độc lập. HTTP client chỉ chuyển token đến HTTPS allowlist, không redirect, cookie hoặc log header/body nhạy cảm.

## Chọn mô hình, ngưỡng và kích hoạt

Chia nhóm doanh nghiệp 70/15/15 theo seed.
Với OBSERVED, còn lọc theo thời gian: train chỉ giữ quan sát cũ, validation giai đoạn tiếp theo, test giai đoạn mới nhất.
Cùng doanh nghiệp không nằm ở hai tập; ngày quan sát giữa các tập không chồng nhau. Một số dòng đầu vào không được dùng;
`metrics.data` ghi chính xác số dòng/doanh nghiệp/không gia hạn từng tập. Sau lọc vẫn cần tối thiểu 100 dòng và 30 doanh nghiệp;
mỗi tập phải có cả hai kết quả. Nguồn thực tế cần ít nhất ba ngày quan sát khác nhau.

Thử ngưỡng 5–95%, bước 1%. SA cấu hình mục tiêu:
precision tối thiểu (mặc định 60%), recall tối thiểu (50%), tỷ lệ gắn cờ tối đa (40%).
Trong các ngưỡng đạt mục tiêu, ưu tiên recall rồi precision, tỷ lệ cảnh báo thấp và ngưỡng cao khi đồng hạng.
Chỉ huấn luyện hồi quy logistic (LR). Kiểm định chéo theo doanh nghiệp và chọn ngưỡng trên tập validation.
Mỗi tập validation và test cần ít nhất 30 dòng, 20 doanh nghiệp và 10 mẫu cho mỗi kết quả.
Kích hoạt đòi hỏi ít nhất 3 lượt kiểm định chéo hợp lệ, AUC trung bình và AUC validation đều trên 0,5,
đạt các mục tiêu và kiểm tra độ ổn định. Cùng nguồn dữ liệu, AUC validation được giảm tối đa 0,05 so với bản đang dùng.
Bản mô phỏng không thay thế bản từ dữ liệu thực. Điểm test chỉ phục vụ báo cáo.
Các trường trong `metrics` gồm `validation`, `test`, `cross_validation`, `quality`, `baseline` và `data`.
Ngưỡng chỉnh tay giữ khoảng hợp lệ 5–95%, không bị chặn bởi mục tiêu huấn luyện. Ngưỡng riêng AA vẫn được tôn trọng.

Khi AI trả đúng AI_ENGAGEMENT_MODEL_UNAVAILABLE, Insights vẫn lưu số liệu thật với xác suất null và lý do MODEL_NOT_READY,
không gắn cờ/cảnh báo mới. Các quy tắc có bằng chứng trực tiếp như đã gia hạn vẫn áp dụng. Lỗi mạng/hợp đồng vẫn là lỗi.
Các lần đánh giá cũ vẫn là lịch sử; đánh giá lại hoặc lịch chạy tiếp theo mới tạo snapshot hiện hành.

## Cấu hình và giao diện

Platform cần cấu hình môi trường:

```text
EngagementTraining__InsightsBaseUrl=https://<insights-host>/
EngagementTraining__AllowedAuthority=<insights-host>[:port]
```

Development dùng https://localhost:5800/ và localhost:5800. VPS phải cung cấp HTTPS và chứng chỉ được máy Platform tin cậy;
không tự chuyển sang HTTP hoặc bỏ kiểm tra TLS.

SA thấy số mẫu đủ điều kiện, số quan sát demo bị loại và số quan sát thật gần đây; thiếu dữ liệu thì khóa nút huấn luyện.
Precision hiển thị “Tỷ lệ cảnh báo đúng”, recall “Tỷ lệ phát hiện”. Chỉ số test tại ngưỡng lúc huấn luyện, có đối chứng và số mẫu từng tập.
Wire contract: FE_WEB `contracts/openapi/engagement-training.md`.

SA có thể xóa từng artifact huấn luyện không còn dùng qua DELETE `api/admin/platform/ai/engagement-models/{id}`.
AI khóa hàng trong giao dịch và trả 409 `AI_ENGAGEMENT_MODEL_IN_USE` nếu bản đó đang được chọn phục vụ phân loại;
404 khi không còn tồn tại. Phải chọn một bản khác trước khi xóa bản đang dùng.
Chỉ xóa artifact và cấu hình của bản huấn luyện; giữ nguyên kết quả phân tích hội viên đã lưu, không tự kích hoạt bản khác.


## Nâng cấp kho mô hình

Sao lưu cả ai_db và insights_audit_db trước khi nâng cấp. Dừng ghi trong lúc chuyển đổi.
Migration AI chỉ giữ các phiên bản LR dùng đặc trưng `member-renewal-v4` (12 số) và bỏ hệ số rừng ngẫu nhiên.
Các phiên bản rừng ngẫu nhiên hoặc đặc trưng cũ bị xóa, kể cả bản đang dùng: code mới không phục vụ hay kích hoạt được chúng.
Khi không còn bản đang dùng, Insights ghi MODEL_NOT_READY (như trên) cho tới khi SA huấn luyện và kích hoạt bản mới.
Khôi phục bản sao lưu nếu cần quay về hệ thống cũ. Insights giữ nguyên snapshot của các lần đánh giá trước.
