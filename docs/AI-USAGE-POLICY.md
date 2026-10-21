# Chính sách sử dụng AI và tái sử dụng câu trả lời

SA mở **Quản trị AI → Thống kê sử dụng AI → Chính sách sử dụng AI**. Đọc/sửa đều qua Platform với quyền SUPER_ADMIN; AI chỉ nhận khóa máy quản trị Platform. Người sửa lấy từ phiên đăng nhập, không từ dữ liệu FE.

Chính sách là các phiên bản bất biến. Mỗi lần lưu có UUID chống lặp và phiên bản dự kiến để ngăn ghi đè thay đổi của SA khác. Khôi phục tạo phiên bản mới. Cấu hình chưa được SA lưu vẫn dùng các giá trị triển khai hiện có; thay đổi áp dụng từ câu hỏi tiếp theo.

Các giới hạn: token đầu ra cho chat, tổng hợp/so sánh, giải thích đối tác và giải thích hoạt động; ngữ cảnh tài liệu, lịch sử hội thoại; thời hạn cache và số lần chuyển model khi lỗi. Độ dài trả lời có ngắn gọn/đủ ý/chi tiết. Giá trị thực tế luôn chịu mức thấp nhất của chức năng, gói, model và ngân sách còn lại. Trang chi tiết hiệp hội hiển thị các nguồn giới hạn và giới hạn theo từng model. Không đổi model, prompt v5 mặc định, quyền gói hoặc reset quota.

## Token

`AI_TOKENIZER_FILES_JSON` là bản đồ **tên model chính xác → tokenizer.json cục bộ**, do người triển khai quản lý. Không cho người dùng/SA nhập đường dẫn tệp. Không tự tải tokenizer trong một yêu cầu. File không hợp lệ, thiếu, quá 32 MiB hoặc model chưa có tokenizer sẽ dùng ước lượng UTF-8 cộng phần khung. Khi có tokenizer đúng model, nội dung được đếm bằng tokenizer; khung chat vẫn có phần ước lượng vì template của nhà cung cấp có thể khác. Token nhà cung cấp báo về luôn dùng để quyết toán; không gọi API AI thêm chỉ để đếm token.

Local đã cấu hình tokenizer từ [kho chính thức Qwen](https://huggingface.co/Qwen/Qwen2.5-3B-Instruct), có commit và SHA-256 trong báo cáo kiểm thử. API sử dụng cục bộ theo [Tokenizers](https://github.com/huggingface/tokenizers/blob/main/bindings/python/README.md). Khi triển khai máy/container khác phải cấp file/bản đồ tương ứng, nếu chưa có thì dùng dự phòng an toàn.

Đổi chủ đề sẽ bỏ lịch sử khỏi prompt. Câu hỏi nối tiếp giữ chủ đề qua các lượt cảm ơn/chào hỏi và các câu nối tiếp ngắn, chỉ trong ngân sách ký tự. `historyMaxChars=0` tắt cả lịch sử lẫn gợi ý chủ đề trong câu hỏi. Câu trả lời cũ không trở thành nguồn tìm tài liệu. Không thêm trí nhớ cá nhân dài hạn hoặc chia sẻ lịch sử giữa các tài khoản/cuộc trò chuyện.

Lời chào, cảm ơn và câu hỏi chưa nêu chủ thể được phân luồng trước RAG. Model trả lời tự nhiên với prompt ngắn, tối đa 96 token đầu ra (vẫn chịu giới hạn gói/model/ngân sách). Không tìm tài liệu/tạo vector cho các lượt này; không trả câu xã giao bằng một mẫu đáp án cố định. Các câu như “Cảm ơn, nhưng hạn nộp?” vẫn đi qua tìm kiếm có ngữ cảnh. Giữ đầy đủ kiểm tra quyền, hạn mức, quyết toán và chống lặp.

Yêu cầu viết lại như “Giải thích dễ hiểu hơn” dùng lại bộ đoạn nguồn sau khi đọc và kiểm tra quyền/phiên bản/hiệu lực từ DB. Không lấy lời AI trước đó làm bằng chứng. Nguồn đã đổi, bị tắt, hết hạn hoặc mất quyền xem sẽ được tìm lại; nguồn hợp lệ không cần thêm lần tạo vector.

Tạo vector chỉ giữ ngân sách đầu vào, không giữ thêm hàng nghìn token đầu ra. Kiểm tra đủ ngân sách ngày/tháng vẫn diễn ra trước khi gọi nhà cung cấp; quyết toán theo usage thực. DB cho phép reserved_output_tokens = 0, và mã ứng dụng chỉ cho phép trường hợp này với embedding.generate.

Model báo `length`/`max_tokens`, hoặc chạm giới hạn mà không báo lý do kết thúc, sẽ trả `AI_OUTPUT_TRUNCATED`. Không lưu câu trả lời dở vào hội thoại/cache, không tự gọi lại; token thực đã tiêu vẫn được ghi. Web và Mobile giữ nội dung nhập và hướng dẫn chia câu hỏi.

## Cache và đồng thời

Chỉ chia sẻ câu hỏi độc lập về tài liệu hiệp hội. Lời dẫn “Cho tôi hỏi…” được bỏ khi chuẩn hóa; phần hỏi về bản thân, dữ liệu tài khoản/định danh hoặc phụ thuộc ngữ cảnh không dùng chung. Khóa gồm hiệp hội, câu hỏi chuẩn hóa, phạm vi tài liệu Company cho phép, phiên bản nguồn/nội dung, model/gói, prompt, thuật toán và chính sách. Không tìm câu tương tự theo nghĩa để dùng lại; chỉ khớp câu chuẩn hóa giữ nguyên chủ thể, phủ định, con số và điều kiện.

DB giữ câu trả lời lấy trực tiếp từ nguồn mặc định **7 ngày**, SA chọn được tới **30 ngày**. Mỗi đoạn của câu trả lời phải có nguyên văn trong các đoạn nguồn đầy đủ, không chỉ bản xem trước 600 ký tự. Câu do model tổng hợp hoặc chưa đủ thông tin chỉ giữ tối đa **10 phút** và chỉ dùng lại cho câu trùng, không coi kiểm tra định dạng/ngôn ngữ là chứng minh đúng sự thật. Giữ trích nguồn nội bộ để Company tiếp tục kiểm tra quyền. Không lưu câu hỏi gốc trong cache. TTL không gia hạn khi đọc. Nguồn thay đổi làm khóa cũ không còn dùng được. Xóa tài liệu xóa cache DB của tenant, cùng giao dịch; khóa nguồn ngăn tác vụ cũ ghi lại payload sau purge. Dọn cache hết hạn chạy mỗi phút, độc lập với tác vụ xóa projection. Bộ nhớ L1 cũng được dọn theo TTL.

Không đổi schema: tận dụng JSONB của `ai_shared_answers` cho dấu đối chiếu nguồn và hash câu hỏi; lịch sử hội thoại và trích nguồn hiện có làm trí nhớ trong phiên. Không cần migration. Các cấu hình SA đã lưu vẫn giữ nguyên, không bị tự nâng TTL. Nếu còn 600 giây, SA chọn lại 7 ngày và lưu để bật thời hạn dài hơn.

Khóa phiên PostgreSQL gộp câu hỏi đồng thời, qua các tiến trình. Không giữ giao dịch ORM trong lúc gọi model. Mỗi người vẫn có cuộc trò chuyện, kiểm tra quyền, UUID execution và cặp tin nhắn riêng; không dùng chung đối tượng kết quả chứa danh tính của người đầu tiên.

Thống kê theo chức năng chỉ tính các execution có số liệu chi tiết mới, không suy diễn cache hit bằng 0 từ lịch sử trước migration. Thống kê model và tổng token lịch sử giữ nguyên. Thời gian hiển thị là thời gian execution, không phải toàn bộ đường đi qua UI/Gateway/tìm kiếm.

## Giới hạn của bảo đảm

Kiểm tra ngôn ngữ, dấu prompt, nguồn, định dạng và số liệu vẫn giữ. Chúng không chứng minh mọi suy luận của model 3B đều đúng. Cache và tối ưu token không làm model hiểu tốt hơn. Cần dùng bộ câu hỏi chuẩn để đánh giá và không coi một tỷ lệ đối chiếu từ khóa là độ chính xác toàn hệ thống.
