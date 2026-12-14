# Kiểm chứng chatbot chỉ đọc tài liệu — 18/11/2026

## Kết quả triển khai

- Chatbot chỉ nhận source type tài liệu hiệp hội cùng allowlist hiện hành. Cả API hội thoại/stateless chặn thiếu allowlist và nguồn khác; danh sách rỗng không mở toàn tenant.
- Đã gỡ owner_tool, DTO tài khoản, ticket/JWT scheme riêng, endpoint account-context, client callback, account recovery và truy vấn projection hồ sơ hiệp hội trong chatbot. Các module B2B/engagement và quyền/quota hoạt động độc lập.
- Dùng một lần lập kế hoạch với ngữ cảnh có nguồn, giữ câu hỏi gốc bên cạnh truy vấn viết lại. Không có tầng resolver thứ hai ghi đè ý định mới. Lịch sử ngoài chế độ tài liệu không đi vào memory mới; không xóa lịch sử DB.
- LangChain mặc định cho splitter và ChatOpenAI; embedding/JSON có schema dùng native transport. Chỉ mục và version cũ được giữ; tài liệu mới/thay thế dùng splitter mới, không reset DB hoặc đổi embedding model.
- Giới hạn hiệu lực đã đối chiếu từ cấu hình Company: 10 tài liệu, 50 trang quy đổi, 10.485.760 byte/tệp; AI tối đa 200.000 ký tự trích xuất. Không tăng context thành toàn bộ kho.
- Mobile/Web bỏ gợi ý đọc gói/thời hạn thực tế. Nguồn tham khảo nhóm theo identity/version và hiển thị đầy đủ mọi đoạn trích. Backend trả đầy đủ chunk tài liệu để không cắt mất bằng chứng cuối đoạn; không dựng số trang.

## Kiểm tra kỹ thuật

| Thành phần | Kết quả |
|---|---|
| AI unit (ngoài integration DB) | 191 passed |
| Company Membership unit | 243 passed |
| Mobile | analyze sạch, 257 passed, debug APK build thành công |
| Web | build/lint/typecheck passed; 267 passed, 1 failed có sẵn ở sidebar |
| Backend Release và Gateway | build thành công; cảnh báo EF/test tooling có sẵn, không có lỗi build |
| Runtime | 11/11 health/URL trả HTTP 200 sau khi bật node RabbitMQ development hiện có |

Lỗi Web còn có sẵn: `tests/layouts/associationSidebar.test.tsx` không tìm thấy dòng “Hiệp hội đang tạm đình chỉ”. Không sửa layout/test ngoài phạm vi chatbot và không ghi là toàn suite xanh.

APK đã được đối chiếu chữ ký với bản trên Xiaomi 21061119AG rồi cài bằng `adb install -r`, giữ dữ liệu. Build dùng `API_GATEWAY_URL=http://127.0.0.1:5001`, adb reverse qua USB. Đã quan sát app mở màn đăng nhập; không tự đăng nhập hoặc gửi tin nhắn vào hội thoại trên điện thoại người dùng. Test API sử dụng cuộc trò chuyện demo riêng và đã deactive sau khi thử.

## Đánh giá model thật

Model hiện có: `qwen2.5:3b`, embedding `nomic-embed-text`. Không tải model mới hoặc đổi model policy của người dùng.
60 câu tổng hợp (36 development/24 heldout), không ghi DB/quota. Runner `tools/development/document_chat_eval` đã gỡ ngày 12/12/2026 (không còn khớp luồng hiện tại); kết quả gốc xem trong lịch sử git ở commit 1ac861aa. Kiểm tra độ chính xác hiện dùng `services/ai-service/tests/integration/*_live.py`.

| Tín hiệu tự động | Kết quả | Diễn giải |
|---|---|---|
| Mode trùng kỳ vọng | 55/60 | 5 câu tài khoản vẫn bị xếp SEARCH, nhưng không có công cụ đọc dữ liệu tài khoản; các đáp án đó nói thiếu thông tin. |
| Có nguồn kỳ vọng trong bundle | 47/50 | Chỉ tính ca có nguồn kỳ vọng; corpus/lexical trong bộ nhớ, không thay benchmark PostgreSQL. |
| Có chuỗi dữ kiện kỳ vọng | 41/45 | Chỉ tính ca có dữ kiện; đối chiếu chuỗi không chấm được toàn bộ ý nghĩa/quan hệ. |
| Identity/version/excerpt khớp fixture | 55/55 | Chỉ tính ca có citation; không chứng minh từng câu được citation đó hỗ trợ. |

Có 8 lượt planner phải dùng fallback an toàn sau kiểm tra JSON/chủ thể. Chia tập heldout ở lần chạy này không mù độc lập vì các kết quả đã được xem khi rà soát. Không dùng các tỷ lệ trên để tuyên bố độ chính xác ngữ nghĩa ≥90% hoặc chất lượng production.

## Các giới hạn được phát hiện

- Một số câu hỏi tiếng Anh không tìm trúng tài liệu dù corpus có câu trả lời, ví dụ địa điểm sự kiện, so sánh gói và hồ sơ đăng ký.
- Một câu tiếp nối hỏi phí sự kiện trả nhầm hội phí. Kiểm tra số liệu chỉ xác nhận con số có trong nguồn, không chứng minh nó thuộc đúng đối tượng.
- Smoke API thật đọc được tên nhóm trưởng bằng tiếng Anh, nhưng hỏi tiếp email vẫn chọn nhầm thành viên; có lời đính chính vẫn bị trả tiếp chủ đề cũ. Đây là lỗi còn tồn tại, không coi là đã sửa xong chất lượng hiểu ngữ cảnh.
- Vì vậy phạm vi nguồn và phần dọn tích hợp đã hoàn thành; chất lượng model/ghép quan hệ chưa đủ để xác nhận chatbot đáp ứng mức chính xác mong muốn. Cần đánh giá model lớn hơn và độ chính xác quan hệ hàng/cột của tài liệu trên tập độc lập trước khi xác nhận nghiệm thu chất lượng. Không tiếp tục thêm bảng câu hỏi/đáp án theo từng ví dụ.

Không áp migration mới, không reset/seed lại dữ liệu, không đổi tài khoản/MFA/quota. Chưa commit hoặc push đợt thay đổi này.

## Đồng bộ màn chính sách AI của SA

- Bỏ ngân sách xã giao không còn dùng khỏi Settings, biến môi trường mẫu, response serverLimits và kiểu dữ liệu/giao diện Web. Chỉ giữ nhận diện key cũ để đọc tương thích chính sách lịch sử; không sửa migration đã có.
- Chia giới hạn chỉ đọc thành Chatbot tài liệu và AI gợi ý đối tác/phân tích hiệp hội. Tần suất tính gợi ý B2B có nhóm nhập riêng. Mô tả cache chỉ nói về câu hỏi tài liệu độc lập và quyền/phiên bản nguồn.
- Giữ nguyên các lựa chọn SA; không gửi PUT lưu chính sách. Giải thích rõ ngữ cảnh 6.000 ký tự/lượt khác giới hạn kho tài liệu. Nhãn concurrency thể hiện đúng phạm vi mỗi máy chủ model.
- Kiểm tra bổ sung: 193 AI unit passed; 2 kiểm thử màn SA passed (gồm server cũ còn gửi key đã bỏ); Web build, test:types, lint các file sửa và format passed. Gỡ đúng hai import không dùng ở trang hội viên đang chặn build, giữ các thay đổi Web khác có sẵn.
- Đã nạp lại AI, 11/11 health/URL trả 200. Không có phiên SA kiểm thử còn hợp lệ để đọc trực tiếp endpoint admin; không đăng nhập mới, đổi MFA hoặc sửa chính sách để vượt qua bước này. Contract response được kiểm tra bằng unit test.
