# Biểu quyết và sự kiện

## Biểu quyết

- AA/nhân sự có `COMMUNITY_VOTING_MANAGE` tạo, sửa nháp, mở, đóng hoặc hủy phiên. Quyền thao tác phụ thuộc tính năng `VOTING` của gói nền tảng.
- `POST /api/tenants/{tenant}/voting-sessions/{id}/open` nhận `{}`. Không nhận bộ lọc gói hội viên. Company chốt mọi doanh nghiệp ACTIVE có hội viên ACTIVE, chưa hết hạn trong hiệp hội; tối đa 10.000 hội viên mỗi phiên.
- `minimumTurnoutPercent` mặc định 50, nhận giá trị lớn hơn 0 đến 100, tối đa hai chữ số thập phân. Chỉ sửa khi còn nháp. Ngưỡng phiếu tối thiểu = làm tròn lên `totalEligible × minimumTurnoutPercent / 100`.
- Kết quả bổ sung `minimumTurnoutPercent`, `requiredVotes`, `quorumReached`, `recognized`. Không đủ tỷ lệ: vẫn xem số phiếu, không công nhận kết quả. Quy tắc chọn phương án tính riêng trên số phiếu đã bỏ. Kết quả đang mở là tạm thời.
- Mỗi hội viên một phiếu kín; không sửa/rút phiếu. Bảng ballot không lưu membership/account/company của người bỏ phiếu.
- AA có `COMMUNITY_VOTING_READ` xem `GET .../{id}/participants?page=1&pageSize=20&hasVoted=true`. Đáp ứng phân trang gồm `membershipId`, `companyName`, `hasVoted`; không có lựa chọn hay thời điểm bỏ phiếu. Bỏ `hasVoted` để xem tất cả.
- Business đọc `GET .../available` gồm cả lịch sử đã đóng/hủy của mình. Các truy vấn lịch sử vẫn kiểm tra danh tính, phạm vi hiệp hội và snapshot; không yêu cầu hiệp hội tiếp tục mua tính năng VOTING. Bỏ phiếu vẫn kiểm tra tính năng và khoảng thời gian.
- `VotingParticipationDto` trả thêm `resultVisibility` và `publishedAt`. Mobile dùng `hasVoted` từ lần đọc lại sau xung đột để xác nhận doanh nghiệp đã bỏ phiếu. Phiên đã hủy luôn ẩn kết quả. Phiên đóng chỉ hiển thị kết quả cho hội viên khi `resultVisibility = PUBLISHED_AFTER_CLOSE` và có `publishedAt`.
- `VotingSummary` và `VotingParticipationDto` trả `closesAt` (hạn nhận phiếu theo lịch) và `closedAt` (giờ đóng thực tế, có thể null). Nếu đã đến `closesAt` và tiến trình nền chưa chốt phiên, API có thể vẫn trả `OPEN`. Mobile ngừng nhận phiếu, kiểm tra lại chi tiết một lần khi đến hạn và cho phép kéo xuống để làm mới.
- Khi người quản lý đóng phiên hoặc worker đóng phiên hết giờ, `PUBLISHED_AFTER_CLOSE` công bố kết quả tổng hợp cho danh sách hội viên đã chốt. `publishedAt` bằng `closedAt`. Với `INTERNAL_ONLY`, kết quả chỉ hiển thị trong trang quản trị và `publishedAt` là null.
- Việc công bố ghi một thông báo `VOTING_RESULTS_PUBLISHED` cùng giao dịch với phiên. In-app/FCM dùng luồng Notification hiện có. Thông báo mở phiên được gửi khi chốt danh sách (tại `opensAt`) cho đúng danh sách đã chốt.
- Phiên `PUBLISHED_AFTER_CLOSE` đã đóng trước khi áp dụng quy tắc tự động và còn `publishedAt = null` vẫn chờ người quản lý công bố qua `POST .../{id}/publish-results`.
- Phiên cũ có `minimum_turnout_percent = NULL`: giữ nguyên quy tắc cũ, không tự áp 50%.

## Sự kiện

- AA/nhân sự có quyền quản lý tạo sự kiện bằng form thủ công; lưu thành bản nháp rồi công bố. Không có luồng trợ lý lập kế hoạch hay xác nhận đề xuất AI. Các sự kiện và lịch trình đã tồn tại được giữ nguyên.
- `capacity` tính theo người: một tài khoản đăng ký một người/một chỗ. Không có đăng ký nhóm.
- `CONFIRMED`, `PENDING_PAYMENT` chiếm chỗ. `WAITLISTED`, `CANCELLED` không chiếm chỗ. Danh sách chờ được đôn theo `registered_at`, sau đó registration ID để phân xử đồng thời.
- Đăng ký có phí giữ chỗ tối đa 15 phút, không vượt thời điểm đóng đăng ký/bắt đầu sự kiện. DTO bổ sung `holdExpiresAt`.
- Hết hạn giữ chỗ hoặc hủy: Community giữ khóa sự kiện; Billing kiểm tra khoản thu và trạng thái PayOS, đóng liên kết thanh toán, sau đó mới hủy hóa đơn chưa thu tiền và trả chỗ. Lỗi mạng/kết quả chưa rõ không được coi là chưa thanh toán.
- Tạo checkout và hủy dùng chung khóa hóa đơn. PayOS nhận `expiredAt` cho hóa đơn sự kiện. Chuyển hướng trình duyệt không chứng minh đã thanh toán.
- Hủy sự kiện kiểm tra cả lịch sử hóa đơn của các đăng ký, không chỉ đăng ký đang hoạt động. Khi hủy thành công, hủy các đăng ký còn hiệu lực và gửi thông báo. Hóa đơn sự kiện không được hủy riêng qua API quản trị hóa đơn.
- Có thể đăng ký lại sau hủy khi còn thời gian. Dùng registration ID mới; giữ bản ghi và chứng từ cũ. Chỉ mục unique chỉ áp dụng các đăng ký khác CANCELLED.
- Worker tự đóng đăng ký ở hạn chót/thời điểm bắt đầu, và từ 13/12/2026 tự hoàn tất sự kiện (CLOSED → COMPLETED) ngay khi đến giờ kết thúc, không có thời gian chờ; CLOSED khác COMPLETED. Chỉ hoàn tất sau giờ kết thúc và sau khi xử lý hết đăng ký còn chờ thanh toán (khoản đang xử lý thì chờ lượt chạy sau). AA vẫn có thể bấm hoàn tất thủ công sau giờ kết thúc.
- AA xem tên người đăng ký, doanh nghiệp, trạng thái đăng ký và điểm danh. API danh sách đăng ký/điểm danh bổ sung `companyName`, `accountName`; thiếu tên hiển thị thông báo phù hợp, không dùng ID làm tên.
- Hội viên dùng camera Mobile quét QR của sự kiện; Web hiển thị hướng dẫn và kết quả. Không phát QR cá nhân cho người tham dự. Giữ điểm danh thủ công/ngoại tuyến cho nhân sự có quyền. Người tham dự phải có đăng ký CONFIRMED; kiểm tra thời gian, đúng sự kiện và chống trùng.
- Phạm vi chỉ còn `MEMBERS_ONLY`, `PUBLIC`. Trạng thái đăng ký chỉ còn `PENDING_PAYMENT`, `CONFIRMED`, `WAITLISTED`, `CANCELLED`. `REJECTED` của thao tác đồng bộ điểm danh ngoại tuyến vẫn là một kết quả hợp lệ riêng, không phải trạng thái đăng ký.

## Cập nhật vòng đời (13/12/2026)

Biểu quyết:
- Chốt danh sách tại thời điểm bắt đầu: `open` trước `opensAt` chỉ khóa cấu hình, `eligibilitySnapshottedAt = null`; worker chốt danh sách lúc `opensAt` từ hội viên còn hiệu lực khi đó rồi gửi `VOTING_OPENED`. Mở sau `opensAt` thì chốt ngay như trước.
- `POST .../close` và `POST .../cancel` nhận body tùy chọn `{reason}` (tối đa 500 ký tự). Đóng trước `closesAt` bắt buộc có lý do (`closeReason`); phiên chưa đến giờ bắt đầu không đóng được, chỉ hủy. Hủy phiên đang mở bắt buộc có lý do (`cancellationReason`); phiếu đã bỏ được giữ, kết quả không công bố.
- Hủy/đóng sớm gửi topic mới `VOTING_UPDATED` ("Cập nhật biểu quyết") cho danh sách đã chốt, kèm lý do. Một ngày trước `closesAt`, doanh nghiệp chưa bỏ phiếu nhận nhắc (`VOTING_UPDATED`, tiêu đề "Nhắc bỏ phiếu") nếu phiên kéo dài hơn một ngày; mỗi phiên nhắc một lần (`reminder_sent_at`).
- Bản nháp quá `closesAt` không mở được: 400 `COMMUNITY_TIME_EXPIRED`.
- `VotingDto`, `VotingParticipationDto` thêm `cancellationReason`, `closeReason`.

Sự kiện:
- PUBLISHED tự mở đăng ký lúc `registrationOpensAt`; sự kiện chưa mở đăng ký tự CLOSED khi bắt đầu rồi COMPLETED khi kết thúc. Khi đóng đăng ký (tay hoặc tự động), đăng ký WAITLISTED kết thúc (CANCELLED) kèm thông báo hết chỗ.
- `PUT /events/{id}` nhận cả sự kiện đã công bố đến khi kết thúc: sửa nội dung, địa điểm, lịch trình, sức chứa (≥ số chỗ đã giữ: `EVENT_CAPACITY_BELOW_TAKEN`); thời gian chỉ sửa trước giờ bắt đầu (`EVENT_STARTED_TIMES_LOCKED`); phí và đối tượng giữ nguyên (`EVENT_PUBLISHED_TERMS_LOCKED`). Đổi thời gian/địa điểm gửi `EVENT_REGISTRATION_UPDATED` cho người giữ chỗ và danh sách chờ.
- `POST /events/{id}/cancel` nhận `{version, reason}`; sự kiện đã công bố bắt buộc có lý do (`cancellationReason`), gửi kèm thông báo cho người đăng ký. Sau giờ bắt đầu, sự kiện đã có người điểm danh không hủy được (409 `EVENT_ALREADY_HELD`). `EventDto` thêm `attendedCount`, `cancellationReason`.
- Bản nháp có giờ bắt đầu đã qua không công bố được (`EVENT_TIME_INVALID`); Web gắn nhãn "Đã quá thời gian – cần sửa lại thời gian".
- Một ngày trước giờ bắt đầu, người đăng ký CONFIRMED/PENDING_PAYMENT nhận "Nhắc lịch sự kiện" (`EVENT_REGISTRATION_UPDATED`), mỗi sự kiện một lần.
- Migration Community: `AddLifecycleReasons` (`events.cancellation_reason`, `voting_sessions.cancellation_reason`, `voting_sessions.close_reason`, `surveys.cancellation_reason`), `AddCommunityReminders` (`reminder_sent_at` ở ba bảng). Notification: `AllowVotingAndSurveyUpdateTopics` (CHECK topic thêm `VOTING_UPDATED`, `SURVEY_UPDATED`).

## API nội bộ mới

- Company: `POST /api/internal/community/tenants/{tenant}/participant-names` nhận `membershipIds`/`companyIds` (tổng tối đa 100). Chỉ Community đã xác thực, token ràng buộc tenant; trả tên, không trả email.
- Billing: `POST /api/internal/billing/event-fees/cancel-unpaid` nhận `{tenantId, operationId, registrationIds}` (tối đa 10.000). Chỉ Community với quyền `billing.event-fee.create`; không công khai trên giao diện.
- Billing đọc hóa đơn sự kiện theo nguồn sẽ đối chiếu các lệnh thanh toán chưa kết thúc với PayOS trước khi trả trạng thái.
- Lỗi Community có `code`: `EVENT_PAYMENT_ALREADY_COLLECTED`, `EVENT_PAYMENT_CANCELLATION_PENDING`. Tạo checkout hết hạn trả `EVENT_PAYMENT_HOLD_EXPIRED`. Hủy trực tiếp hóa đơn sự kiện trả `USE_EVENT_REGISTRATION_CANCELLATION`.

## Database và vận hành

- Migration Community: `20261016014302_HardenVotingAndEventLifecycle` thêm `voting_sessions.minimum_turnout_percent`, `event_registrations.hold_expires_at`, đổi unique index và hai CHECK constraint. Không thêm/xóa bảng.
- Migration dừng nếu còn dữ liệu TARGETED/đăng ký REJECTED; không tự xóa/chuyển dữ liệu đó. Downgrade dừng nếu lịch sử đăng ký lại không còn phù hợp với unique index cũ.
- Sau cập nhật cần chạy lại Community, Company, Billing, Notification và Web; build/chạy lại Mobile. Không cần credential mới.
- Worker kiểm tra mỗi khoảng 15 giây khi service hoạt động. Nếu Billing/PayOS gián đoạn, chỗ có thanh toán chưa rõ kết quả được giữ để tránh bán trùng.
- Seed mới đặt tỷ lệ tham gia 50%. Không chạy lại toàn bộ seed để ghi đè dữ liệu thật.


## Business: bố cục và bộ lọc cộng đồng (17/10/2026)

- GET `voting-sessions/available?view=pending|voted|closed`: pending = đang nhận phiếu và mình chưa bỏ phiếu; voted = đã bỏ phiếu; closed = đã đóng/hủy hoặc hết thời gian. Không truyền view giữ danh sách snapshot như cũ. Pending yêu cầu tính năng VOTING đang khả dụng; lịch sử vẫn đọc theo danh tính và snapshot. `VotingSummary.hasVoted` chỉ trả trạng thái tham gia, không trả lựa chọn. Participation DTO thêm description, decisionRule, thresholdPercent, minimumTurnoutPercent để hiển thị thể lệ trước khi bỏ phiếu.
- GET `events/available?view=upcoming|registered|past`: upcoming = chưa kết thúc và chưa hủy; registered = có đăng ký khác CANCELLED của chính account; past = đã kết thúc hoặc bị hủy. Không truyền view giữ hành vi cũ. `EventSummary` thêm venueName, addressText, registrationStatus của chính người đọc (null với danh sách quản trị). Không thay quy tắc giá, giữ chỗ, hủy hoặc xác minh thanh toán.
- Mọi bộ lọc đặt trước COUNT/OFFSET/LIMIT, vẫn áp dụng phạm vi tenant và điều kiện tham gia. View lạ trả 400.
- Tổng quan Web gọi các API đọc trên với pageSize nhỏ để lấy tổng số và hoạt động mới; lỗi một mục không biến thành số 0 và không chặn các mục khác. Không thay schema/migration.

## Event invoice availability (2026-10-19)

- POST event registration commits admission and EventFeeInvoiceRequested atomically, then attempts that specific outbox request immediately. The returned registration includes billingInvoiceId when successful; no fixed 15-second wait.
- Immediate delivery uses the worker dispatcher and its row lock, with a separate service scope after commit. Billing deduplicates by registration source; retry/cancellation/hold rules stay authoritative.
- BillingEventFee:ImmediateInvoiceTimeoutSeconds defaults to 3 seconds (bounded 1..10). A timeout or temporary failure retains the committed registration/outbox for background retry; it does not imply a failed registration.
- Web and Mobile consume the returned registration directly. While PENDING_PAYMENT has no billingInvoiceId they refresh every 2 seconds; after invoice availability or for WAITLISTED, the existing 15-second status refresh remains.
- No endpoint, response field, table, column or migration is added.

### Hủy sự kiện có phí và chốt cử tri

- Khi hủy sự kiện có phí đã công bố, Community lưu `CANCELLING` trước khi gọi Billing. API có thể trả về `CANCELLING` hoặc `CANCELLED`. Trong lúc đối chiếu, hệ thống dừng nhận đăng ký, đôn danh sách chờ và tạo hóa đơn mới. Ứng dụng ẩn thao tác thanh toán sự kiện.
- Nếu đối chiếu chưa xong, tiến trình nền tự thử lại. Billing giữ khoản đã thu để hiệp hội hoàn bên ngoài và ghi nhận thủ công. Sau khi Billing xác nhận, Community chuyển sang `CANCELLED`, hủy các đăng ký còn hiệu lực và ghi thông báo trong cùng giao dịch.
- Chỉ đóng phiên biểu quyết sau khi chốt danh sách cử tri. Nếu chưa chốt, đóng thủ công trả HTTP 409 `VOTING_ELIGIBILITY_NOT_READY`. Đến hạn mà vẫn chưa chốt thì hệ thống hủy phiên, không công bố kết quả và gửi `VOTING_UPDATED` đến người tạo và quản trị hiệp hội, mỗi tài khoản một lần.

### Sự kiện phía doanh nghiệp (14/12/2026)

- GET `events/available`: `upcoming` bỏ cả sự kiện `CANCELLING`; `registered` chỉ còn sự kiện chưa kết thúc mà doanh nghiệp đang đăng ký (gồm sự kiện `CANCELLING` để theo dõi), xếp gần nhất lên đầu; `past` xếp mới nhất lên đầu. `EventSummary` thêm `pendingPaymentCount`, `registrationOpensAt`, `registrationClosesAt` và `checkedInAt` (giờ điểm danh của chính người đọc). Ứng dụng tự tính tình trạng sự kiện (sắp mở đăng ký, đang nhận, hết chỗ, đã đóng, đang diễn ra, đã kết thúc, đang hủy, đã hủy) và trạng thái của doanh nghiệp.
- GET `events/{eventId}` với doanh nghiệp: `onlineUrl` chỉ trả khi đăng ký đã `CONFIRMED`; ngược lại `onlineUrl = null`, `onlineUrlHidden = true`. Ban tổ chức luôn thấy đường dẫn.
- Điểm danh thủ công lần đầu gửi `EVENT_REGISTRATION_UPDATED` cho tài khoản của đăng ký; điểm danh lặp lại không gửi thêm.
- Không thêm bảng, cột hay migration.
