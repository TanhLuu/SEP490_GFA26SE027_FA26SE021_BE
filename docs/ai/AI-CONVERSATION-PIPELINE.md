# Chatbot tài liệu hiệp hội — 18/11/2026

## Phạm vi

Chatbot Business chỉ tra cứu, giải thích, tóm tắt và so sánh nội dung tài liệu ACTIVE của hiệp hội đang chọn mà Company cấp quyền đọc. Hỗ trợ câu hỏi tiếp nối, tiếng Việt và tiếng Anh. Chính sách gói/hội phí trong văn bản có thể được giải thích; gói đang dùng, hạn thực tế, thanh toán, hóa đơn và dữ liệu dịch vụ không phải nguồn trả lời. Nếu thiếu bằng chứng, nói rõ phần nguồn tìm được chưa đủ; không dùng kiến thức ngoài nguồn để bổ sung.

Không còn công cụ đọc tài khoản, ticket, client callback, endpoint account-context hay projection hồ sơ hiệp hội trong luồng chatbot. B2B matching, phân tích mức tham gia và các màn nghiệp vụ độc lập tiếp tục hoạt động.

## Luồng xử lý

1. Gateway/IAM và Company kiểm tra chủ doanh nghiệp, company ACTIVE, membership ACTIVE và hạn mức AI. Company gửi loại nguồn tài liệu duy nhất cùng allowlist tài liệu ACTIVE từ kho của đúng tenant. Client không tự gửi quyền tài liệu.
2. AI từ chối nguồn khác hoặc thiếu allowlist ở cả API hội thoại và stateless. Allowlist rỗng không được biến thành tìm toàn tenant. Kiểm tra entitlement, conversation owner/service/actor, thời hạn, khóa hội thoại và idempotency được giữ.
3. Dựng ngữ cảnh có giới hạn. Model phân tích yêu cầu hiện tại và lịch sử cùng chế độ: SEARCH_ASSOCIATION_DOCUMENTS, ASK_CLARIFICATION, ANSWER_DIRECTLY hoặc OUT_OF_SCOPE. Không định tuyến dữ kiện bằng bảng câu hỏi cố định. Lời xã giao trọn câu có đường ngắn, không tạo dữ kiện.
4. Model viết lại câu tiếp nối thành tối đa hai truy vấn độc lập và chọn operation ANSWER/EXPLAIN/COMPARE/SUMMARIZE_SECTION/SUMMARIZE_DOCUMENT. Chủ thể/số/index phải có nguồn gốc hợp lệ. Yêu cầu đính chính hoặc rút câu hỏi không tiếp tục chủ đề cũ. Không tự chọn một tài liệu khi tóm tắt mà có nhiều nguồn chưa xác định.
5. Truy hồi hybrid lexical/vector và xếp hạng trong cùng tenant, allowlist, phiên bản hiện hành, ACTIVE và thời hạn. Truy vấn mở rộng không mở rộng quyền. Tổng topK/context theo cấu hình SA, không đưa toàn bộ kho vào prompt.
6. LangChain RecursiveCharacterTextSplitter chia từng section của tài liệu mới; ChatOpenAI gọi model self-hosted cho chat và JSON có schema ứng dụng qua response_format. Embedding dùng transport native. Không dùng LangChain agent hoặc business tools.
7. Sinh đáp án chỉ từ bằng chứng hiện tại. Nguồn giữ document identity/version/excerpt; không dựng số trang hoặc liên kết file không có trong API. Lịch sử và tiêu đề chỉ giúp hiểu câu hỏi, không chứng minh dữ kiện.
8. Kiểm tra độ dài, ngôn ngữ, số/ngày và nội dung nguy hiểm; SSE progress không có nội dung có thể phát trong lúc đọc; chỉ công bố lời đáp sau khi kiểm tra/lưu và Company xác minh quyền lần cuối. Các kiểm tra này không chứng minh mọi mệnh đề ngữ nghĩa đúng. Cần đánh giá groundedness và trích dẫn trên model thật.

## Chuyển chế độ và chỉ mục

Prompt `documents-multi-v1`, planner `documents-multi-v1`/`documents-multi-reference-v1`, reply `documents-dialogue-*-v1`. Idempotency/cache gắn phiên bản mới nên không replay đáp án nghiệp vụ từ phiên bản cũ. Khóa cũ không khớp payload sẽ trả conflict. Bộ nhớ chỉ lấy đoạn hội thoại liên tiếp cùng chế độ; lịch sử lưu trên DB không bị xóa hoặc sửa.

Giữ chỉ mục và sourceVersion đã có để không thay citation lịch sử. Chunk native và LangChain cùng hợp đồng dữ liệu/embedding nên cùng truy hồi được. File mới hoặc thay phiên bản được chia bằng LangChain; replay cùng sourceVersion không ghi lại chunk hoặc kích hoạt lại bản cũ. Muốn chia lại tài liệu cũ, AA dùng Thay thế để phát hành sourceVersion mới từ file gốc; không tái tạo file từ đoạn chồng lặp hoặc sửa vector tại chỗ. Không reset DB, quota hay lịch sử.

## Giới hạn mặc định

| Tham số | Giá trị |
|---|---|
| Tài liệu lưu mỗi hiệp hội, tính mọi trạng thái | 5 |
| Trang quy đổi mỗi tệp | 25 |
| Dung lượng mỗi tệp | 10 MB |
| Ký tự trích xuất tối đa | 75.000 |
| Định dạng tài liệu hiệp hội | TXT, DOC, DOCX |

DOCX/TXT không có trang cố định; dùng 3.000 ký tự/trang để kiểm soát upload, không hiển thị số trang giả trong citation. Web lấy giới hạn động từ API. Mobile chỉ có chat Business; AA quản lý tài liệu trên Web.

## Kiểm chứng

Unit test kiểm tra hợp đồng không còn owner_tool, chặn nguồn/allowlist sai, tách lịch sử cũ, quota/ownership và công cụ đọc tài liệu. Không dùng số test pass để tuyên bố model hiểu đúng 90% câu hỏi. Bộ đánh giá model thật cần tách retrieval, tính có căn cứ và trích dẫn; có câu hỏi giữ lại, câu hỏi tiếp nối, đa tài liệu, ngôn ngữ, mâu thuẫn, thiếu thông tin và dữ liệu tài khoản ngoài phạm vi. Kết quả thực tế được ghi riêng sau khi chạy.


## Luồng đọc nhiều nguồn hiện hành — 18/11/2026

`assistant_planner` trả operation, document_indices và document_scope (SEARCH/ALL).
ALL dùng toàn bộ allowlist hiện tại từ Company, kể cả khi danh sách tiêu đề cấp planner bị rút gọn.
`document_reading` dùng truy vấn tenant/ACTIVE/expiry/allowlist hiện hành;
lookup dùng hybrid retrieval/reranking, đọc toàn tài liệu lấy các chunk theo thứ tự,
luân phiên tài liệu để một file dài không chiếm hết lượt đầu.

`document_read_budget` kiểm tra ngân sách theo cửa sổ nhỏ nhất trong các model dự phòng
được cấp quyền. `reading_batches` tách các lát nguyên văn còn nguyên danh tính/hash chunk.
Reader chỉ được chọn trích đoạn có thật; đầu ra hỏng không trở thành nguồn, mà quay về
đoạn nguyên văn tương ứng. Mỗi lô tối đa hai phần nguồn, tối đa 8 lô/40 chunk mỗi câu hỏi.

`document_evidence` kiểm tra JSON tổng hợp và từng đoạn trả lời với chính các quote
được đoạn đó dẫn. Email và số phải có trong nguồn được dẫn; giữ bộ lọc ngôn ngữ và đầu ra.
Đây không phải bộ chứng minh ngữ nghĩa: model nhỏ vẫn có thể ghép nhầm quan hệ hoặc diễn giải sai.
Client hiển thị đoạn nguồn thật theo từng đoạn trả lời để người dùng đối chiếu.

`document_workflow` trả kết quả đã kiểm tra; `ConversationService.record` khóa nguồn,
kiểm tra phiên bản/quyền lại rồi ghi execution cuối và cặp tin nhắn nguyên tử.
Các execution đọc/tổng hợp con không dùng khóa idempotency công khai và không trừ câu hỏi Company.
Coverage lưu trong metadata JSON của citation đầu tiên, supports lưu cùng citation;
replay giữ nguyên mà không cần migration. Không lưu raw draft vào hội thoại.
Không có bộ nhớ câu trả lời dùng chung: mỗi câu hỏi đều đọc lại tài liệu.
Cuộc trò chuyện bị xóa cùng tin nhắn khi hội viên mở cuộc mới, hoặc sau 15 phút không có tin nhắn mới.

SSE phát tiến độ SEARCHING/READING/SYNTHESIZING; Company chỉ gửi nội dung ở done sau
kiểm tra quyền owner/membership và metadata tài liệu hiện tại. Timeout toàn luồng 180 giây;
Company 210 giây, mobile/web 240 giây. Không tự lặp lại POST, retry giữ clientRequestId.
Nguồn vượt ngân sách được báo partial; không cam kết đọc hết tài liệu 200000 ký tự trong một câu hỏi.
Các helper đọc một tài liệu/tóm tắt cũ và luồng retrieval trùng lặp đã được gỡ.
DOCX upload mới giữ hàng bảng cùng nhãn cột; tài liệu cũ cần upload phiên bản mới, không sửa chunk ngầm.

Ngân sách thích ứng: tra cứu tối đa 3 lô, giải thích một mục tối đa 4 lô, so sánh tối đa 8 lô; vẫn bị chặn bởi trần triển khai. Planner bị cắt/hỏng JSON dùng truy vấn gốc trong allowlist hiện tại; trường hợp này operation có thể quay về tra cứu và phải giữ báo cáo partial, không giả định đã đọc hết.

## Tóm tắt tài liệu và nguồn trích dẫn — 25/12/2026

Bản tóm tắt gồm ba phần: **Tài liệu này nói về gì?** (2–3 câu), **Các ý chính** (tối đa 8 ý, mỗi ý có tên và 1–3 câu) và
**Cần lưu ý** (chỉ khi tài liệu có điều cấm, hạn chót, mức phạt).

- Máy chủ chia tài liệu thành các phần đều nhau theo đề mục, nên chương cuối cũng có mặt như chương đầu. Model chỉ đọc từng phần
  (khoảng 5.000 ký tự) và viết vài câu, mỗi câu kèm số dòng nguồn.
- Từng câu được đối chiếu với đúng dòng nguồn của nó: con số, tên riêng, người thực hiện, đơn vị thời gian, mức tối thiểu/tối đa, phủ định. Câu sai được viết lại một lần, vẫn sai thì chỉ
  bỏ câu đó. Điều cấm, bảng và nhật ký do máy chủ ghi bằng lời của tài liệu.
- 2–5 tài liệu: mỗi tài liệu một khối riêng, ít ý hơn, có nguồn riêng. Câu hỏi nêu tên tài liệu thì chỉ tóm tắt tài liệu đó.
- Tóm tắt một mục: mục ngắn hiện nguyên văn hoặc bản dịch, mục dài được tóm tắt.
- Thời gian tối đa 110 giây. Tài liệu quá dài thì đọc phần đầu của từng mục và ghi rõ là chưa bao quát toàn bộ.

Nguồn của câu trả lời thường: mỗi ý trong câu trả lời có dòng chứng minh riêng (tối đa 12 dòng cho một tài liệu), kèm tên mục ở
dòng đầu (`Mục “…”:`). Các dòng liền nhau được gộp lại, mục con của danh sách đi cùng câu mở đầu danh sách. Hợp đồng với Company
không đổi: tối đa 32 nguồn, mỗi nguồn tối đa 8 đoạn trả lời; không cần migration hay cập nhật ứng dụng.
