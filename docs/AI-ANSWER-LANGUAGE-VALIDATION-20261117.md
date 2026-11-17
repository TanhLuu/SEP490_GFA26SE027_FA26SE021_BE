# Ngôn ngữ phần trả lời tài liệu — 17/11/2026

## Lỗi và bản sửa

Hội thoại A71 có 4 tin nhắn: “Leader lf ai” → hỏi rõ đối tượng → “Trong tài liệu” → “The leader of the group/project in the document is Lưu Tiến Anh.” Người và nguồn phiên bản 3 đúng, nhưng văn xuôi sai ngôn ngữ. `answer_language` đã chọn vi; `JsonTextValidator.output_language` trước đây chỉ ảnh hưởng chỉ dẫn repair, không kiểm tra nội dung.

Đã thêm kiểm tra phần giải thích theo output_language sau các validator nội dung/bằng chứng. Tên riêng, tiêu đề, thuật ngữ và trích dẫn nguyên văn được đối chiếu với evidence rồi loại khỏi phần dùng để xét ngôn ngữ. Nhờ đó không khôi phục lỗi cũ chặn toàn bộ tên đề tài tiếng Anh. Câu English có vài tên Việt không còn được xem là lời giải thích Việt.

Payload sinh đáp án có response_language riêng và chỉ dùng dòng câu hỏi đã làm rõ đầu tiên; truy vấn tiếng Anh bổ sung phục vụ truy hồi không được trình bày như câu hỏi chính của người dùng. Giữ số/ngày/định danh, HTML, script và marker validator; không thêm lượt repair vượt ngân sách một lần của cả lượt. Cache revision `bilingual-document-chat-20261117-v9` tách đáp án cũ chưa được kiểm tra ngôn ngữ.

Không đổi API, APK, model, nguồn tài liệu hoặc DB schema. Hội thoại cũ giữ nguyên, chỉ lượt mới dùng bản sửa.

## Kiểm chứng

**216 unit test qua**. Các ca mới gồm câu English có tên Việt, câu English đúng nguyên văn nguồn nhưng không được đánh dấu trích dẫn, tên Anh dài không đặt trong ngoặc kép, tiêu đề Việt trong đáp án Anh, trích dẫn có nguồn, yêu cầu EN/VI đảo chiều và kiểm tra số/script/HTML vẫn hoạt động. Câu lỗi thực tế bị chặn; câu “Leader của nhóm đề tài trong tài liệu là Lưu Tiến Anh.” được nhận.

Gateway dùng b1, đã xác minh khác tài khoản điện thoại; hội thoại QA tự deactivate:

| Yêu cầu | Quan sát |
|---|---|
| Leader lf ai | Hỏi làm rõ bằng Việt. |
| Trong tài liệu | “Trưởng nhóm là Lưu Tiến Anh.”, 5 citation phiên bản 3. |
| Who is the leader of the project in the document? | “The leader of the project is Lưu Tiến Anh.”, 5 citation. |
| Tên tiếng Anh của đề tài trong tài liệu là gì? | Lời dẫn Việt, giữ đúng tên Anh đầy đủ trong ngoặc kép, 5 citation. |
| Summarize this document in Vietnamese. | Văn xuôi Việt, nhưng không có nhãn chỉ tóm tắt phần đã đọc; ca tự động không đạt tiêu chí này. |
| Tóm tắt tài liệu bằng tiếng Anh. | Văn xuôi Anh và nhãn phần đã đọc đúng. Kiểm tra thủ công phát hiện gán leader nhầm sang Nguyen Phi Duy, trong khi bảng nguồn ghi Lưu Tiến Anh; không tính là đúng nội dung. |

Log `.local/run-logs/answer-language-validation-20261117.private.json`. Vòng tự động có 5/6 ca đạt các tiêu chí đã mã hóa, nhưng không được báo là 5/6 đúng nội dung vì ca tóm tắt Anh có lỗi vai trò. Nhiệm vụ kiểm tra ngôn ngữ của chuỗi trên điện thoại đạt; các lỗi tóm tắt là vấn đề còn lại, không được che bằng HTTP 200 hoặc citation.

## Giới hạn

Nhận diện văn xuôi/tên riêng là heuristic, không bảo đảm mọi câu pha ngôn ngữ. Trích dẫn phải khớp nguồn để được miễn kiểm tra phần ngôn ngữ; đây không phải kiểm chứng đầy đủ quan hệ ngữ nghĩa. Template tài khoản/danh tính hệ thống vẫn theo tiếng Việt như trước; phạm vi thay đổi này là phần trả lời được model sinh.

Các lỗi còn lại đã quan sát: có thể thiếu nhãn bao phủ ở một cách yêu cầu tóm tắt Anh→Việt, và model có thể nhầm người–vai trò khi tóm tắt dài. Cần đánh giá riêng; bản sửa này không khẳng định mọi câu trả lời đã chính xác. Chưa commit/push.
