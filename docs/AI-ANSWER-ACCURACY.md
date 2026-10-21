# Độ chính xác hỏi đáp tài liệu hiệp hội

Hỏi đáp hội thoại dùng model hiện có và prompt v5, kết hợp chọn bằng chứng trước khi sinh câu trả lời. Các đoạn tìm kiếm vẫn phải thuộc đúng tenant, đúng danh sách tài liệu Company cho phép, đang hoạt động và chưa hết hạn.

`assistant_grounding.py` xếp lại tập ứng viên theo nội dung/cụm từ, năm và cơ sở tính giá; chọn dữ kiện trực tiếp khi đủ căn cứ; giữ nguyên điều kiện và ngoại lệ của đoạn nguồn. Một số câu thiếu thông tin hoặc hỏi trạng thái thực tế được trả lời thận trọng. Đây không phải bộ xác minh ngữ nghĩa đầy đủ: câu tổng hợp dài vẫn có thể sai hoặc thiếu ý.

`AI_ASSISTANT_TEMPERATURE=0` là mặc định cho sinh câu trả lời hỏi đáp, cả HTTP và SSE, bao gồm failover. Giá trị nằm trong khoảng 0–1; cấu hình JSON null bỏ tham số cho provider không hỗ trợ. Embedding và các capability khác không thay đổi cách lấy mẫu. Temperature thấp làm kết quả ổn định hơn, không bảo đảm kết quả đúng.

Cache phụ thuộc `ANSWER_REVISION` cùng temperature, prompt, model, gói, tenant và manifest tài liệu. Khi đổi cách chọn bằng chứng hoặc quy tắc trả lời, tăng revision để tránh dùng câu trả lời cũ. Không lưu nội dung đầy đủ của đoạn nguồn vào metadata execution ngoài các trường đã có; `evidence_passages` chỉ tồn tại trong bộ nhớ xử lý.

Các kiểm tra hồi quy chính ở `tests/test_assistant_grounding.py`; dữ liệu giả lập dùng tên và số liệu khác nhau để kiểm tra giá, điều kiện, hạn nộp, gia hạn, thiếu thông tin, trạng thái thực tế và xung đột. Kiểm thử tự động theo regex không được công bố là tỷ lệ đúng ngữ nghĩa hoặc cam kết cho mọi tài liệu.
