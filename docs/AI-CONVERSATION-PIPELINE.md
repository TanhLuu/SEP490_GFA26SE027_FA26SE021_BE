# Hội thoại trợ lý hiệp hội

Áp dụng khi Company gửi loại nguồn tài liệu hiệp hội và danh sách tài liệu được phép đọc, kể cả danh sách rỗng. API công khai Web/Mobile giữ nguyên, chỉ nhận văn bản trả lời. Các caller tổng quát khác giữ hợp đồng tương thích cũ. Không đổi model, không thêm bảng hay migration.

## Hiểu ý và chọn công cụ

Sau kiểm tra quyền sở hữu cuộc trò chuyện, entitlement, thời hạn và idempotency, hệ thống dựng trạng thái hội thoại có giới hạn và nguồn gốc. Model hiểu ý để chọn công cụ bằng JSON có kiểu:

| Phương án | Xử lý |
|---|---|
| ANSWER_DIRECTLY | Chào hỏi, cảm ơn, kết thúc, giới thiệu phạm vi hoặc xác nhận hiệp hội đang chọn. Không tìm tài liệu. |
| OUT_OF_SCOPE | Giải thích giới hạn với kiến thức chung, tạo/quản trị hiệp hội hoặc nội dung không thuộc phạm vi. Không sinh tư vấn chung. |
| SEARCH_ASSOCIATION_DOCUMENTS | Làm rõ tối đa hai truy vấn, đọc lại tài liệu hiện hành rồi trả lời có kiểm chứng. |
| READ_MY_ACCOUNT | Chọn trường FEE/PACKAGE/PACKAGE_EXPIRY/EXPIRY/OVERVIEW, đọc dữ liệu của chính doanh nghiệp đã được cấp quyền. |
| ASK_CLARIFICATION | Hỏi làm rõ khi chưa xác định được chủ thể hoặc yêu cầu. |

Không dùng từ điển câu hỏi → đáp án để định tuyến. Ngoại lệ duy nhất là lời xã giao trọn câu (chào, cảm ơn/đồng ý, tạm biệt, kể cả cách viết thân mật như "lô", "hê lô", "oke", "bai"): `assistant_social.py` nhận diện trước khi gọi model khi trợ lý không đang chờ người dùng trả lời câu hỏi của nó, vì model 2–4B hay hiểu nhầm các dạng này thành ngoài phạm vi. Câu có thêm nội dung ("chào, phí bao nhiêu?") vẫn qua model. Ví dụ prompt chỉ minh họa hợp đồng. Rào công cụ cá nhân dựa trên nguồn gốc chủ đề và tín hiệu sở hữu trong lời nhắn; quyền đọc thật vẫn do ticket Company xác thực. Số và chủ thể của truy vấn phải đến từ lời nhắn hoặc tham chiếu có nguồn. Tên trong ví dụ không được trở thành tên thật.

Kế hoạch v10/v11 dùng ngữ cảnh có giới hạn, không còn ngưỡng bốn từ để quyết định có giữ chủ đề hay không. Khi có chủ đề tài liệu, phân loại lời nhắn hiện tại trước để lời chào/cảm ơn không bị biến thành truy vấn cũ. Các yêu cầu còn lại được `reference-v2` nối với chủ thể có nguồn, dùng khóa `:context`; null giữ phương án phân loại hiện tại. Không bắt model sinh thêm trường chủ thể phụ; server đối chiếu tên trong truy vấn với nguồn. Lời nhắn có tín hiệu sở hữu cá nhân được phân loại từ câu hiện tại, tránh kéo tên chương trình cũ vào trường dữ liệu riêng. Cả hai lượt đều đối soát usage/replay, temperature hiểu ý bằng 0.

Sau khi giải quyết chủ thể, bước sinh đáp án nhận câu hỏi đã làm rõ và lời nhắn hiện tại, không gửi lại toàn bộ trạng thái hội thoại. Sau khi model phân loại xã giao/phạm vi, server trình bày thông báo ngắn, không gọi model sinh thêm hoặc lôi dữ kiện cũ vào lời chào. Tên hiệp hội lấy từ tiêu đề projection ASSOCIATION_PROFILE đúng tenant, đang bật, chưa hết hạn do Platform quản lý; không đoán từ tài liệu hay lịch sử. Khi thiếu projection chỉ xác nhận hiệp hội đang chọn trên màn hình.

Nếu tìm tài liệu không có kết quả và có công cụ tài khoản hợp lệ, chỉ cân nhắc công cụ riêng khi có tín hiệu sở hữu hiện tại hoặc chủ đề tài khoản đã được xác nhận bằng yêu cầu sở hữu trước đó. Câu hỏi làm rõ/xã giao không xóa chủ đề nghiệp vụ. Lượt tài khoản cũ bị định tuyến sai, thiếu yêu cầu sở hữu, không được mở quyền cho câu tiếp. Quy tắc áp dụng cho schema, validator và phục hồi sau khi không có nguồn; không mở rộng tenant/allowlist.

## Trí nhớ trong cuộc trò chuyện

Đọc lại các cặp hỏi–đáp thuộc đúng actor/hiệp hội/cuộc trò chuyện. Giữ yêu cầu, chủ thể, câu hỏi/lựa chọn đang chờ và nguồn của câu trả lời trước. Chỉ câu hỏi làm rõ của pipeline hiện hành được dùng làm câu hỏi đang chờ; lời tư vấn ngoài phạm vi từ pipeline cũ không được tiếp tục thành nghiệp vụ. Sự kiện, giá hoặc trạng thái cũ do AI nói không trở thành bằng chứng hiện tại.

Lịch sử giới hạn theo chính sách SA, đánh dấu phần bị rút gọn; đặt ngân sách lịch sử bằng 0 thì không gửi nội dung lịch sử. Nhánh xã giao không nhận lại các dữ kiện nghiệp vụ cũ. Khi sửa một câu trả lời lấy từ tài liệu, đọc lại nguồn hiện tại. Đổi hiệp hội không được đọc cuộc trò chuyện của hiệp hội cũ. Không thêm trí nhớ dài hạn về người dùng.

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

Truy hồi vẫn giới hạn đúng tenant, allowlist, ACTIVE và hạn dùng. `top_k` là tổng số đoạn cho mọi truy vấn và đoạn liền kề; prompt và citations dùng cùng một tập. Câu trả lời cũ không là bằng chứng. Giới hạn tổng được kiểm tra lại trước tạo prompt. Cache gắn phiên bản bundle, chính sách, phạm vi/phiên bản nguồn và ngày hiện tại theo UTC+7.

Nhánh tài liệu kiểm tra số, ngày, vai trò bắt đầu/kết thúc và ngôn ngữ. Ngày viết tắt chỉ được bổ sung năm khi nguồn có đúng một năm tương ứng, rồi vẫn phải qua kiểm tra vai trò ngày. Nhánh xã giao không được tự thêm số liệu nghiệp vụ và không hỏi mở lại sau lời kết thúc. Tư vấn nghiệp vụ chỉ từ nguồn hiện hành; không có nhánh tư vấn chung hoặc soạn bản mẫu ngoài phạm vi. Không tự nhận đã thực hiện thao tác hoặc công bố quy định chính thức.

Một lượt hội thoại được sửa đầu ra tối đa một lần, dùng cùng model/evidence/schema và chỉ dẫn sửa tin cậy; không gửi lại raw output bị loại. Không sửa bằng cách bỏ kiểm tra, tăng quyền hoặc tự nhận đáp án đúng. Quota/auth/transport/truncation không được đổi thành đáp án thành công.

Câu trả lời từ tài liệu được sinh dạng văn bản thuần như prompt v5 yêu cầu, không ép lưới JSON: với lưới JSON, model 3B đôi khi chuyển sang mã \uXXXX và viết sai dấu tiếng Việt. Bộ kiểm tra vẫn nhận `{"text"}` nếu model tự trả. Số/ngày người dùng tự nêu trong câu hỏi ("50 tuổi", "ngày 25/02/2027") được phép nhắc lại; mọi số khác vẫn phải có trong bằng chứng.

Chốt chặn định tuyến (như chốt đại từ sở hữu của công cụ tài khoản): đọc danh mục gói chỉ khi lời nhắn nói về gói/hạng/phí/giá/quyền lợi; lời nhắn nói về hoạt động hiệp hội (hội viên, hội phí, chương trình, sự kiện, văn phòng, quy chế…) không bị xếp ngoài phạm vi. Khi bị chặn, hoặc khi chủ thể model chọn không có nguồn, câu hỏi rõ ràng (từ 4 từ) được tìm bằng chính lời người dùng thay vì bắt hỏi lại.

Văn bản chỉ tới client sau kiểm tra và lưu thành công; trạng thái FE giữ **Đang trả lời**. Các trường JSON nội bộ và ticket không xuất hiện trên giao diện.

## Lượt, cache và replay

Câu tiếp nối tài liệu có một lượt phân loại lời nhắn, một lượt nối truy vấn và một lượt sinh đáp án có kiểm tra. Câu đầu tiên dùng phân loại thông thường. Xã giao dừng sau phân loại, không lưu vào cache chung. Công cụ tài khoản trình bày dữ liệu có kiểu, không gọi model sinh lại. Repair chỉ tối đa một lần cho cả lượt; không cam kết mọi câu đều rẻ hoặc nhanh hơn.

Mọi lời gọi model qua ExecutionService và cổng tải chung. Trần đầu ra nội bộ lấy từ revision SA; không theo dõi usage provider. Một câu hỏi chỉ dùng một lượt Company, trả lượt khi lỗi/hủy/không có bằng chứng. Chỉ AI giải thích mới tính lượt phân tích; Tính điểm không tính.

Cache công khai hợp lệ có thể không cần gọi model. Chỉ dùng cho câu độc lập trong cùng phạm vi nguồn; lịch sử cá nhân và tài khoản không chia sẻ. Cache không phải trí nhớ cá nhân hoặc bảo đảm sự thật.

Cache dùng chung cho cả hiệp hội, không riêng một người: câu trả lời từ tài liệu của hội viên hỏi trước được trả ngay cho hội viên hỏi sau. Câu hỏi được coi là một khi chỉ khác cách trình bày (`canonical_question`): hoa/thường, khoảng trắng, dấu câu giữa các chữ, lời gọi/xin phép ở đầu ("ad ơi", "cho em hỏi", "mình muốn biết là") và tiểu từ ở cuối ("ạ", "nhé", "vậy", "thế", "hả"). Con số (dấu phân cách trong "1.500.000", "1,5" giữ nguyên), ngày, tên riêng và phủ định không bị bỏ. Câu viết lại bằng từ khác, sai chính tả không gộp: model vẫn trả lời được nhưng mỗi cách viết gọi model một lần.

Câu không dấu: khi lưu câu trả lời cho câu có dấu, hệ thống lưu thêm một bản theo dạng bỏ dấu (`folded_question`), nên "phi hoi vien bao nhieu" dùng được câu trả lời của "Phí hội viên bao nhiêu?". Hai câu có dấu không bao giờ so bằng dạng bỏ dấu ("bán"/"bạn" vẫn khác). Nếu hai câu có dấu khác nhau cùng ra một dạng bỏ dấu, bản đó thành dấu hiệu nhập nhằng và không được dùng; bản không dấu cũng không ghi đè câu trả lời mà chính câu không dấu đã nhận.

Câu độc lập được dùng cache ở mọi lượt của cuộc trò chuyện, không chỉ lượt đầu, trừ khi tin trước của trợ lý là một câu hỏi lại (tin nhắn khi đó có thể là câu trả lời chỉ có nghĩa trong cuộc trò chuyện này).

Câu cộc lốc hỏi thông tin liên hệ của hiệp hội ("hotline?", "địa chỉ?", "email", "giờ làm việc", tối đa 6 từ, không xưng "tôi/mình", chưa có chủ đề tài liệu trước đó) luôn được tìm trong tài liệu kèm cụm đồng nghĩa ("đường dây nóng", "trụ sở văn phòng"), không bị xếp vào xã giao/ngoài phạm vi. Câu đủ rõ (từ 4 từ) bị phân loại nhầm thành đọc tài khoản khi người hỏi không nhắc tới tài khoản của mình (thường gặp với câu không dấu) được tìm trong tài liệu bằng chính lời nhắn.

Truy vấn tìm kiếm do bước phân loại tạo ra chỉ bị chặn khi có chữ hệ khác hoặc marker nội bộ (`SearchQueryValidator`); không bắt buộc có dấu tiếng Việt, vì truy vấn không hiển thị cho người dùng. Câu trả lời vẫn phải là văn xuôi tiếng Việt.

Đo ngày 30/10/2026 với qwen2.5:3b trên 16 câu (4 câu hỏi × chuẩn/không dấu/sai chính tả/cộc lốc): trước khi sửa 13/16 đúng (không dấu 3/4, cộc lốc 2/4; truy vấn không dấu và "hotline" bị loại vì không giống văn xuôi tiếng Việt), sau khi sửa 16/16.

Replay hoàn tất lấy lại cặp tin nhắn và tổng usage, không gọi lại công cụ/model. Ticket mới không đổi định danh yêu cầu. Có tương thích replay lượt tài liệu cũ chưa có scope tài khoản; một lượt mới có scope không được replay dưới company khác. Bước đã trả phí nhưng bị ngắt không tự chạy lại; yêu cầu mới cần khóa mới. Không có bằng chứng được lưu thành kết quả bền vững, không tạo execution giả.

## Giới hạn

Kiểm tra số/ngày/ngôn ngữ không chứng minh mọi câu văn đều suy ra đúng. Model vẫn có thể diễn đạt vụng, thiếu ý, hiểu sai hoặc trộn từ nước ngoài viết bằng ký tự Latin. Không bảo đảm độ chính xác tuyệt đối. Bộ hồi quy nhỏ được dùng điều chỉnh prompt chỉ chứng minh các tình huống đã thử; cần tập đánh giá độc lập để kết luận rộng hơn. Không có công cụ tự thay đổi gói, thu tiền, đăng ký hay thay đổi dữ liệu người dùng.


### Câu hỏi tổng quan — 21/10/2026

Hỏi danh sách chương trình, hoạt động hoặc tài liệu của hiệp hội đang chọn không yêu cầu người dùng biết tên riêng trước khi tìm. Chủ đề chung trong lời nhắn là subject hợp lệ. Câu hỏi tên hiệp hội dùng nhánh IDENTITY. Kiểm tra nguồn gốc cụm chủ thể chấp nhận tiếng Việt không dấu nhưng vẫn giữ thứ tự từ và kiểm tra số; không biến tên ví dụ hoặc tên bịa thành chủ thể hợp lệ.

### Kiểm tra mốc đóng đăng ký

“Đóng lúc” là mốc kết thúc như “đóng đăng ký”, không kế thừa nhãn bắt đầu từ từ “từ” ở đầu câu. Kiểm thử vẫn từ chối đảo ngày/giờ mở và đóng; không bỏ bộ kiểm tra thời gian để cho model trả lời sai.
