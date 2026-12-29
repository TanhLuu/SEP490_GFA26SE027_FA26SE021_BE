# Khảo sát hội viên

Luồng tổng thể và sơ đồ: [Vòng đời cộng đồng](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md).

Service: Community & Event; Web/Mobile gọi qua Gateway `/community-event`.

- AA/Staff có `COMMUNITY_SURVEY_MANAGE` tạo, sửa bản nháp, mở, đóng hoặc hủy khảo sát. Chỉ chọn `ALL_MEMBERS` (id null, đứng riêng) hoặc `MEMBERSHIP_PACKAGE` (id gói).
- Mỗi doanh nghiệp hội viên ACTIVE được trả lời một lần. BE kiểm tra tư cách và gói hiện tại; POST lặp không tạo phản hồi mới.
- Loại câu hỏi: SINGLE_CHOICE, MULTIPLE_CHOICE, TEXT, NUMBER, RATING. RATING chỉ nhận số nguyên 1–5.
- Ẩn danh: câu trả lời không lưu account/company. Bảng ghi nhận tham gia chỉ có survey/company, không có khóa nối tới phản hồi hoặc thời điểm gửi. Không dùng khảo sát ẩn danh để chấm điểm hoạt động.
- Trạng thái trả về: DRAFT, SCHEDULED (chưa đến giờ), OPEN, CLOSED, CANCELLED. Worker tự đóng khi hết hạn.

## API

Prefix `/api/tenants/{tenantId}/surveys`:

| API | Sử dụng |
|---|---|
| GET /; GET /{id} | AA/Staff có quyền đọc, không yêu cầu gói SURVEYS để xem lịch sử |
| POST /; PUT /{id}; POST /{id}/open hoặc close hoặc cancel | AA/Staff có quyền quản lý và quyền lợi SURVEYS |
| GET /available | Business: danh sách đủ điều kiện, có `alreadySubmitted` |
| GET /{id}/participation | Business: có `alreadySubmitted`; khi đã gửi không trả bảng hỏi để gửi lại |
| POST /{id}/responses | `{answers}`; trả `{responseId,submittedAt,alreadySubmitted}`. Gửi trùng: hai trường đầu null, alreadySubmitted=true |
| GET /{id}/results | AA/Staff có quyền đọc: tổng phản hồi, participatingCompanies, eligibleCompanies, eligibleParticipatingCompanies, participationRate, thống kê câu hỏi |
| GET /{id}/questions/{questionId}/text-answers?page=1&pageSize=20 | AA/Staff có quyền đọc: phân trang `{items:[{text}],totalCount,page,pageSize}`; không lộ danh tính hoặc mã phản hồi |

Tỷ lệ tham gia tính trên doanh nghiệp đủ điều kiện **hiện tại**, không phải danh sách đóng băng lúc mở. Nếu Company tạm không truy cập được hoặc vượt giới hạn 10.000 doanh nghiệp, các trường đủ điều kiện/tỷ lệ là null, phản hồi cũ vẫn đọc được. Phản hồi ẩn danh cũ không thể dựng lại doanh nghiệp đã tham gia.

Khi mở thực tế, outbox `CommunitySurveyOpened` gửi topic `SURVEY_OPENED` cho chủ doanh nghiệp đúng đối tượng. Chạy lại không tạo thông báo trùng. Link chứa tenantId. Thông báo trong ứng dụng dùng SignalR và polling dự phòng. Khảo sát không gửi email; nhắc hạn tự động xem mục 13/12/2026.

Hiệp hội tạm đình chỉ: từ 22/12/2026, khi hiệp hội không hoạt động, worker giữ lại lời mời và lời nhắc trả lời khảo sát (outbox `FAILED`, `last_error = ASSOCIATION_NOT_ACTIVE`, 5 phút xét lại, không tính lần thử); hiệp hội `CLOSED` thì bỏ, mở lại không gửi bù (so hạn gửi của tin với `lastClosedAt` mà Platform trả về). Không đọc được trạng thái hiệp hội thì thử lại. Bảng đầy đủ: [VONG-DOI-CONG-DONG.md](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md) mục 8.

Migration `HardenSurveyParticipation`: thêm survey_participations, thu hẹp constraint đối tượng, backfill từ phản hồi không ẩn danh và trigger bảo vệ RATING. Migration dừng nếu còn đối tượng COMPANY, khảo sát ẩn danh OPEN đã có phản hồi, hoặc điểm cũ không hợp lệ; không tự mở rộng đối tượng hoặc sửa nội dung phản hồi cũ.


## Hạn đóng, lý do hủy và nhắc hạn (13/12/2026)

- `closesAt` bắt buộc khi tạo/sửa bản nháp và khi mở (400 `SURVEY_CLOSES_AT_REQUIRED`); khảo sát cũ đang mở không bị ảnh hưởng. Bản nháp quá `closesAt` không mở được (400 `COMMUNITY_TIME_EXPIRED`); Web gắn nhãn "Đã quá thời gian – cần sửa lại thời gian". Mobile hiển thị hạn trả lời.
- `POST /{id}/cancel` nhận body tùy chọn `{reason}`; khảo sát đang mở bắt buộc có lý do (`cancellationReason` trong `SurveyDto` và `SurveyParticipationDto`). Nếu đã đến giờ mở, đối tượng khảo sát nhận topic mới `SURVEY_UPDATED` ("Cập nhật khảo sát") kèm lý do.
- Một ngày trước `closesAt`, chủ doanh nghiệp thuộc đối tượng chưa trả lời nhận "Nhắc trả lời khảo sát" (`SURVEY_UPDATED`) nếu khảo sát mở hơn một ngày; mỗi khảo sát nhắc một lần (`surveys.reminder_sent_at`).

## Business: bộ lọc hoạt động (17/10/2026)

GET `/api/tenants/{tenant}/surveys/available` nhận thêm `view=pending|submitted` (không bắt buộc). Bỏ view giữ hành vi cũ: khảo sát đang mở đủ điều kiện.
- `pending`: đang mở trong thời gian nhận trả lời và doanh nghiệp chưa gửi.
- `submitted`: khảo sát OPEN/CLOSED mà doanh nghiệp đã gửi, gồm khảo sát đã đóng. Vẫn xác minh doanh nghiệp/hội viên và đối tượng hiện tại; không mở dữ liệu doanh nghiệp khác. Không đòi mua lại tính năng SURVEYS chỉ để xem xác nhận lịch sử.
- Bộ lọc áp dụng tại SQL trước COUNT và phân trang. `SurveySummary.questionCount` bổ sung số câu hỏi. Không có phản hồi, lựa chọn, tài khoản hay thời gian gửi được thêm vào bảng participation ẩn danh.
- View lạ trả 400; không rơi về danh sách tất cả. Không thay schema/migration.

## Người trả lời và mã lỗi 403 (20/12/2026)

- Chỉ `BUSINESS_OWNER` có công ty trả lời khảo sát. Quyền `COMMUNITY_SURVEY_RESPOND` đã bị xóa khỏi IAM; nhân sự hiệp hội (vai trò CUSTOM hoặc ASSOCIATION_ADMIN) không trả lời thay doanh nghiệp.
- 403 có `code`: `SURVEY_ROLE_NOT_ALLOWED` (không phải chủ doanh nghiệp), `SURVEY_COMPANY_UNAVAILABLE` (doanh nghiệp không còn hoạt động), `SURVEY_MEMBERSHIP_REQUIRED` (không có hội viên còn hiệu lực), `SURVEY_NOT_IN_AUDIENCE` (doanh nghiệp không thuộc đối tượng khi xem hoặc gửi), `SURVEY_ANONYMOUS_RESPONSES` (đọc phản hồi chi tiết của khảo sát ẩn danh). Sai hiệp hội vẫn trả 403 không mã.
- Không đổi Backend của hủy/đóng: đóng sớm không cần lý do và không gửi thông báo; hủy trước giờ mở không thông báo, hủy sau giờ mở thông báo kèm lý do như mục 13/12/2026. Web ghi đúng các trường hợp này trong hộp xác nhận.
