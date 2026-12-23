# Vận hành AI dùng chung

SA quản lý provider/model tự host và chọn một CHAT, một EMBEDDING dùng chung. Ollama là mặc định; máy chủ khác có API tương thích OpenAI vẫn dùng được. Gói chỉ cấp tính năng và lượt, không chọn model hoặc số suất.

## Cấu hình SA

- Thêm/sửa/xóa provider và model; thử kết nối; chọn cặp đang phục vụ.
- Lựa chọn đã lưu ưu tiên hơn các biến mặc định AI_CHAT_PROVIDER_CODE / AI_CHAT_MODEL_CODE và AI_EMBEDDING_PROVIDER_CODE / AI_EMBEDDING_MODEL_CODE. Chưa chọn thì mỗi loại phải xác định được đúng một model bật, nếu không báo AI_MODEL_NOT_CONFIGURED.
- Cặp được chọn lưu ở public.ai_runtime_models (singleton id=1), chat_model_id và embedding_model_id tham chiếu ai_models. Không lưu JSON chính sách sử dụng.
- Provider/model đang chọn không thể tắt/xóa/thay danh tính. Model đã tạo vector thì phải thêm bản mới thay vì đổi model vật lý bên dưới bản cũ. Model không còn được chọn thì xóa được: vector của nó ở mọi hiệp hội bị xóa cùng lúc, lịch sử và số lượt đã dùng được giữ.
- Provider maxConcurrency nằm trong Nâng cao, phải khớp OLLAMA_NUM_PARALLEL (hoặc cấu hình tương đương của server khác). Các provider cùng địa chỉ dùng chung số suất.
- Cửa sổ ngữ cảnh không vượt trần máy chủ AI_MODEL_CONTEXT_WINDOW_MAX (mặc định 8192; Ollama dùng OLLAMA_CONTEXT_LENGTH). Tăng số suất hoặc token không tự tạo thêm GPU/RAM.
- GET/PUT runtime yêu cầu SA qua Gateway → Platform → AI bằng JWT service. PUT gửi expectedVersion; tab cũ nhận 409 và tải lại. Backend probe trước khi lưu; không kết nối được trả 422.

## Cấu hình máy chủ

Không có màn hình/API Chính sách sử dụng AI hoặc ngân sách chỉ xem. Mặc định tại app/core/config.py:

| Giá trị | Mặc định |
|---|---|
| Cách trả lời | STANDARD: đủ ý, chỉ theo tài liệu, có nguồn |
| AI_QUESTION_MAX_CHARS | 2000 ký tự |
| AI_ANSWER_CACHE_SECONDS | 86400 giây (1 ngày) |
| AI_MATCHING_REQUESTS_PER_COMPANY_MINUTE | 10 |
| AI_CONVERSATION_HISTORY_MAX_MESSAGES | 6 tin nhắn (3 lượt hỏi–đáp) |
| AI_ASSISTANT_HISTORY_MAX_CHARS | 2000 ký tự |

Lịch sử chỉ giúp hiểu câu hỏi nối tiếp, không làm bằng chứng; câu hỏi độc lập bỏ chủ đề cũ. Giới hạn này không xóa lịch sử người dùng. Token và timeout vẫn là cấu hình máy chủ, không đưa vào gói hoặc UI SA. Cache gắn tenant, quyền, nguồn, model, prompt và fingerprint cấu hình máy chủ; đổi đầu vào thì không dùng lại câu trả lời cũ. Không dùng chung ngữ cảnh hội thoại giữa người dùng.

## Kết nối và hàng đợi

Giữ RAG nhiều bước: hiểu câu hỏi → tìm/đọc nguồn được cấp quyền → tổng hợp → kiểm chứng. Không dùng bản một lần gọi. Giữ kiểm chứng số tiền/ngày/nguồn và chặn nội dung thiếu bằng chứng.

Mọi chức năng dùng chung giới hạn endpoint và khóa advisory PostgreSQL qua các worker. Chat được ưu tiên trước việc nền; hàng đợi và thời gian chờ có giới hạn, quá tải báo AI_BUSY. Không bảo đảm công bằng tuyệt đối giữa nhiều tiến trình.

Tối đa một lần thử lại trên CÙNG model khi kết nối thất bại trước khi truyền nội dung hoặc server trả lỗi tạm thời được đánh dấu. Không tự đổi model; không thử lại lỗi quyền, quota, nội dung sai, timeout đọc không xác định hoặc stream đã phát. Mỗi yêu cầu nghiệp vụ vẫn có một execution/ledger và cơ chế chống trùng hiện có. Việc sửa JSON có kiểm chứng trong pipeline là cơ chế riêng, không phải chuyển model.

## Đổi embedding

Phải xác nhận lập lại chỉ mục. Vector cũ giữ riêng theo model/identity. Worker bổ sung vector thiếu theo tenant và đúng quyền chat/B2B/phân tích, xử lý lô nhỏ và tiếp tục sau restart. Trong lúc chờ, tìm từ khóa và đọc tài liệu vẫn hoạt động; tìm ngữ nghĩa có thể chưa đầy đủ. Cache kiểm tra model identity hiện tại. Chỉ thay số suất không đổi vector identity.

## Migration và triển khai

Migration AI f9a2c7d4b810 tạo ai_runtime_models, chuyển lựa chọn đang có rồi xóa ai_usage_policy. Tham chiếu sai làm migration thất bại và rollback, không bỏ mất lựa chọn. Giữ provider/model, ID, lịch sử, tài liệu, vector, hội thoại và dữ liệu gói. Down phục hồi cấu trúc chính sách cũ cùng lựa chọn model, không phục hồi các giá trị Nâng cao đã xóa; cần backup trước nâng cấp để khôi phục toàn bộ.

Trước khi triển khai: sao lưu ai_db và cấu hình, tạm dừng ghi cấu hình. Cập nhật AI và migration, rồi Platform và Web; Mobile chỉ đồng bộ thông báo lỗi. Không chạy seed hoặc tạo lại gói đã bán. GET/PUT usage-policy đã bỏ ở cả AI lẫn Platform.

Kiểm tra chatbot, B2B và MF06, rồi chạy câu hỏi có đáp án và đo tải trên đúng phần cứng. 40 câu đạt không bảo đảm mọi tài liệu mới đều đúng hoặc 50 người hỏi khác nhau đều được trả lời nhanh.
