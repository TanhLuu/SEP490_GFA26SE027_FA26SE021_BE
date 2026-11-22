# Kiểm chứng ghép đúng sản phẩm B2B — 19/11/2026

## Lỗi và thay đổi

Bài BUY “Mực in gốc nước cho bao bì” (706 kg) từng được ghép với chả giò, pallet, gạo, hạt nhựa và các mặt hàng
khác, có điểm tương đồng khoảng 0,85–0,90. Điểm embedding cao từ mô tả giao thương lặp lại không chứng minh
hai sản phẩm đáp ứng nhau. Danh mục trước đây chỉ cộng điểm, không phải điều kiện loại.

- Lọc danh mục đã biết, giữ kiểm tra quyền hội viên/hiệp hội, trạng thái, chiều BUY/SELL và loại doanh nghiệp của chủ bài.
- Nội dung bài đưa vào matching gồm tiêu đề, chiều giao dịch, danh mục, quy cách và mô tả; bỏ giới thiệu doanh nghiệp
  cùng các trường giá/số lượng/thời gian khỏi văn bản chấm điểm. Điều kiện giao dịch vẫn được đối chiếu riêng.
- Model CHAT xác minh sản phẩm cho từng cặp trước khi chọn bài tốt nhất của doanh nghiệp. Không suy từ VAT,
  giao hàng, bao bì hoặc cùng ngành ra kết luận phù hợp. Áp dụng cả semantic và FTS fallback.
- Model trả JSON boolean qua schema/validator chặt chẽ. Lỗi provider, đầu ra lỗi hoặc cancellation không trở thành
  danh sách thành công rỗng. Provider chạy ngoài snapshot transaction và dùng slot background.
- Giữ tối đa ba đoạn mỗi doanh nghiệp trong pool sơ bộ để bài không phù hợp có điểm cao không loại mất ngay
  bài khác của cùng doanh nghiệp. Giới hạn pool vẫn là 60 đoạn mỗi nhánh.
- Projection `profile10`, danh sách `product1.` và cache algorithm mới vô hiệu hóa kết quả cũ. GET trả PENDING,
  ẩn gợi ý cũ trong khi worker tính lại. Không xóa bài đăng hoặc migration DB.
- Timeout matching mặc định 180 giây; HttpClient dùng cùng cấu hình thay vì ngắt riêng ở 15 giây.

## Kiểm thử

| Phép kiểm tra | Kết quả |
|---|---|
| AI unit suite, không chạy integration DB | 279 passed |
| B2B unit suite | 124 passed |
| B2B Release build riêng | Thành công, 0 lỗi |
| Qwen 2.5 3B thật: 10 cặp mực in/cà phê, gồm tên Việt/Anh, sản phẩm thay thế sai và máy móc | 10/10 quyết định từng cặp đúng |
| Sức khỏe Gateway và 9 Backend, Web | 11/11 HTTP 200 |
| Ollama chat + embedding | Cả hai 100% GPU; context chat 8192, embedding 2048 |

Kiểm thử bảo vệ đầu ra JSON, từ chối kết quả không đầy đủ/kiểu sai/khóa trùng, lọc danh mục, tenant và chiều bài,
khối bằng chứng UTF-8 có giới hạn, lỗi/hủy provider, xác minh ngoài transaction và chọn lại bài hợp lệ của cùng
doanh nghiệp sau khi loại bài có điểm cao hơn. B2B kiểm tra danh sách revision cũ bị ẩn và danh sách đã xác minh
rỗng là READY. Build có cảnh báo EF1002 sẵn có tại `building-blocks/Tenancy/TenantSchemas.cs`.

## Kiểm tra qua API thật

Đăng nhập các tài khoản demo đang sở hữu bài, POST làm mới và GET danh sách đã lưu qua Gateway:

| Bài mua hiện có | Kết quả đã lưu | Thời gian POST ở lần kiểm tra cuối |
|---|---|---|
| Mực in gốc nước cho bao bì, 706 kg | READY, 0 gợi ý; không còn danh sách sai trong ảnh | 0,94 giây |
| Phần mềm quản lý kho theo năm | READY, 1 bài SELL cùng tên, quy cách “Không giới hạn mã hàng, 5 người dùng” | 2,30 giây |
| Cà phê nhân Robusta loại 1 | READY, 0 gợi ý | 0,73 giây |

Không tạo bài giả hoặc sửa dữ liệu nghiệp vụ. Danh sách mực in và phần mềm kho đã được thay thế qua luồng lưu
kết quả của ứng dụng, không chỉ ẩn trên UI. Worker phát hiện 569 danh sách cần làm mới sau thay revision; đây
là số đã đánh dấu, không phải cam kết tất cả đã tính xong.

## Giới hạn và vận hành

Bộ kiểm chứng nhỏ này không chứng minh độ chính xác cho mọi mặt hàng. Model vẫn có thể phân loại sai;
thiếu danh mục hoặc mô tả mơ hồ làm giảm khả năng tìm đủ đối tác. Bằng chứng mỗi phía giới hạn 3.000 byte UTF-8.
Hai danh mục con khác nhau bị loại kể cả khi cùng danh mục cha; cần phân loại bài chính xác.

Các thời gian trên thuộc dữ liệu dev nhỏ và projection/vector đã có, không phải SLA. Kiểm tra riêng từng cặp
tốn thêm lượt inference; worker retry khi bận/lỗi, danh sách cũ chưa xác minh tiếp tục PENDING. Các gợi ý chỉ
hỗ trợ tìm đối tác, cần trao đổi để xác nhận sản phẩm và khả năng giao hàng thực tế.

Chỉ thay và khởi động lại AI/B2B. Không sửa hợp đồng mobile/web, không cần build/cài APK mới. Bản sửa không mở
thêm nguồn cho chatbot tài liệu, không tự gửi lời mời kết nối. Chưa commit hoặc push.
