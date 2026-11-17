# Hội thoại trợ lý hiệp hội

Áp dụng khi Company gửi loại nguồn tài liệu hiệp hội và danh sách tài liệu được phép đọc, kể cả danh sách rỗng. API công khai Web/Mobile giữ nguyên, chỉ nhận văn bản trả lời. Các caller tổng quát khác giữ hợp đồng tương thích cũ. Không đổi model, không thêm bảng hay migration.

## Hiểu ý và chọn công cụ

Chốt nguồn hiện hành: `source-target-v1` chạy trước cache/RAG để tách danh tính hiệp hội đang chọn khỏi tổ chức/nhóm trong tài liệu. Tên hiệp hội lấy từ projection có quyền, vai trò mơ hồ hỏi lại, dữ liệu lãnh đạo thiếu không được suy từ leader trong file. Mệnh đề chỉ định nguồn của người dùng được tôn trọng, không thêm cổng từ khóa chủ đề. Khi chưa có query Anh, `search-translation-v1` thêm một search hint bị giới hạn; không cấp thêm quyền. Nhãn bảng ngắn và lexical prefix Anh hỗ trợ tìm role/cell. Cache revision `bilingual-document-chat-20261117-v8`. Chi tiết kiểm chứng và bản nguồn mới: [AI-SOURCE-TARGET-VALIDATION-20261117.md](AI-SOURCE-TARGET-VALIDATION-20261117.md).

Phiên bản hiện hành cho câu tài khoản: planner v22/v23, `owned-v4`, template `dialogue-account-v5`. PRICE trả giá niêm yết gói đang dùng và chu kỳ từ dữ liệu Company; FEE trả trạng thái thanh toán. BENEFITS trả quyền lợi gói đang dùng. Giá hiện tại không phải số tiền hóa đơn đã thanh toán; không đoán khi gói thiếu/trùng tên.

Sau kiểm tra quyền sở hữu cuộc trò chuyện, entitlement, thời hạn và idempotency, hệ thống dựng trạng thái hội thoại có giới hạn và nguồn gốc. Model hiểu ý để chọn công cụ bằng JSON có kiểu:

| Phương án | Xử lý |
|---|---|
| ANSWER_DIRECTLY | Chào hỏi, cảm ơn, kết thúc, giới thiệu phạm vi hoặc xác nhận hiệp hội đang chọn. Không tìm tài liệu. |
| OUT_OF_SCOPE | Với caller tài liệu hiệp hội, vẫn thử tìm trong allowlist bằng lời nhắn hiện tại. Phân loại không chứng minh nguồn không có đáp án. Không sinh kiến thức chung. |
| SEARCH_ASSOCIATION_DOCUMENTS | Làm rõ tối đa hai truy vấn; phân biệt ANSWER, EXPLAIN, COMPARE, SUMMARIZE_SECTION và SUMMARIZE_DOCUMENT; đọc lại nguồn hiện hành rồi trả lời có kiểm chứng. |
| READ_MY_ACCOUNT | Chọn trường FEE/PACKAGE/PACKAGE_EXPIRY/EXPIRY/OVERVIEW, đọc dữ liệu của chính doanh nghiệp đã được cấp quyền. |
| ASK_CLARIFICATION | Hỏi làm rõ khi chưa xác định được chủ thể hoặc yêu cầu. |

Không dùng từ điển câu hỏi → đáp án để định tuyến. Ngoại lệ duy nhất là lời xã giao trọn câu (chào, cảm ơn/đồng ý, tạm biệt, kể cả cách viết thân mật như "lô", "hê lô", "oke", "bai"): `assistant_social.py` nhận diện trước khi gọi model khi trợ lý không đang chờ người dùng trả lời câu hỏi của nó, vì model 2–4B hay hiểu nhầm các dạng này thành ngoài phạm vi. Câu có thêm nội dung ("chào, phí bao nhiêu?") vẫn qua model. Ví dụ prompt chỉ minh họa hợp đồng. Rào công cụ cá nhân dựa trên nguồn gốc chủ đề và tín hiệu sở hữu trong lời nhắn; quyền đọc thật vẫn do ticket Company xác thực. Số và chủ thể của truy vấn phải đến từ lời nhắn hoặc tham chiếu có nguồn. Tên trong ví dụ không được trở thành tên thật.

Kế hoạch v20/v21 (owned-v3 khi co pham vi tai khoan) dùng ngữ cảnh có giới hạn. Mọi chủ đề có trong nguồn được phép đọc đều hợp lệ, gồm báo cáo kỹ thuật và nghiên cứu; không dùng danh sách từ khóa nghiệp vụ để cho phép tra cứu. Khi có chủ đề tài liệu, phân loại lời nhắn hiện tại trước để lời chào/cảm ơn không bị biến thành truy vấn cũ. Các yêu cầu còn lại được `reference-v6` nối với chủ thể có nguồn, dùng khóa `:context`; null giữ phương án phân loại hiện tại. Lời nhắn lịch sự có “tôi” vẫn giữ lịch sử; công cụ cá nhân tiếp tục qua rào sở hữu. Planner nhận cờ công cụ tài khoản khả dụng; yêu cầu mới hỏi trạng thái tài khoản riêng ưu tiên READ_MY_ACCOUNT, kể cả sau câu trả lời từ tài liệu. Cờ hỗ trợ chọn công cụ, không thay quyền đọc do Company xác thực. Cả hai lượt đều đối soát usage/replay, temperature hiểu ý bằng 0.

Planner nhận danh mục tối đa 16 tài liệu hiện hành, chỉ gồm thứ tự và tiêu đề; tiêu đề là dữ liệu, không phải chỉ thị. Model chọn `document_index`, server ánh xạ sang ID trong chính danh mục có quyền và giữ allowlist. Dữ liệu truyền tới model dùng JSON object thay vì grammar `oneOf`: thử trên qwen2.5:3b cho thấy grammar nhiều nhánh thiên về HELP/IDENTITY. `PlanValidator` và `ReferenceValidator` vẫn kiểm tra nghiêm hợp đồng từng công cụ, chủ thể, số và lựa chọn tài liệu.

Sau khi giải quyết chủ thể, bước sinh đáp án nhận câu hỏi đã làm rõ và lời nhắn hiện tại, không gửi lại toàn bộ trạng thái hội thoại. Sau khi model phân loại xã giao/phạm vi, server trình bày thông báo ngắn, không gọi model sinh thêm hoặc lôi dữ kiện cũ vào lời chào. Tên hiệp hội lấy từ tiêu đề projection ASSOCIATION_PROFILE đúng tenant, đang bật, chưa hết hạn do Platform quản lý; không đoán từ tài liệu hay lịch sử. Khi thiếu projection chỉ xác nhận hiệp hội đang chọn trên màn hình.

Nếu tìm tài liệu không có kết quả và có công cụ tài khoản hợp lệ, chỉ cân nhắc công cụ riêng khi có tín hiệu sở hữu hiện tại hoặc chủ đề tài khoản đã được xác nhận bằng yêu cầu sở hữu trước đó. Câu hỏi làm rõ/xã giao không xóa chủ đề nghiệp vụ. Lượt tài khoản cũ bị định tuyến sai, thiếu yêu cầu sở hữu, không được mở quyền cho câu tiếp. Quy tắc áp dụng cho schema, validator và phục hồi sau khi không có nguồn; không mở rộng tenant/allowlist.

## Trí nhớ trong cuộc trò chuyện

Hiện hành: planner tài khoản `owned-v3` hỗ trợ BENEFITS; template `dialogue-account-v4` trình bày quyền lợi của gói hiện tại. Ngữ cảnh đưa model được giới hạn vào đoạn gần nhất cùng nguồn ACCOUNT/DOCUMENTS và cùng tài liệu trong ngân sách lịch sử; không đưa câu hỏi tài khoản cũ vào sau khi chuyển sang tài liệu. `reference-v6` chọn cả truy vấn và operation theo yêu cầu tiếp nối; không kế thừa thao tác tóm tắt khi chỉ hỏi tên hoặc đổi ngôn ngữ tên. Cache revision `bilingual-document-chat-20261117-v6`. API công khai và dữ liệu lịch sử lưu không đổi.

Sau câu trả lời tài khoản, luôn giữ lịch sử có giới hạn cho planner `owned-v3`; không dùng heuristic từ dẫn chiếu để bỏ lịch sử trước khi hiểu ý. Model phân biệt câu thiếu đối tượng với câu đổi chủ đề. Các lượt typed `dialogue-account-v3` giữ nguồn ACCOUNT qua nhiều câu rút gọn; quyền Company/ticket được xác thực lại mỗi lần đọc. Với legacy, yêu cầu sở hữu rõ vẫn là điều kiện kế thừa. Trình bày hạn luôn phân biệt ngày gói và ngày tư cách hội viên; không suy ngày thiếu từ ngày còn lại.

Đọc lại các cặp hỏi–đáp thuộc đúng actor/hiệp hội/cuộc trò chuyện. Giữ yêu cầu, chủ thể, câu hỏi/lựa chọn đang chờ và nguồn của câu trả lời trước. Chỉ câu hỏi làm rõ của pipeline hiện hành được dùng làm câu hỏi đang chờ; lời tư vấn ngoài phạm vi từ pipeline cũ không được tiếp tục thành nghiệp vụ. Sự kiện, giá hoặc trạng thái cũ do AI nói không trở thành bằng chứng hiện tại.

Lịch sử giới hạn theo chính sách SA, đánh dấu phần bị rút gọn; đặt ngân sách lịch sử bằng 0 thì không gửi nội dung lịch sử. Nhánh xã giao không nhận lại các dữ kiện nghiệp vụ cũ. Khi sửa một câu trả lời lấy từ tài liệu, đọc lại nguồn hiện tại. Đổi hiệp hội không được đọc cuộc trò chuyện của hiệp hội cũ. Không thêm trí nhớ dài hạn về người dùng.

Tham chiếu có nguồn giữ thêm các document ID của citation trong ngân sách lịch sử hiện có. Chỉ dùng lại nếu toàn bộ ID còn trong danh mục hiện hành. Tài liệu cũ bị thu hồi không được thay ngầm bằng tài liệu khác. Yêu cầu tóm tắt nhiều tài liệu chưa chọn rõ sẽ hỏi chọn; không lấy tài liệu mới nhất.

ID và chi phí JSON được dành chỗ trước khi chia ngân sách cho lời trả lời/trích đoạn, tránh làm mất lựa chọn tài liệu khi lịch sử dài. Lựa chọn tóm tắt nhiều nguồn cần khớp tên tài liệu hoặc số thứ tự trả lời câu hỏi chọn do server tạo; một ordinal hợp lệ do model tự đoán chưa đủ để quyết định.

### Chủ thể được giới thiệu trong câu trả lời trước

Bước nối câu hỏi nhận nhãn `topic` có nguồn, không nhận lại các dữ kiện trong câu trả lời cũ. Nhãn là cụm tên chung giữa tiêu đề nguồn và câu trả lời đã kiểm tra hoặc chủ thể truy vấn đã xác minh. Nhãn được lưu tại `_assistant_topic` trong JSON citations sẵn có của tin nhắn; không thêm bảng/cột, không xuất trường này ra API hoặc cache đáp án dùng chung. Câu trả lời mới có thể không nhắc lại tên mà vẫn giữ chủ đề; mã tài liệu đi kèm tiêu đề không bị dùng làm tên tổ chức. Với tin nhắn cũ, chỉ tìm nhãn trong lịch sử có cùng nguồn/tài liệu/phiên bản. Ngân sách lịch sử vẫn áp dụng, đặt 0 thì không đọc nhãn. Phải truy hồi lại tài liệu theo allowlist/trạng thái hiện tại; nhãn chỉ là tham chiếu, không cấp quyền hay chứng minh dữ kiện. Cụm tên đối chiếu theo thứ tự từ, không phân biệt dấu câu/diacritics; không thêm tên mới hay bỏ số để hợp thức hóa một tên khác.

Nếu chủ thể dài có tên trùng rõ với tiêu đề tài liệu hiện hành, ưu tiên các tài liệu khớp tên tốt nhất trong chính allowlist đã được cấp. Không trộn tài liệu khác chỉ vì cùng năm hoặc có nội dung tương tự. Không khớp tiêu đề hoặc chủ thể quá ngắn thì giữ phạm vi tìm kiếm được phép ban đầu. Tiêu đề chỉ giúp chọn phạm vi, không là bằng chứng nội dung. Xếp hạng đoạn tính thêm tiêu đề Điều/Mục cuối cùng để tìm đúng phần dù phần thân không lặp tên điều kiện.

Không thêm bảng hay lượt model để ghi trí nhớ dài hạn. Bước nối câu hỏi chỉ dùng lịch sử sẵn có và chỉ dùng trần đầu ra trong chính sách SA. Tham chiếu được giới hạn trong cùng ngân sách lịch sử SA; ngân sách bằng 0 hoặc không có cặp hỏi–đáp hợp lệ thì không có tham chiếu. Mô hình phân biệt một chủ thể rõ ràng, nhiều chủ thể cần chọn, lời sửa ý và chủ đề mới; không so khớp từ khóa tin nhắn để ép nhánh. Đây không phải bảo đảm suy luận đúng với mọi cách diễn đạt.

## Công cụ tài khoản chỉ đọc

Company xác thực chủ doanh nghiệp qua IAM và kiểm tra company/membership trước khi cấp ticket 120 giây. Ticket ký RS256, audience/type/scope riêng, gắn đúng tenant/actor/company; không phải access token IAM và không nhận các ID từ lời nhắn. AI chỉ giữ ticket trong lần gọi, không đưa vào prompt, cache hoặc fingerprint. Company ID ổn định vẫn gắn vào fingerprint của yêu cầu.

AI gọi `POST /api/internal/assistant/account-context` tại origin cố định `AI_ASSISTANT_ACCOUNT_BASE_URL`, gửi `X-Assistant-Account-Grant`. Chỉ scheme chuyên biệt nhận ticket này; JWT người dùng thông thường không thay thế được. Endpoint không lưu cache HTTP. Dev/Test mặc định localhost:5301; production phải cấu hình origin tin cậy. Không đi theo redirect hoặc nhận URL từ người dùng.

Đọc lại company/membership đang hoạt động, tên và hạn kết thúc phiên bản gói đã thanh toán hiện hành, hạn tư cách hội viên và trạng thái hóa đơn hội phí gần nhất. Billing lookup tối đa một giây và kiểm tra đủ tenant/source/invoice/payer/payee. Không suy ra đã trả tiền từ projection. Lỗi hoặc thiếu dữ liệu giữ là chưa xác minh, không biến thành chưa trả/đã trả. Không trả thông tin liên hệ, link thanh toán hay công cụ ghi dữ liệu.

Hạn gói đang dùng (`package_ends_at`) khác hạn tư cách hội viên (`membership_ends_at`), ví dụ sau gia hạn sớm. Không có gói hiện hành thì không lấy hạn hội viên thay thế. Không cần cột DB mới: Company đọc kỳ gói đã PAID đang có hiệu lực.

AI xác minh binding và độ mới của phản hồi. Trạng thái có kiểu được trình bày trực tiếp bằng tiếng Việt; model không được viết lại thành trạng thái khác. Mỗi câu hỏi mới đọc dữ liệu mới; retry cùng idempotency key lấy đúng kết quả đã lưu. Dữ liệu tài khoản không vào cache dùng chung.

## Bằng chứng và chất lượng đầu ra

Ngôn ngữ sinh đáp án hiện được kiểm tra theo output_language sau các rào bằng chứng. Tên/tiêu đề/trích dẫn có nguồn được tách khỏi văn xuôi để giữ hỗ trợ Việt–Anh; không áp tỷ lệ dấu Việt lên toàn bộ tên tiếng Anh. Payload có response_language riêng, không dùng query Anh bổ sung làm câu hỏi chính. Cache revision mới nhất `bilingual-document-chat-20261117-v9`. Kết quả và giới hạn: [AI-ANSWER-LANGUAGE-VALIDATION-20261117.md](AI-ANSWER-LANGUAGE-VALIDATION-20261117.md).

Truy hồi vẫn giới hạn đúng tenant, allowlist, ACTIVE và hạn dùng. `top_k` là tổng số đoạn cho mọi truy vấn và đoạn liền kề; prompt và citations dùng cùng một tập. Câu trả lời cũ không là bằng chứng. Giới hạn tổng được kiểm tra lại trước tạo prompt. Cache gắn phiên bản bundle, chính sách, phạm vi/phiên bản nguồn và ngày hiện tại theo UTC+7.

Xếp hạng ưu tiên tiêu đề mục và nhãn trường ngắn trong nội dung, giảm ảnh hưởng của cụm dẫn chiếu chung “tài liệu”. Tên dự án phải lấy từ nội dung khi có, không lấy tên file làm đáp án. Tóm tắt toàn tài liệu đọc các chunk gốc theo thứ tự, vẫn giữ topK và ngân sách context của SA. Nếu chưa đưa đủ chunk vào model, server thêm nhãn “Tóm tắt phần tài liệu đã đọc, chưa phải toàn bộ tài liệu” sau kiểm tra bằng chứng và dành sẵn dung lượng cho nhãn. Chưa có tóm tắt phân cấp qua nhiều lượt; tóm tắt mục/so sánh dùng truy hồi liên quan, không bảo đảm phủ hết mục hoặc mọi đối tượng.

Prompt trả lời hiện hành là v9, kế thừa các rào bằng chứng và cách sinh văn bản thuần. Revision cache `bilingual-document-chat-20261117-v6` tách khỏi đáp án từ pipeline cũ và các bản thử trước; không xóa dữ liệu hoặc cache hàng loạt. Mã có dấu gạch dưới và chữ số phải khớp nguyên token trong bằng chứng/lời nhắn, không ghép các con số từ những tên khác nhau.

Luồng tài liệu hiệp hội cho phép tiếng Việt và tiếng Anh; không áp tỷ lệ từ có dấu tiếng Việt lên tên/đoạn tiếng Anh. Server đưa chỉ dẫn ngôn ngữ theo câu hỏi/yêu cầu trả lời hoặc dịch; mặc định tiếng Việt khi không rõ. Tên riêng và trích đoạn giữ nguyên nguồn, bản dịch được phân biệt với nguyên văn. Các validator dùng bởi tính năng khác/caller cũ vẫn giữ hành vi cũ. Script khác, HTML, marker nội bộ, độ dài, số liệu và ngày tháng vẫn được kiểm tra.

Planner tạo truy vấn gốc kèm truy vấn tiếng Anh tương đương cho câu hỏi Việt, giới hạn hai truy vấn và một topK chung. Không đổi embedding/model hoặc lập lại chỉ mục. Nếu planner thất bại hợp đồng, dùng truy vấn literal có giới hạn từ yêu cầu thật trong allowlist, không yêu cầu người dùng tự cung cấp đáp án và không tự mở công cụ tài khoản. Khi nối tham chiếu hoặc gặp lời dẫn chiếu tiếp nối, giữ thêm câu hỏi người dùng trước đó trong hai truy vấn để tránh mất trường cần tìm vì tên file.

Bước sinh đáp án nhận tối đa ba yêu cầu người dùng trước đó từ ngân sách lịch sử để giải quyết lời nhắc/câu tiếp nối. Không dùng lời AI cũ làm dữ kiện. Nhánh tài liệu chỉ đọc/ghi cache chung khi chưa có lịch sử; câu rút gọn đổi ngôn ngữ có thể không có từ dẫn chiếu nhưng vẫn phụ thuộc lượt trước. Truy hồi và citation luôn được đối chiếu lại theo quyền hiện tại.

Ngân sách đầu ra nhánh tài liệu dựa trên operation và trần SA: giải thích/so sánh/tóm tắt dùng ngân sách tóm tắt; câu hỏi dữ kiện không tự giảm một nửa chỉ vì ngắn. Khi cắt câu trả lời đã chạm giới hạn token, bỏ mục đánh số chưa có nội dung, vẫn giữ nguyên số ở cuối câu hoàn chỉnh.

Nhánh tài liệu kiểm tra số, ngày, vai trò bắt đầu/kết thúc và ngôn ngữ. Ngày viết tắt chỉ được bổ sung năm khi nguồn có đúng một năm tương ứng, rồi vẫn phải qua kiểm tra vai trò ngày. Nhánh xã giao không được tự thêm số liệu nghiệp vụ và không hỏi mở lại sau lời kết thúc. Tư vấn nghiệp vụ chỉ từ nguồn hiện hành; không có nhánh tư vấn chung hoặc soạn bản mẫu ngoài phạm vi. Không tự nhận đã thực hiện thao tác hoặc công bố quy định chính thức.

Một lượt hội thoại được sửa đầu ra tối đa một lần, dùng cùng model/evidence/schema và chỉ dẫn sửa tin cậy; không gửi lại raw output bị loại. Không sửa bằng cách bỏ kiểm tra, tăng quyền hoặc tự nhận đáp án đúng. Quota/auth/transport/truncation không được đổi thành đáp án thành công.

Câu trả lời từ tài liệu được sinh dạng văn bản thuần như prompt v5 yêu cầu, không ép lưới JSON: với lưới JSON, model 3B đôi khi chuyển sang mã \uXXXX và viết sai dấu tiếng Việt. Bộ kiểm tra vẫn nhận `{"text"}` nếu model tự trả. Số/ngày người dùng tự nêu trong câu hỏi ("50 tuổi", "ngày 25/02/2027") được phép nhắc lại; mọi số khác vẫn phải có trong bằng chứng.

Chốt công cụ tài khoản tiếp tục yêu cầu quyền sở hữu; đọc danh mục gói chỉ khi lời nhắn nói về gói/hạng/phí/giá/quyền lợi. Nhánh tài liệu không có cổng từ khóa chủ đề. Khi chủ thể model chọn không có nguồn, câu hỏi rõ ràng có thể được tìm bằng chính lời người dùng. Không có nguồn khác với ngoài phạm vi hoặc lỗi phụ thuộc; lỗi không được biến thành đáp án thành công.

Văn bản chỉ tới client sau kiểm tra và lưu thành công; trạng thái FE giữ **Đang trả lời**. Các trường JSON nội bộ và ticket không xuất hiện trên giao diện.

## Lượt, cache và replay

Câu tiếp nối tài liệu có một lượt phân loại lời nhắn, một lượt nối truy vấn và một lượt sinh đáp án có kiểm tra. Câu đầu tiên dùng phân loại thông thường. Xã giao dừng sau phân loại, không lưu vào cache chung. Công cụ tài khoản trình bày dữ liệu có kiểu, không gọi model sinh lại. Repair chỉ tối đa một lần cho cả lượt; không cam kết mọi câu đều rẻ hoặc nhanh hơn.

Mọi lời gọi model qua ExecutionService và cổng tải chung. Trần đầu ra nội bộ lấy từ revision SA; không theo dõi usage provider. Một câu hỏi chỉ dùng một lượt Company, trả lượt khi lỗi/hủy/không có bằng chứng. Chỉ AI giải thích mới tính lượt phân tích; Tính điểm không tính.

Cache công khai hợp lệ có thể không cần gọi model. Chỉ dùng cho câu độc lập trong cùng phạm vi nguồn; lịch sử cá nhân và tài khoản không chia sẻ. Cache không phải trí nhớ cá nhân hoặc bảo đảm sự thật.

Cache dùng chung cho cả hiệp hội, không riêng một người: câu trả lời từ tài liệu của hội viên hỏi trước được trả ngay cho hội viên hỏi sau. Câu hỏi được coi là một khi chỉ khác cách trình bày (`canonical_question`): hoa/thường, khoảng trắng, dấu câu giữa các chữ, lời gọi/xin phép ở đầu ("ad ơi", "cho em hỏi", "mình muốn biết là") và tiểu từ ở cuối ("ạ", "nhé", "vậy", "thế", "hả"). Con số (dấu phân cách trong "1.500.000", "1,5" giữ nguyên), ngày, tên riêng và phủ định không bị bỏ. Câu viết lại bằng từ khác, sai chính tả không gộp: model vẫn trả lời được nhưng mỗi cách viết gọi model một lần.

Câu không dấu: khi lưu câu trả lời cho câu có dấu, hệ thống lưu thêm một bản theo dạng bỏ dấu (`folded_question`), nên "phi hoi vien bao nhieu" dùng được câu trả lời của "Phí hội viên bao nhiêu?". Hai câu có dấu không bao giờ so bằng dạng bỏ dấu ("bán"/"bạn" vẫn khác). Nếu hai câu có dấu khác nhau cùng ra một dạng bỏ dấu, bản đó thành dấu hiệu nhập nhằng và không được dùng; bản không dấu cũng không ghi đè câu trả lời mà chính câu không dấu đã nhận.

Câu độc lập ở lượt đầu có thể dùng cache. Với nhánh hội thoại tài liệu hiện hành, các lượt có lịch sử đi qua hiểu ngữ cảnh và không dùng cache chung, kể cả khi heuristic nhận là câu độc lập.

Câu cộc lốc hỏi thông tin liên hệ của hiệp hội ("hotline?", "địa chỉ?", "email", "giờ làm việc", tối đa 6 từ, không xưng "tôi/mình", chưa có chủ đề tài liệu trước đó) luôn được tìm trong tài liệu kèm cụm đồng nghĩa ("đường dây nóng", "trụ sở văn phòng"), không bị xếp vào xã giao/ngoài phạm vi. Câu đủ rõ (từ 4 từ) bị phân loại nhầm thành đọc tài khoản khi người hỏi không nhắc tới tài khoản của mình (thường gặp với câu không dấu) được tìm trong tài liệu bằng chính lời nhắn.

Truy vấn tìm kiếm do bước phân loại tạo ra chỉ bị chặn khi có chữ hệ khác hoặc marker nội bộ (`SearchQueryValidator`); không bắt buộc có dấu tiếng Việt, vì truy vấn không hiển thị cho người dùng. Luồng tài liệu v9 chấp nhận văn xuôi Việt–Anh; lời trình bày công cụ tài khoản có kiểu hiện vẫn theo template tiếng Việt.

Đo ngày 30/10/2026 với qwen2.5:3b trên 16 câu (4 câu hỏi × chuẩn/không dấu/sai chính tả/cộc lốc): trước khi sửa 13/16 đúng (không dấu 3/4, cộc lốc 2/4; truy vấn không dấu và "hotline" bị loại vì không giống văn xuôi tiếng Việt), sau khi sửa 16/16.

Replay hoàn tất lấy lại cặp tin nhắn và tổng usage, không gọi lại công cụ/model. Ticket mới không đổi định danh yêu cầu. Có tương thích replay lượt tài liệu cũ chưa có scope tài khoản; một lượt mới có scope không được replay dưới company khác. Bước đã trả phí nhưng bị ngắt không tự chạy lại; yêu cầu mới cần khóa mới. Không có bằng chứng được lưu thành kết quả bền vững, không tạo execution giả.

## Giới hạn

Kiểm tra số/ngày/ngôn ngữ không chứng minh mọi câu văn đều suy ra đúng. Model vẫn có thể diễn đạt vụng, thiếu ý, hiểu sai hoặc trộn từ nước ngoài viết bằng ký tự Latin. Không bảo đảm độ chính xác tuyệt đối. Bộ hồi quy nhỏ được dùng điều chỉnh prompt chỉ chứng minh các tình huống đã thử; cần tập đánh giá độc lập để kết luận rộng hơn. Không có công cụ tự thay đổi gói, thu tiền, đăng ký hay thay đổi dữ liệu người dùng.


### Câu hỏi tổng quan — 21/10/2026

Hỏi danh sách chương trình, hoạt động hoặc tài liệu của hiệp hội đang chọn không yêu cầu người dùng biết tên riêng trước khi tìm. Chủ đề chung trong lời nhắn là subject hợp lệ. Câu hỏi tên hiệp hội dùng nhánh IDENTITY. Kiểm tra nguồn gốc cụm chủ thể chấp nhận tiếng Việt không dấu nhưng vẫn giữ thứ tự từ và kiểm tra số; không biến tên ví dụ hoặc tên bịa thành chủ thể hợp lệ.

### Kiểm tra mốc đóng đăng ký

“Đóng lúc” là mốc kết thúc như “đóng đăng ký”, không kế thừa nhãn bắt đầu từ từ “từ” ở đầu câu. Kiểm thử vẫn từ chối đảo ngày/giờ mở và đóng; không bỏ bộ kiểm tra thời gian để cho model trả lời sai.
