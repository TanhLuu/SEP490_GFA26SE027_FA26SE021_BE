# Kiểm tra chuỗi hội thoại trên A71 — 17/11/2026

## Kiểm tra tiếp: giá gói và trạng thái thanh toán

Đã đọc đúng 8 tin nhắn của hội thoại mới đang mở: “Tôi đang dùng gói gì”, “Quyền lợi”, “Giá”, “Giá gói đấy sao”. Quyền lợi của Hội viên Vàng đã trả danh sách đúng; hai câu giá lại chọn FEE nên chỉ báo hóa đơn đã thanh toán. Nguyên nhân: chưa có selector PRICE trong hợp đồng công cụ.

Bổ sung PRICE xuyên suốt schema, validator, planner thường v22/v23, `owned-v4`, recovery-v3 và template tài khoản `dialogue-account-v5`. Giá lấy từ gói hiện tại khớp duy nhất trong danh mục Company; kèm chu kỳ và nhãn giá niêm yết hiện tại, không thay số tiền đã thanh toán. Thiếu/trùng gói thì không đoán giá. FEE tiếp tục chỉ trả trạng thái hóa đơn. Quyền sở hữu, ticket và API công khai không đổi.

Model local: tám biến thể giá Việt/Anh, thanh toán, quyền lợi, hạn và đổi sang tên đề tài đều chọn đúng nhánh mục tiêu. Gateway: **8/8 ca đạt tiêu chí mục tiêu** trên hội thoại QA riêng của b101, tự deactivate. Bao gồm đúng hai câu giá trên điện thoại, thanh toán, hỏi lại giá sau thanh toán và đổi sang tên Anh/Việt. Giá demo b101 là 2.000 đồng/năm; không phải báo giá thực tế hoặc giá của mọi doanh nghiệp. Các câu tài khoản không citation tài liệu; tên Anh/Việt có 5/4 citation. Lời dẫn tên Việt vẫn có mã nền tảng thừa.

**177 unit test qua**. Có kiểm tra số thập phân/chu kỳ tháng/năm, phân biệt giá với thanh toán, giá thiếu không được đoán, selector PRICE không mở đọc riêng khi thiếu phạm vi sở hữu. Log `.local/run-logs/price-followups-validation-20261117.private.json`. Không gửi tin hoặc sửa hội thoại điện thoại, không reset quota. Bộ kiểm tra là hồi quy theo tình huống, không chứng minh mọi cách hỏi đều đúng.

## Bổ sung mới nhất: quyền lợi và đổi ngôn ngữ sau tóm tắt

Đọc đúng toàn bộ 12 tin nhắn của hội thoại đang mở: gói → “Quyền lợi” → hạn → tóm tắt tài liệu → “Tên tiếng ạnh là gì” → “Tiếng việt”. Quyền lợi trả nhầm tổng quan, còn câu cuối kéo lại câu hỏi thời hạn và dùng tên file. Đây là các lỗi chưa được bộ thử trước bao phủ.

Sửa hiện hành:

- Thêm selector nội bộ BENEFITS, schema/validator/planner tương ứng (`owned-v3`). Trình bày danh sách quyền lợi và hạn mức từ gói hiện tại khớp duy nhất trong dữ liệu Company; không dùng quyền lợi gói khác khi thiếu/trùng tên. OVERVIEW cũng có quyền lợi. Template `dialogue-account-v4`; không đổi API công khai.
- Ngữ cảnh gửi model chỉ giữ đoạn hội thoại gần nhất trong cùng nguồn ACCOUNT hoặc DOCUMENTS và cùng tài liệu. Dừng trước chủ đề tài khoản hoặc tài liệu khác; không xóa lịch sử lưu. Ngân sách context, allowlist/ACTIVE/tenant và việc đọc lại nguồn không thay đổi.
- `reference-v6` chọn lại operation của yêu cầu đã nối chủ thể, thay vì giữ operation đoán từ câu đứng riêng. Tên/dữ kiện không tự kế thừa SUMMARIZE; yêu cầu tóm tắt hiện tại vẫn giữ operation tóm tắt. Giữ tương thích dạng query cũ khi chuẩn hóa.
- Cache revision `bilingual-document-chat-20261117-v6`, không chia sẻ kết quả có lịch sử.

Bản cuối qua Gateway: **6/6 ca đạt tiêu chí mục tiêu**, dùng b101 trong hội thoại QA riêng và tự deactivate. Quyền lợi đúng danh sách gói Tiêu chuẩn của b101: 10 bài B2B, 30 kết nối/tháng, 15 lịch hẹn/tháng, 50 câu AI/tháng; không citation tài liệu. Hạn đọc công cụ. Tóm tắt gắn nhãn phần đã đọc. Tên Anh và Việt đúng nội dung, câu “Tiếng việt” không chứa thời hạn hay nhãn tóm tắt. Model vẫn nhắc thêm mã file trong lời dẫn hai câu tên; không tính ca này là đã hết mọi vấn đề diễn đạt. Lần chạy trước còn nhãn tóm tắt sai và đã được sửa; kiểm tra mục tiêu chấp nhận nhãn file làm lời dẫn, không coi đó là tên dự án.

Thử thêm bản sao đúng 12 tin nhắn điện thoại (bao gồm câu sai), lặp “Tiếng việt”: model chọn ANSWER, lấy đúng tên Việt từ nguồn hiện hành. `prior_requests` chỉ còn tóm tắt, tên Anh và yêu cầu đổi Việt; không còn câu hỏi thời hạn tài khoản. Đây là probe chỉ đọc DB + model + retrieval/validator, không ghi execution/tin nhắn và không tiêu thụ quota; không phải gửi thêm tin qua Gateway trong hội thoại thật.

Log `.local/run-logs/benefits-language-validation-20261117.private.json` và `.local/run-logs/existing-phone-context-shadow-20261117.private.json`. Unit suite: **171 passed**. Kiểm thử gồm thiếu/trùng gói, quyền lợi không bật, limit hữu hạn/không giới hạn, cắt ngữ cảnh khi đổi nguồn/tài liệu, operation và câu ngôn ngữ rút gọn. Không chạy DB integration. Các kết quả dưới giữ lịch sử đợt trước; không dùng 6/6 làm tỷ lệ chính xác tổng quát.

## Bổ sung sau phản hồi mới: câu hỏi thời hạn rút gọn

Đọc toàn bộ 4 tin nhắn của cuộc trò chuyện mới đang mở trên A71: “Tôi dùng gói gì” trả Hội viên Vàng, “Thời hạn đến khi nào” bị chuyển sai sang tài liệu. Bản trước dùng `needs_previous_context` để quyết định có giữ lịch sử ACCOUNT hay không; câu này không thỏa heuristic nên mất chủ đề. Kết quả 4/4 trước đó chưa bao phủ biến thể này.

Sửa hiện hành: bỏ heuristic khỏi quyết định giữ lịch sử ACCOUNT; planner `owned-v2` nhận lịch sử có giới hạn để phân biệt câu hỏi thiếu đối tượng với chủ đề mới. Không thêm từ “đến” vào từ điển định tuyến. Sau các lượt tài khoản, nguồn ACCOUNT được giữ bằng turn có kiểu `dialogue-account-v3`, kể cả khi câu hỏi gốc đã ra ngoài ngân sách lịch sử. Ticket Company và kiểm tra scope vẫn áp dụng mỗi lần đọc; lượt legacy chỉ kế thừa khi có yêu cầu sở hữu rõ.

Model vẫn có thể nhầm field EXPIRY/PACKAGE_EXPIRY, nên template hiện trình bày **hai ngày có nhãn riêng** từ công cụ tài khoản. Không dùng ngày tư cách hội viên thay ngày gói; thiếu ngày gói thì nói thiếu. Kiểm thử dùng hai ngày khác nhau để tránh dữ liệu demo trùng ngày che lỗi.

Gateway bản cuối: chuỗi 7 câu dùng b101 trong hội thoại QA mới, tự deactivate, không dùng tài khoản/hội thoại đang mở trên điện thoại. “Tôi dùng gói gì”, “Thời hạn đến khi nào”, “Bao giờ hết hạn”, “When does it expire?”, câu hỏi giá và hạn đều dùng công cụ tài khoản, không citation tài liệu. Hai câu đổi chủ đề về tên Anh/Việt trả đúng tên trong nguồn với 5/4 citation. 7/7 đạt tiêu chí mục tiêu; template tài khoản hiện vẫn bằng Việt kể cả hỏi Anh. Log `.local/run-logs/expiry-followups-validation-20261117.private.json`.

Unit test hiện hành: **165 passed**, gồm truyền ngữ cảnh vào planner cho câu không có từ dẫn chiếu, giữ nguồn typed ACCOUNT qua nhiều lượt, và hai ngày khác nhau/thiếu ngày gói. Đây là kiểm chứng tình huống, không bảo đảm chính xác tổng quát. Hội thoại cũ không bị sửa; bản mới áp dụng lượt mới. Các phần dưới giữ kết quả đợt kiểm tra trước.

Đã đọc màn hình Android bằng ADB và đối chiếu toàn bộ 8 tin nhắn lưu của đúng cuộc trò chuyện đang mở tại Hòa Bình. Chỉ đọc hội thoại thật; không gửi tin, sửa tin, đổi tài khoản hoặc reset quota trên điện thoại.

## Lỗi quan sát

1. “Tôi dùng gói gì” trả đúng Hội viên Cơ bản của tài khoản trên điện thoại.
2. “Giá với thời hạn của gói này và đến bao giờ” chuyển nhầm sang tài liệu, rồi hỏi người dùng nhắc lại gói.
3. Tên đề tài Anh đúng nhưng lời dẫn sinh sai “đa thuêant” và nhắc tên file thừa. Đây là lỗi diễn đạt của model, không phải lỗi thiếu tenant. Metadata hội thoại khớp Hòa Bình trên màn hình.
4. “Tiếng việt là gì” bị trả thành giải thích tiếng Việt có dấu, bỏ mất đối tượng và trường “tên đề tài” ở lượt trước.

## Sửa và kiểm chứng

- Planner `owned-v1` có đầu vào gọn để chọn công cụ khi có phạm vi sở hữu hợp lệ; không đưa danh mục tài liệu vào quyết định đó. Rào quyền Company/ticket không thay đổi. Kế hoạch thường v20/v21.
- Sau lượt tài khoản, câu hỏi mới được phân loại riêng; câu dẫn chiếu vẫn dùng ngữ cảnh tài khoản. Tránh cả hai lỗi kéo gói sang tài liệu và kéo tên đề tài về gói.
- OVERVIEW hiển thị thêm giá niêm yết từ danh mục hiện tại khi chỉ có một gói trùng tên. Không suy ra giá đã thanh toán, không đoán khi thiếu/trùng tên; ngày gói và ngày hội viên trình bày riêng.
- Reference `reference-v4` nhận tối đa hai yêu cầu người dùng trước đó để giữ đối tượng/trường khi chỉ đổi ngôn ngữ. Lời AI cũ không là bằng chứng.
- Không đọc/ghi cache dùng chung khi hội thoại đã có lịch sử. Cache revision `bilingual-document-chat-20261117-v5`. API/DB/Mobile không đổi.
- Prompt yêu cầu tên chính xác với lời dẫn ngắn, thuật ngữ giữ nguyên hoặc dịch trọn vẹn; chưa có kiểm chứng ngữ nghĩa tổng quát để bảo đảm model không còn lỗi diễn đạt.

Lần thử đầu lộ thêm hồi quy chọn công cụ và đã được sửa. Một lần thử b103 bị quota 403, không tính là đạt. Bản cuối kiểm tra bằng cuộc trò chuyện QA mới của b102, tự deactivate sau khi chạy:

| Câu hỏi đúng nguyên văn trên điện thoại | Kết quả bản cuối |
|---|---|
| Tôi dùng gói gì | Đọc công cụ tài khoản: Hội viên Vàng của b102, không citation tài liệu. |
| Giá với thời hạn của gói này và đến bao giờ | Giá niêm yết 2.000 đồng/năm theo dữ liệu demo, hạn gói 22:16 ngày 16/11/2027 UTC+7; ghi rõ khác xác nhận tiền đã đóng. Không citation tài liệu. |
| Tên đề tài tiếng anh là gì | Đúng tên Anh đầy đủ, lời dẫn ngắn, không “thuêant”/tên file; 5 citation. |
| Tiếng việt là gì | Đúng tên Việt trong nội dung; 4 citation. Lời dẫn vẫn nhắc thêm mã nền tảng không cần thiết. |

4/4 yêu cầu đạt kiểm tra nội dung mục tiêu qua Gateway. Khác biệt gói giữa b102 và tài khoản điện thoại là dữ liệu từng doanh nghiệp, không phải đáp án dùng chung. Log QA riêng: `.local/run-logs/phone-sequence-validation-20261117.private.json`; bản đọc hội thoại gốc nằm trong file private riêng. Không đưa token/mật khẩu vào báo cáo.

157 unit test qua, gồm kiểm tra giá không bị coi là tiền đã thanh toán, thiếu/trùng giá không suy đoán, reference nhận đúng câu hỏi trước, cache không được đọc khi có lịch sử. Không chạy bộ DB integration. Đây là hồi quy theo tình huống đã quan sát, không phải thước đo độ chính xác tổng quát.

Bản mới đã nạp vào AI service. Tin nhắn cũ trên điện thoại giữ nguyên; sửa áp dụng cho lượt mới. Model 3B vẫn có thể thiếu ý/sai diễn đạt; tóm tắt dài vẫn giới hạn phần nguồn đã đọc. Chưa commit/push.
