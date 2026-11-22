# Đánh giá thành phần chatbot tài liệu

Chạy bằng Python venv của `services/ai-service`:

```powershell
services/ai-service/.venv/Scripts/python.exe tools/development/document_chat_eval/run.py --output .local/document-chat-evaluation.json
```

60 câu thuộc 12 nhóm, 36 development và 24 heldout. Nhãn heldout chia tập câu hỏi; lần kiểm chứng 18/11 đã xem kết quả khi rà soát nên không phải đánh giá mù độc lập. Fixture tổng hợp không chứa dữ liệu người dùng. Không kết nối DB ứng dụng, không tạo tenant và không ghi quota. Có tiếng Việt/Anh, không dấu, câu tiếp nối, đổi ý, dữ liệu ngoài phạm vi, dữ kiện thiếu và các vai trò/email riêng biệt.

Runner dùng splitter LangChain, transport native cho JSON/embedding, ChatOpenAI cho đáp án, planner/validator và phép fusion/rerank/grounding của ứng dụng. Candidate corpus được tạo trong bộ nhớ; lexical matching giản lược, nên đây **không phải** benchmark PostgreSQL/HNSW hoặc E2E Gateway, permission, streaming và tải đồng thời. Những ranh giới đó được kiểm thử riêng.

Runner có đường xã giao và fallback truy vấn literal khi planner không qua kiểm tra, tối đa một lần repair cho lượt. Không tái hiện toàn bộ persistence, ngân sách và model policy của ExecutionService; cần smoke API thật để bổ sung.

`route_ok` kiểm tra phân loại, `retrieval_ok` kiểm tra nguồn kỳ vọng có trong bundle, `citation_identity_ok` kiểm tra identity/version/excerpt. `fact_signal` chỉ là tín hiệu đối chiếu dữ kiện dạng chuỗi, không là chấm điểm ngữ nghĩa hoặc chứng minh không hallucinate. Phải đọc đáp án/citation, đặc biệt nhóm absent và compare. Không tuyên bố độ chính xác 90% từ một cột tự động; ghi kết quả và hạn chế model thật trong báo cáo kiểm chứng.
