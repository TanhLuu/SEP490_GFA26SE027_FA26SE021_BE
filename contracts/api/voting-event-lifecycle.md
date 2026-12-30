# Biểu quyết và sự kiện

Luồng tổng thể và sơ đồ: [Vòng đời cộng đồng](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md). Trang này là hợp đồng API ghi thêm theo ngày: mục có ngày mới hơn thay thế mục cũ.

## Biểu quyết

- AA/nhân sự có `COMMUNITY_VOTING_MANAGE` tạo, sửa nháp, mở, chốt danh sách, đóng hoặc hủy phiên. Tạo, sửa, mở và chốt danh sách cần tính năng `VOTING` của gói nền tảng; đóng, hủy và các truy vấn quản trị (chi tiết, danh sách, kết quả, người tham gia) không cần, để phiên đang mở vẫn kết thúc được khi gói đổi.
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
- Không còn công bố kết quả thủ công: `POST .../{id}/publish-results` đã bị xóa (20/12/2026). Migration `PublishPendingVotingResults` đặt `publishedAt = coalesce(closedAt, closesAt)` cho các phiên `CLOSED`, `PUBLISHED_AFTER_CLOSE` còn `publishedAt = null`; không gửi thông báo bổ sung.
- Phiên cũ có `minimum_turnout_percent = NULL`: giữ nguyên quy tắc cũ, không tự áp 50%.

## Sự kiện

- AA/nhân sự có quyền quản lý tạo sự kiện bằng form thủ công; lưu thành bản nháp rồi công bố. Không có luồng trợ lý lập kế hoạch hay xác nhận đề xuất AI. Các sự kiện và lịch trình đã tồn tại được giữ nguyên.
- `capacity` tính theo người: một tài khoản đăng ký một người/một chỗ. Không có đăng ký nhóm. Từ 30/12/2026 bắt buộc là số nguyên dương khi lưu và khi công bố (`EVENT_CAPACITY_INVALID`), kể cả sự kiện miễn phí và trực tuyến; không còn sự kiện không giới hạn chỗ.
- `CONFIRMED`, `PENDING_PAYMENT` chiếm chỗ. `WAITLISTED`, `CANCELLED` không chiếm chỗ. Danh sách chờ được đôn theo `registered_at`, sau đó registration ID để phân xử đồng thời.
- Đăng ký có phí giữ chỗ tối đa 15 phút, không vượt thời điểm đóng đăng ký/bắt đầu sự kiện. DTO bổ sung `holdExpiresAt`.
- Hết hạn giữ chỗ hoặc hủy: Community giữ khóa sự kiện; Billing kiểm tra khoản thu và trạng thái PayOS, đóng liên kết thanh toán, sau đó mới hủy hóa đơn chưa thu tiền và trả chỗ. Lỗi mạng/kết quả chưa rõ không được coi là chưa thanh toán.
- Tạo checkout và hủy dùng chung khóa hóa đơn. PayOS nhận `expiredAt` cho hóa đơn sự kiện. Chuyển hướng trình duyệt không chứng minh đã thanh toán.
- Hủy sự kiện kiểm tra cả lịch sử hóa đơn của các đăng ký, không chỉ đăng ký đang hoạt động. Khi hủy thành công, hủy các đăng ký còn hiệu lực và gửi thông báo. Hóa đơn sự kiện không được hủy riêng qua API quản trị hóa đơn.
- Có thể đăng ký lại sau hủy khi còn thời gian. Dùng registration ID mới; giữ bản ghi và chứng từ cũ. Chỉ mục unique chỉ áp dụng các đăng ký khác CANCELLED.
- Worker tự đóng đăng ký ở hạn chót/thời điểm bắt đầu, và từ 13/12/2026 tự hoàn tất sự kiện (CLOSED → COMPLETED) ngay khi đến giờ kết thúc, không có thời gian chờ; CLOSED khác COMPLETED. Chỉ hoàn tất sau giờ kết thúc và sau khi xử lý hết đăng ký còn chờ thanh toán (khoản đang xử lý thì chờ lượt chạy sau). Từ 20/12/2026 không còn thao tác hoàn tất thủ công: worker là đường duy nhất.
- AA xem tên người đăng ký, doanh nghiệp, trạng thái đăng ký và điểm danh. API danh sách đăng ký/điểm danh bổ sung `companyName`, `accountName`; thiếu tên hiển thị thông báo phù hợp, không dùng ID làm tên.
- Hội viên dùng camera Mobile quét QR của sự kiện; Web hiển thị hướng dẫn và kết quả. Không phát QR cá nhân cho người tham dự. Giữ điểm danh thủ công/ngoại tuyến cho nhân sự có quyền. Người tham dự phải có đăng ký CONFIRMED; kiểm tra thời gian, đúng sự kiện và chống trùng.
- Phạm vi hiển thị chỉ còn `MEMBERS_ONLY`, `PUBLIC`. `PUBLIC` hiện thêm trên trang giới thiệu của hiệp hội; từ 30/12/2026, đăng ký sự kiện nào cũng cần là hội viên đang hoạt động (`EVENT_MEMBERS_ONLY`). Trạng thái đăng ký chỉ còn `PENDING_PAYMENT`, `CONFIRMED`, `WAITLISTED`, `CANCELLED`. `REJECTED` của thao tác đồng bộ điểm danh ngoại tuyến vẫn là một kết quả hợp lệ riêng, không phải trạng thái đăng ký.

## Cập nhật vòng đời (13/12/2026)

Biểu quyết:
- Chốt danh sách tại thời điểm bắt đầu: `open` trước `opensAt` chỉ khóa cấu hình, `eligibilitySnapshottedAt = null`; worker chốt danh sách lúc `opensAt` từ hội viên còn hiệu lực khi đó rồi gửi `VOTING_OPENED`. Mở sau `opensAt` thì chốt ngay như trước.
- `POST .../close` và `POST .../cancel` nhận body tùy chọn `{reason}` (tối đa 500 ký tự). Đóng trước `closesAt` bắt buộc có lý do (`closeReason`); phiên chưa đến giờ bắt đầu không đóng được, chỉ hủy. Hủy phiên đang mở bắt buộc có lý do (`cancellationReason`); phiếu đã bỏ được giữ, kết quả không công bố.
- Hủy/đóng sớm gửi topic mới `VOTING_UPDATED` ("Cập nhật biểu quyết") cho danh sách đã chốt, kèm lý do. Một ngày trước `closesAt`, doanh nghiệp chưa bỏ phiếu nhận nhắc (`VOTING_UPDATED`, tiêu đề "Nhắc bỏ phiếu") nếu phiên kéo dài hơn một ngày; mỗi phiên nhắc một lần (`reminder_sent_at`).
- Bản nháp quá `closesAt` không mở được: 400 `COMMUNITY_TIME_EXPIRED`.
- `VotingDto`, `VotingParticipationDto` thêm `cancellationReason`, `closeReason`.

Sự kiện:
- PUBLISHED tự mở đăng ký lúc `registrationOpensAt` (từ 20/12/2026 không có `registrationOpensAt` thì công bố mở đăng ký ngay, xem mục cập nhật bên dưới); sự kiện chưa mở đăng ký tự CLOSED khi bắt đầu rồi COMPLETED khi kết thúc. Khi đóng đăng ký (tay hoặc tự động), đăng ký WAITLISTED kết thúc (CANCELLED) kèm thông báo hết chỗ.
- `PUT /events/{id}` nhận cả sự kiện đã công bố đến khi kết thúc: sửa nội dung, địa điểm, lịch trình, sức chứa (≥ số chỗ đã giữ: `EVENT_CAPACITY_BELOW_TAKEN`); thời gian chỉ sửa trước giờ bắt đầu (`EVENT_STARTED_TIMES_LOCKED`); phí và đối tượng giữ nguyên (`EVENT_PUBLISHED_TERMS_LOCKED`). Đổi thời gian/địa điểm gửi `EVENT_REGISTRATION_UPDATED` cho người giữ chỗ và danh sách chờ.
- `POST /events/{id}/cancel` nhận `{version, reason}`; sự kiện đã công bố bắt buộc có lý do (`cancellationReason`), gửi kèm thông báo cho người đăng ký. Sau giờ bắt đầu, sự kiện đã có người điểm danh không hủy được (409 `EVENT_ALREADY_HELD`). `EventDto` thêm `attendedCount`, `cancellationReason`.
- Bản nháp có giờ bắt đầu đã qua không công bố được (`EVENT_TIME_INVALID`); Web gắn nhãn "Đã quá thời gian – cần sửa lại thời gian".
- Một ngày trước giờ bắt đầu, người đăng ký CONFIRMED/PENDING_PAYMENT nhận "Nhắc lịch sự kiện" (`EVENT_REGISTRATION_UPDATED`), mỗi giờ bắt đầu một lần. Từ 22/12/2026, đổi `startsAt` thì được nhắc lại trước giờ mới một ngày; nếu giờ mới còn không quá 24 tiếng thì chỉ có thông báo đổi lịch. Lời nhắc chờ gửi bị bỏ khi sự kiện đã hủy, đã bắt đầu hoặc đã đổi giờ, và không gửi cho người đã hủy đăng ký.
- Từ 22/12/2026, khi đăng ký mở sau lúc công bố (đến `registrationOpensAt`, hoặc AA bỏ giờ hẹn), hội viên nhận "Đã mở đăng ký" (`EVENT_PUBLISHED`, `objectType` `EVENT`). Người chưa nhận tin công bố thì chỉ nhận một tin "Sự kiện mới" ghi đăng ký đang mở. Tin công bố có hẹn giờ ghi rõ giờ mở. Cả hai tin bị bỏ khi sự kiện đã hủy, đã bắt đầu hoặc đã đóng đăng ký, và chờ khi hiệp hội không hoạt động. Không có topic hay migration mới.
- Từ 22/12/2026, thông báo `EVENT_REGISTRATION_UPDATED` về đổi lịch/địa điểm/liên kết, yêu cầu thanh toán và xác nhận đăng ký bị bỏ nếu lúc gửi không còn đúng (đã có lần đổi mới hơn, đã quá hạn giữ chỗ, đăng ký hoặc sự kiện đã hủy). Thông báo hủy và ghi nhận/rút lại ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài) luôn được gửi, kèm thời điểm.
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
- Hiệp hội bị tạm đình chỉ trong thời gian biểu quyết, kể cả đã khôi phục: hệ thống hủy phiên, không công bố kết quả. Trong lúc chờ hủy, đóng sớm và `voter-list` trả 409 `VOTING_INTERRUPTED`. Chưa đọc được lịch sử đình chỉ thì trả 503 và phiên giữ nguyên.
- Từ 22/12/2026, lời mời và lời nhắc bỏ phiếu không gửi khi thời gian biểu quyết trùng một lần tạm đình chỉ, kể cả đã khôi phục mà phiên chưa kịp hủy. Kết quả biểu quyết, sự kiện mới, mở đăng ký, nhắc lịch, chờ thanh toán và đổi liên kết họp: từ 22/12/2026, khi hiệp hội không hoạt động, worker giữ lại (outbox `FAILED`, `last_error = ASSOCIATION_NOT_ACTIVE`, 5 phút xét lại, riêng chờ thanh toán 1 phút, không tính lần thử); hiệp hội `CLOSED` thì bỏ, mở lại không gửi bù (so hạn gửi của tin với `lastClosedAt` mà Platform trả về). Không đọc được trạng thái hiệp hội thì thử lại. Bảng đầy đủ: [VONG-DOI-CONG-DONG.md](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md) mục 8. Các tin hủy, xác nhận, đổi lịch, ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài), điểm danh luôn được gửi.

### Sự kiện phía doanh nghiệp (14/12/2026)

- GET `events/available`: `upcoming` bỏ cả sự kiện `CANCELLING`; `registered` chỉ còn sự kiện chưa kết thúc mà doanh nghiệp đang đăng ký (gồm sự kiện `CANCELLING` để theo dõi), xếp gần nhất lên đầu; `past` xếp mới nhất lên đầu. `EventSummary` thêm `pendingPaymentCount`, `registrationOpensAt`, `registrationClosesAt` và `checkedInAt` (giờ điểm danh của chính người đọc). Ứng dụng tự tính tình trạng sự kiện (sắp mở đăng ký, đang nhận, hết chỗ, đã đóng, đang diễn ra, đã kết thúc, đang hủy, đã hủy) và trạng thái của doanh nghiệp.
- GET `events/{eventId}` với doanh nghiệp: `onlineUrl` chỉ trả khi đăng ký đã `CONFIRMED`; ngược lại `onlineUrl = null`, `onlineUrlHidden = true`. Ban tổ chức luôn thấy đường dẫn.
- Điểm danh thủ công lần đầu gửi `EVENT_REGISTRATION_UPDATED` cho tài khoản của đăng ký; điểm danh lặp lại không gửi thêm.
- Không thêm bảng, cột hay migration.

## Cập nhật 20/12/2026

Biểu quyết:
- Chỉ `BUSINESS_OWNER` có công ty mới bỏ phiếu. Ba quyền `COMMUNITY_SURVEY_RESPOND`, `COMMUNITY_VOTING_CAST`, `COMMUNITY_EVENT_REGISTER` đã bị xóa khỏi IAM (migration IAM `RemoveMemberActionPermissions` gỡ chúng khỏi vai trò CUSTOM và tăng `role.version`); nhân sự hiệp hội không bỏ phiếu, trả lời khảo sát hay đăng ký sự kiện.
- Worker chốt danh sách cử tri lúc `opensAt` không cần người đăng nhập: Community gọi Company (`CheckVotingEligibility`) và Platform (`GetVotingCapability`) bằng token dịch vụ ràng buộc tenant. Trước đây lời gọi đòi tài khoản người dùng nên mọi phiên mở trước giờ bắt đầu không được chốt và bị hủy lúc `closesAt`.
- Trước khi chốt, worker kiểm tra tính năng `VOTING`. Gói đã tắt biểu quyết: không chốt, không gửi `VOTING_OPENED`; phiên chờ đến khi gói bật lại, AA hủy, hoặc tự hủy lúc `closesAt`.
- `VotingDto`, `VotingSummary`, `VotingParticipationDto` thêm `phase` do Backend tính: `DRAFT`, `SCHEDULED` (đã mở, chưa đến `opensAt`), `PREPARING` (đã đến `opensAt`, chưa chốt danh sách), `VOTING` (đã chốt), `CLOSED`, `CANCELLED`. `phase` không xét `closesAt`: phiên `OPEN` quá hạn vẫn là `VOTING`/`PREPARING` đến khi worker đóng/hủy; Web hiển thị "Đã hết thời gian bỏ phiếu", Mobile tự chặn theo `closesAt`.
- `VotingDto` thêm `eligibilitySnapshotFailures`, `eligibilitySnapshotFailedAt`, `eligibilitySnapshotError` (lần chốt thất bại gần nhất). Mã lỗi: `MEMBERSHIP_DIRECTORY_UNAVAILABLE`, `COMMUNITY_LOOKUP_TOO_LARGE`, `VOTER_LIST_ACCESS_DENIED`, `VOTING_DISABLED`, `VOTING_CAPABILITY_UNAVAILABLE`, `VOTER_LIST_FAILED`.
- `POST .../voting-sessions/{id}/voter-list` (không body, cần `COMMUNITY_VOTING_MANAGE` và tính năng `VOTING`): AA chốt danh sách ngay khi phiên đang `PREPARING`. Đã chốt thì trả phiên như hiện tại; chưa đến `opensAt` hoặc đã qua `closesAt` trả 409 `VOTING_VOTER_LIST_NOT_DUE`. Dùng chung khóa với worker nên chỉ chốt một lần và chỉ gửi một `VOTING_OPENED`.
- 403 có `code`: `VOTING_DISABLED`, `VOTING_ROLE_NOT_ALLOWED`, `VOTING_MEMBERSHIP_REQUIRED`, `VOTING_NOT_ELIGIBLE`. Sai hiệp hội vẫn trả 403 không mã.

Sự kiện:
- Công bố khi không có `registrationOpensAt`: `DRAFT → OPEN` ngay (vẫn gửi thông báo công bố). Có `registrationOpensAt`: `DRAFT → PUBLISHED`, worker mở đúng giờ. Công bố khi `registrationClosesAt` đã qua trả 400 `EVENT_REGISTRATION_EXPIRED`.
- Sửa sự kiện `PUBLISHED` và xóa giờ mở đã hẹn (khi còn trước giờ bắt đầu và hạn đăng ký): mở đăng ký ngay. Sự kiện `PUBLISHED` cũ chưa từng hẹn giờ mở không tự mở; Web cảnh báo AA chọn giờ mở đăng ký.
- Đã xóa `POST /events/{id}/open` và `POST /events/{id}/complete`. Giữ `POST /events/{id}/close` (đóng đăng ký sớm).
- 403 có `code`: `EVENT_ROLE_NOT_ALLOWED`, `EVENT_COMPANY_UNAVAILABLE`, `EVENT_MEMBERS_ONLY`, `EVENT_REGISTRATION_OWNER_REQUIRED`, `EVENT_INVALID_VENUE_CODE`, `EVENT_REVOKE_ADMIN_ONLY`. Sai hiệp hội vẫn trả 403 không mã.

Database:
- Community: `RecordVoterListFailures` (thêm `voting_sessions.eligibility_snapshot_failures` mặc định 0, `eligibility_snapshot_failed_at`, `eligibility_snapshot_error varchar(64)`), `PublishPendingVotingResults` (chỉ cập nhật dữ liệu). IAM: `RemoveMemberActionPermissions` (chỉ xóa dữ liệu). Hai migration dữ liệu có `Down` rỗng: sao lưu DB trước khi triển khai.

## Hoàn phí sự kiện đã hủy và hủy điểm danh thủ công (20/12/2026)

Tài liệu chi tiết: `docs/api-design/community-event-service/EventsController.md` (mục 14–17) và `CheckInController.md` (mục 7) trong repo BE.

- `GET /events/{id}/fee-refunds?page&pageSize` (`COMMUNITY_EVENT_READ`): các khoản đã thu (hóa đơn `PAID`, số tiền > 0) của sự kiện có phí đã `CANCELLED`, mỗi dòng là `EventRegistrationDto` có `payment` (hóa đơn và `refund` đang hiệu lực). Sự kiện chưa hủy hoặc miễn phí trả trang rỗng. `payment` chỉ có giá trị ở API này; các API đăng ký khác luôn trả `payment: null`.
- `GET /events/{id}/registrations/{registrationId}/refund-history` (`COMMUNITY_EVENT_READ`): mọi ghi nhận, mới nhất trước; ghi nhận đã rút có `status = REVOKED`, `revokedBy`, `revokedAt`, `revokeReason`.
- `POST .../registrations/{registrationId}/refund` `{refundedOn, note}`: chỉ `ASSOCIATION_ADMIN` (403 `EVENT_FEE_REFUND_ADMIN_ONLY`). Hoàn toàn bộ số đã thu; `note` là mã giao dịch ngân hàng, bắt buộc, tối đa 500 ký tự; `refundedOn` không sau hôm nay (giờ Việt Nam), không trước ngày thanh toán. Mỗi hóa đơn có tối đa một ghi nhận còn hiệu lực (409 `EVENT_FEE_REFUND_ALREADY_RECORDED`). Người đăng ký nhận thông báo kèm số tiền, ngày và mã giao dịch.
- `POST .../registrations/{registrationId}/refund/revoke` `{eventFeeRefundId, reason}`: chỉ `ASSOCIATION_ADMIN`; `eventFeeRefundId` phải là ghi nhận đang hiệu lực, nếu không trả 409 `EVENT_FEE_REFUND_CHANGED` (tải lại). Người đăng ký nhận thông báo kèm lý do.
- Sự kiện không phải sự kiện có phí đã hủy trả 409 `EVENT_NOT_CANCELLED_PAID_EVENT`. Mã lỗi Billing chuyển tiếp (400/404/409) nằm trong `title` của ProblemDetails, không có trường `code`; Web đọc `code` rồi lùi về `title` (Mobile không gọi các API này).
- `POST .../registrations/{registrationId}/check-in/manual/{attendanceId}/revoke` `{reason}` → 204: chỉ `ASSOCIATION_ADMIN` có `COMMUNITY_EVENT_CHECKIN` (403 `EVENT_REVOKE_ADMIN_ONLY`), chỉ lượt thủ công đang hiệu lực trong giờ sự kiện. Lý do bắt buộc, tối đa 500 ký tự (400 `INVALID_REVOCATION_REASON`). `attendanceId` lệch lượt hiện tại hoặc ngoài giờ trả 409 `CHECK_IN_REVOCATION_CONFLICT`. Danh sách `attendance/registrations` trả `attendanceId`; riêng quản trị hiệp hội nhận thêm `revocations`.

Cập nhật 23/12/2026 (sự kiện có phí):

- Một đăng ký chưa rõ kết quả thanh toán không chặn các đăng ký khác: chỗ chắc chắn chưa trả tiền vẫn được trả lại và danh sách chờ vẫn được đôn. Chỗ chưa rõ tiền giữ nguyên để kiểm tra lại, và sự kiện chưa tự hoàn tất khi còn chỗ đó.
- Hủy cả sự kiện: từng hóa đơn được xử lý riêng; sự kiện chỉ chuyển `CANCELLED` khi mọi hóa đơn đã có kết quả.
- Đơn PayOS xác nhận không tồn tại, chưa từng có mã QR và chưa có tiền thì được coi là chưa trả sau 1 phút chờ. Mất kết nối PayOS không bao giờ được coi là chưa trả.
- Công bố sự kiện có phí cần tài khoản nhận tiền đang dùng, xem [tài khoản nhận tiền](payout-accounts.md).
