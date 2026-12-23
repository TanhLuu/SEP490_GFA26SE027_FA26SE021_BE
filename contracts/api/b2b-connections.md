# Kết nối và tin nhắn B2B

## Kết nối và lịch hẹn

- Chi tiết kết nối trả `retryAt` nếu cần chờ trước khi mời lại. Danh sách và chi tiết trả `upcomingMeetingCount` để cảnh báo trước khi chặn hoặc kết thúc kết nối. Khi lưu, hệ thống hủy các lịch PROPOSED và CONFIRMED chưa bắt đầu, ghi lịch sử và đưa thông báo vào outbox trong cùng giao dịch.
- Mobile gửi `tenantId` thuộc các hiệp hội của kết nối và `clientRequestId` dạng UUID khi tạo lịch. Gửi lại cùng nội dung và cùng mã trong một tài khoản trả về lịch cũ. Dùng lại mã với nội dung khác trả 409 `MEETING_REQUEST_CONFLICT`. Bản cũ thiếu mã vẫn tạo được nhưng không có bảo đảm chống trùng.
- Danh sách hỗ trợ `view=pending` (chờ người xem xác nhận), `upcoming` (các lịch khác sắp tới hoặc đang diễn ra), `history` (lịch cũ, mới nhất trước) và `overlap` (lịch đã xác nhận giao với khoảng từ `from` đến trước `to`). Mobile chỉ cảnh báo trùng giờ. Hai lịch nối tiếp nhau được phép.
- Đồng ý cần `expectedVersion` và kết nối đang hoạt động. Từ chối dùng thao tác hủy. Hủy và đổi giờ chỉ trước giờ bắt đầu. Chỉ người tham gia mới được ghi nhận hoàn thành từ giờ kết thúc của lịch đã xác nhận, kể cả khi sau đó kết nối kết thúc.

## Đổi thời gian lịch hẹn từ cả hai phía

- Chủ doanh nghiệp là người tham gia lịch hẹn của một trong hai bên đều được đổi thời gian khi lịch còn PROPOSED hoặc CONFIRMED. Người ngoài cuộc, AA và SA không được dùng thao tác Business này.
- API giữ nguyên `POST /api/companies/{companyId}/b2b/meetings/{meetingId}/reschedule` với `{expectedVersion, startsAt, endsAt}`. Giờ mới phải khác lịch cũ, ở tương lai và bắt đầu trước kết thúc. Hai bên phải còn kết nối. Version cũ trả 409, không ghi đè đề xuất mới hơn.
- Sau đổi giờ, lịch trở về PROPOSED; xóa đồng ý/từ chối của đề xuất trước. Người vừa đổi giờ được ghi ACCEPTED tại thời điểm đổi, các đại diện còn lại về PENDING với respondedAt=null. Điều này áp dụng cả khi người đổi là bên được mời ban đầu.
- Bên đối tác phải xác nhận giờ mới. Lịch chỉ trở lại CONFIRMED khi có đại diện đồng ý của cả hai doanh nghiệp. Nếu bên kia đổi giờ tiếp, sự đồng ý lại được tính theo đề xuất mới nhất; người tạo gốc cũng phải xác nhận nếu giờ do đối tác đổi.
- CreatedByAccountId không bị đổi. Quyền thêm người tham gia hiện có vẫn thuộc người tạo; quyền đổi giờ được kiểm tra riêng theo tài khoản tham gia và doanh nghiệp IAM xác nhận.
- Thời gian cũ/mới, tài khoản đổi, history RESCHEDULED và outbox cập nhật lịch hẹn được lưu cùng transaction. Không tạo lịch mới hoặc tính thêm lượt tạo lịch cho thao tác đổi giờ.
- Cập nhật Mobile và B2B Networking cùng đợt. Migration MeetingRequestIdentity thêm mã yêu cầu và dấu kiểm nội dung cho thao tác tạo lịch.

## Giao diện

Business dùng mục Kết nối với ba tab **Tin nhắn – Danh bạ – Lời mời**. Tin nhắn là tab mặc định; các hàng mở thẳng cuộc trò chuyện. Danh bạ chỉ gồm quan hệ CONNECTED. Lời mời có hai nhóm nhận/gửi; huy hiệu chỉ đếm lời mời nhận.

Mobile gộp Tin nhắn và Danh bạ thành **Đối tác**: người vừa nhắn đứng đầu, hàng có tin chưa đọc ghi "n tin nhắn mới". Biểu tượng Kết nối ở trang Thị trường đếm số đối tác có tin chưa đọc cộng số lời mời nhận; biểu tượng Lịch hẹn đếm lịch chờ bạn xác nhận.

Không có trang Lịch sử kết nối hoặc khối Lịch sử trạng thái trong chi tiết. Link lịch sử cũ của Mobile chuyển về hộp tin nhắn; Web `view=history` cũng mở hộp tin nhắn. Các mốc chuyển trạng thái vẫn được giữ nội bộ để thực thi nghiệp vụ.

## API

- `GET /api/companies/{companyId}/b2b/connections`: page, pageSize, status, direction (INCOMING/OUTGOING), keyword (tối đa 200 ký tự), tenantId (UUID tùy chọn), messaging (boolean, mặc định false).
- `messaging=true` không kết hợp status/direction. Bộ lọc này trả quan hệ CONNECTED, BLOCKED hoặc quan hệ đã có Conversation, kể cả Conversation đã đóng. Các cuộc trò chuyện được sắp xếp theo thời điểm tin nhắn còn lưu mới nhất; nếu chưa có tin thì dùng thời điểm kết nối/gửi lời mời. Danh sách `status=CONNECTED` dùng cùng thứ tự này; các danh sách còn lại xếp theo thời điểm gửi lời mời.
- keyword không phân biệt hoa thường và dấu tiếng Việt ("gao" tìm được "Gạo"); tìm bài đăng và danh bạ hội viên cũng vậy.
- Lọc quyền sở hữu, từ khóa/ngành nghề, hiệp hội và chế độ danh sách trước khi đếm/phân trang.
- ConnectionView gồm partnerIndustries, tenantIds, requestMessage, lastMessageAt (nullable), unreadCount và sourcePostTitle. lastMessageAt là thời điểm tin nhắn mới nhất, không phải mốc chặn/bỏ chặn. Không trả nội dung tin nhắn qua API danh bạ; nội dung tiếp tục đi qua API hội thoại có kiểm tra quyền riêng.
- unreadCount là số tin của đối tác mà tài khoản đang đăng nhập chưa đọc, chỉ tính trong danh sách và chỉ với quan hệ CONNECTED. Tin cũ hơn tin đã đọc gần nhất, hoặc đã xóa khỏi phía mình, không được đếm.
- sourcePostTitle là tiêu đề bài đăng mà lời mời đang chờ xuất phát từ đó; chỉ có khi người xem là chủ bài hoặc bài còn hiển thị. Không có thì trường này vắng mặt.
- API công khai `/connections/{id}/history` và bộ lọc `history` đã được gỡ cùng query/handler/DTO/repository đọc phục vụ giao diện cũ. Không xóa bảng ConnectionHistory.
- Danh sách/chi tiết doanh nghiệp có connection nullable `{connectionId,status,isIncoming}`; không cung cấp quan hệ của bên thứ ba. Danh sách tìm doanh nghiệp loại chính mình trước phân trang.

## Khi chặn

- DB vẫn lưu BLOCKED và BlockedByCompanyId để thực thi. UNAVAILABLE chỉ là trạng thái đọc, không phải enum lưu trong DB.
- Bên chặn thấy **Bạn đã chặn** và nút **Bỏ chặn** ngay trong Tin nhắn. Bên kia chỉ nhận UNAVAILABLE, không có blockedByCompanyId, closedAt=null; hiển thị **Hiện không thể gửi tin nhắn cho doanh nghiệp này.** Không có nút bỏ chặn cho bên này.
- Tin nhắn cũ được giữ; hai bên không gửi được tin mới. Backend kiểm tra lại trạng thái khi gửi, kể cả giao diện đang mở từ trước khi chặn.
- Các thao tác quan hệ trực tiếp từ phía bị chặn nhận `409 CONNECTION_UNAVAILABLE`; không tiết lộ quyền của người chặn.
- Bên chặn bỏ chặn bằng expectedVersion hiện tại: chuyển kết nối sang CLOSED, giữ Conversation đóng và toàn bộ tin nhắn cũ. Muốn nhắn lại cần gửi và chấp nhận lời mời mới theo điều kiện hội viên/quyền gói và thời gian chờ hiện có. Không tự khôi phục CONNECTED hoặc PENDING.
- Ngoại lệ thời gian chờ: tài khoản đại diện đã thực hiện lần bỏ chặn dẫn tới trạng thái CLOSED hiện tại được gửi lời mời mới ngay. Backend xác nhận qua lịch sử riêng và danh tính IAM; không nhận cờ bỏ qua thời gian chờ từ client. Phía còn lại vẫn chờ theo Networking:RetryCooldownSeconds (mặc định 86400 giây). Sau khi rút/từ chối lời mời hoặc kết thúc một kết nối sau này, ngoại lệ cũ không còn áp dụng. Gửi lại vẫn tiêu thụ quyền lợi/hạn mức như bình thường; chat chỉ mở lại khi lời mời mới được chấp nhận.
- Các chuyển tiếp có FromStatus hoặc ToStatus=BLOCKED không đi ra lịch sử tương tác hay luồng bằng chứng báo cáo mới. Bằng chứng Connection_BLOCKED cũ trong Insights được giữ nội bộ, nhưng loại khỏi trang nhật ký và CSV trước đếm/phân trang.
- Thông báo trong app ghi tên doanh nghiệp và việc đã xảy ra (mời, chấp nhận, từ chối, thu hồi, kết thúc kết nối, tin nhắn mới, lịch hẹn kèm giờ Việt Nam, lời giới thiệu). Không chứa nội dung tin nhắn, tiêu đề hoặc đường dẫn cuộc họp; khi kết nối kết thúc không ghi bên nào kết thúc.
- Chặn/bỏ chặn không gửi inbox/email/FCM. Dispatcher vẫn tiêu thụ fact nội bộ và nhận diện sự kiện ConnectionClosed từ bỏ chặn ở phiên bản cũ để không gửi nhầm.

## Quyền

Danh sách và chi tiết quan hệ là dữ liệu riêng của doanh nghiệp được IAM xác nhận; vẫn yêu cầu đúng owner và doanh nghiệp hoạt động. Bộ lọc hiệp hội không cấp thêm quyền. Đọc nội dung chat, gửi tin, chặn/bỏ chặn, tìm đối tác mới và lịch hẹn giữ các kiểm tra hội viên/quyền gói hiện có. Hai doanh nghiệp khác và AA/SA không được xem nội dung cuộc trò chuyện qua API Business.

Bỏ chặn không vượt qua tình trạng doanh nghiệp bị đình chỉ, gói/hội viên hết hiệu lực hay hiệp hội không hoạt động. Nếu đang mở chat, Web/Mobile cập nhật lại trạng thái; khi gửi thất bại vẫn giữ bản nháp và đọc lại trạng thái Backend.

Không thêm/xóa bảng hoặc cột, không có migration trong đợt thay đổi này. Không thể ngăn đối tác suy đoán từ việc không nhắn được; hệ thống không trực tiếp công bố ai chặn hay mốc thao tác riêng tư.

## Thao tác trực tiếp trong chat và tương thích dữ liệu cũ

- Màn hình chat có Bỏ chặn; sau bỏ chặn hiện Gửi lại lời mời. Khi PENDING, người nhận có Chấp nhận/Bỏ qua, người gửi có Rút lời mời. Không cần chuyển sang tab Tổng quan. Chưa chấp nhận thì khung gửi tin vẫn đóng.
- Backend chấp nhận sai lệch thời gian giữa ClosedAt và lịch sử CLOSED trong dữ liệu cũ, nhưng không miễn chờ cho một lần kết thúc thông thường sau đó.
- Bản code đã nghỉ từng ghi BLOCKED → CONNECTED khi bỏ chặn. Nếu ngay sau đó chuyển CONNECTED → CLOSED, không có tin nhắn/lịch hẹn mới trong khoảng giữa, bên đã thực hiện lần bỏ chặn cũ vẫn được gửi lời mời ngay. Phía khác không được hưởng ngoại lệ, kể cả đã bấm kết thúc kết nối.
- Nếu có tương tác mới sau lần khôi phục cũ hoặc một lần chấp nhận lời mời mới, áp dụng thời gian chờ như kết thúc kết nối thông thường. Không thay đổi hoặc xóa lịch sử DB để cấp ngoại lệ.

## Ảnh và tài liệu trong chat (18/10/2026)

- Cho gửi PNG/JPG/JPEG/WebP và Word DOC/DOCX/PDF. Không cho Excel, ZIP, SVG, video hay định dạng khác. Tối đa 5 tệp/tin, mỗi tệp tối đa 10 MB (có thể hạ bằng cấu hình Messaging).
- `POST /api/companies/{companyId}/b2b/conversations/{conversationId}/messages/files`: multipart/form-data, trường `files` lặp lại và `content` tùy chọn. Tin FILE có thể không có chữ; văn bản thuần tiếp tục dùng POST messages với messageType=TEXT.
- Backend kiểm tra owner IAM, hội thoại, gói/quyền hiện hành và trạng thái kết nối; đọc giới hạn dung lượng; đối chiếu extension với nội dung ảnh/PDF/Word; kiểm tra DOCX không chứa VBA. Không nhận ObjectKey, UploadIds hoặc metadata xác thực từ client.
- File lưu ở kho riêng, SHA-256 và metadata ghi vào MessageAttachment hiện có. Khi gửi/transaction thất bại, xóa các file mới; kiểm tra lại kết nối sau lưu file trước commit. Push vẫn chỉ chứa metadata sự kiện, không chứa nội dung/tệp.
- `GET /api/companies/{companyId}/b2b/attachments/{attachmentId}/content`: HTTP Bearer, cùng quyền riêng tư như nội dung chat. Chỉ thành viên của đúng cuộc trò chuyện được đọc; AA/SA và doanh nghiệp ngoài cuộc không được đọc. Tệp đã xóa khỏi tin không còn truy cập được. Phản hồi private/no-store/nosniff, không công khai thư mục hay phát URL chứa token.
- Bỏ endpoint `/access`, store deferred luôn trả 503 và hợp đồng uploadIds chưa hoạt động trước đây. Client lấy byte qua Gateway để hiển thị ảnh, không nhúng trực tiếp URL API có token.
- Web: ảnh xem trước trong chat và mở lớn; PDF xem trực tiếp; Word/PDF/ảnh có thể tải. Mobile: ảnh hiển thị và phóng to; tài liệu lưu qua hộp thoại của hệ điều hành. Chọn tệp trước gửi, có tên/dung lượng và nút bỏ; gửi lỗi giữ lại nội dung/tệp, không gửi lại tự động.
- Không đổi bảng/cột DB và không có migration.
