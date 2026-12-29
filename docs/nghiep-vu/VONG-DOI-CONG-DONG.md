# Vòng đời tin tức, thông báo, khảo sát, biểu quyết và sự kiện

Trang này là nơi đọc đầu tiên về năm chức năng của mục **Cộng đồng**. Phần 1 và 2 dành cho mọi người; các phần sau có thêm tên trạng thái trong code cho dev. Chi tiết API nằm ở các hợp đồng được dẫn trong từng phần. Nếu hợp đồng có mục cũ và mục mới nói khác nhau thì mục có ngày mới hơn đúng.

Viết tắt: **AA** là quản trị hiệp hội (hoặc nhân sự được cấp quyền), làm việc trên Web. **Hội viên** là chủ doanh nghiệp, dùng ứng dụng di động.

## 1. Chọn đúng chức năng

| Muốn làm gì | Dùng | Hội viên làm gì |
|---|---|---|
| Đăng bài để đọc và lưu lại | Tin tức | Đọc |
| Gửi tin ngắn, cần biết ai đã đọc | Thông báo từ hiệp hội | Mở để đọc |
| Hỏi ý kiến | Khảo sát | Trả lời một lần |
| Quyết định chính thức bằng phiếu kín | Biểu quyết | Bỏ một phiếu |
| Mời tham dự, có thể thu phí | Sự kiện | Đăng ký, thanh toán, điểm danh |

## 2. Hai thứ dễ nhầm

- **Thông báo từ hiệp hội** là nội dung AA tự viết và gửi cho hội viên.
- **Thông báo** (biểu tượng chuông) là hộp thư chung của hệ thống: có tin mới, đến giờ biểu quyết, lời mời vào hiệp hội, gói sắp hết hạn…

Mỗi thông báo từ hiệp hội cũng tạo một dòng ở chuông để hội viên bấm vào. Hai nơi tính "đã đọc" riêng: AA chỉ thấy "Đã đọc" khi hội viên **mở nội dung** thông báo. Bấm **Đọc tất cả** ở chuông chỉ dọn chuông, không được tính.

## 3. Tin tức

```mermaid
stateDiagram-v2
    [*] --> DRAFT: Lưu nháp
    DRAFT --> PUBLISHED: Xuất bản (báo cho hội viên)
    PUBLISHED --> ARCHIVED: Lưu trữ
    ARCHIVED --> PUBLISHED: Khôi phục (không báo lại)
```

- Phạm vi xem: **Công khai** (`PUBLIC`) hoặc **Trong hiệp hội** (`MEMBERS_ONLY`). Không có lựa chọn gửi riêng cho từng doanh nghiệp hay gói.
- Sửa được ở cả ba trạng thái; trạng thái giữ nguyên, bản trước được lưu vào lịch sử và không báo lại.
- Xóa vĩnh viễn được ở mọi trạng thái và không lấy lại được. Chỉ muốn ẩn bài thì dùng Lưu trữ.

Hợp đồng: [community-news.md](../../contracts/api/community-news.md).

## 4. Thông báo từ hiệp hội

```mermaid
stateDiagram-v2
    [*] --> SENDING: Bấm gửi
    SENDING --> SENT: Đã gửi tới mọi người nhận
```

- Người nhận: mọi hội viên, theo gói hội viên, hoặc hội viên sắp hết hạn. Danh sách chốt lúc gửi.
- Gửi rồi thì không sửa, không thu hồi.
- Nhắc lại chỉ tới người chưa đọc, tối đa 3 lần, cách nhau ít nhất 24 giờ.

Hợp đồng: [community-notices.md](../../contracts/api/community-notices.md).

## 5. Khảo sát

```mermaid
stateDiagram-v2
    [*] --> DRAFT: Lưu nháp
    DRAFT --> OPEN: Mở
    DRAFT --> CANCELLED: Hủy
    OPEN --> CLOSED: Hết hạn (tự động) hoặc AA đóng
    OPEN --> CANCELLED: Hủy, phải có lý do
```

- "Chưa đến giờ mở" (`SCHEDULED`) không phải trạng thái lưu trong database: đó là `OPEN` khi chưa tới `opensAt`. Lúc này chỉ hủy được, không đóng được.
- Người trả lời: doanh nghiệp là hội viên còn hiệu lực và thuộc đối tượng khảo sát, mỗi doanh nghiệp một lần.
- Kết quả chỉ hiệp hội xem.
- Đóng sớm không cần lý do và không báo cho hội viên; ai mở khảo sát sẽ thấy đã đóng. Hủy sau giờ mở thì báo kèm lý do.

Hợp đồng: [community-surveys.md](../../contracts/api/community-surveys.md).

## 6. Biểu quyết

Trạng thái lưu trong database chỉ có bốn: `DRAFT`, `OPEN`, `CLOSED`, `CANCELLED`. Màn hình dùng `phase` do Backend tính để tách `OPEN` thành ba giai đoạn.

```mermaid
stateDiagram-v2
    [*] --> DRAFT: Lưu nháp
    DRAFT --> OPEN: Mở phiên, khóa nội dung
    DRAFT --> CANCELLED: Hủy
    state OPEN {
        [*] --> SCHEDULED
        SCHEDULED --> PREPARING: Đến giờ mở
        PREPARING --> VOTING: Chốt danh sách cử tri (tự động)
    }
    OPEN --> CLOSED: Hết giờ (tự động) hoặc AA đóng sớm, có lý do
    OPEN --> CANCELLED: AA hủy có lý do, hoặc hệ thống hủy
```

- **Ai được bỏ phiếu:** hội viên còn hiệu lực lúc chốt danh sách, tức lúc phiên bắt đầu. Mở bản nháp sau giờ bắt đầu thì chốt ngay. Sau đó danh sách không đổi.
- **Phiếu kín:** mỗi doanh nghiệp một phiếu, không sửa, không rút. Hiệp hội biết ai đã bỏ phiếu nhưng không biết họ chọn gì.
- **Đủ tỷ lệ tham gia** (mặc định 50%) thì kết quả mới được công nhận. Không đủ vẫn xem được số phiếu.
- **Công bố:** nếu AA chọn công bố cho hội viên thì kết quả tự công bố lúc đóng, không có bước riêng.
- **Hệ thống tự hủy** khi hết giờ mà chưa chốt được danh sách, hoặc hiệp hội bị tạm đình chỉ trong lúc biểu quyết. Phiên bị hủy không có kết quả.
- Chưa chốt được danh sách thì AA thấy lý do và có nút chốt lại.

Hợp đồng: [voting-event-lifecycle.md](../../contracts/api/voting-event-lifecycle.md).

## 7. Sự kiện

```mermaid
stateDiagram-v2
    [*] --> DRAFT: Lưu nháp
    DRAFT --> PUBLISHED: Công bố, có hẹn giờ mở đăng ký
    DRAFT --> OPEN: Công bố, không hẹn giờ
    PUBLISHED --> OPEN: Đến giờ mở đăng ký (tự động)
    PUBLISHED --> CLOSED: Đến giờ bắt đầu mà chưa mở đăng ký
    OPEN --> CLOSED: Hết hạn đăng ký hoặc đến giờ bắt đầu (tự động), AA đóng sớm
    CLOSED --> COMPLETED: Hết giờ sự kiện (tự động)
    DRAFT --> CANCELLED: Hủy
    PUBLISHED --> CANCELLED: Hủy sự kiện miễn phí
    OPEN --> CANCELLED: Hủy sự kiện miễn phí
    CLOSED --> CANCELLED: Hủy sự kiện miễn phí
    PUBLISHED --> CANCELLING: Hủy sự kiện có phí
    OPEN --> CANCELLING: Hủy sự kiện có phí
    CLOSED --> CANCELLING: Hủy sự kiện có phí
    CANCELLING --> CANCELLED: Đã đối chiếu xong các hóa đơn (tự động)
```

| Trạng thái | Chữ trên Web | Ý nghĩa |
|---|---|---|
| `DRAFT` | Bản nháp | Chỉ hiệp hội thấy |
| `PUBLISHED` | Đã công bố | Hội viên thấy, chưa nhận đăng ký |
| `OPEN` | Đang nhận đăng ký | |
| `CLOSED` | Đã đóng đăng ký | Sự kiện sắp hoặc đang diễn ra |
| `COMPLETED` | Đã kết thúc | |
| `CANCELLING` | Đang hủy | Chỉ có ở sự kiện có phí, trong lúc đối chiếu hóa đơn |
| `CANCELLED` | Đã hủy | |

- Sau khi công bố không đổi được hình thức, phí và đối tượng. Đổi thời gian hoặc địa điểm thì người đăng ký được báo.
- Hủy sự kiện đã công bố phải có lý do. Đã bắt đầu và đã có người điểm danh thì không hủy được.
- Sự kiện có phí kết thúc trong lúc hiệp hội bị tạm đình chỉ mà chưa ai điểm danh thì chờ AA xác nhận ("Chờ xác nhận"): đã diễn ra, hoặc hủy.

### Đăng ký của một doanh nghiệp

```mermaid
stateDiagram-v2
    [*] --> CONFIRMED: Còn chỗ, miễn phí
    [*] --> PENDING_PAYMENT: Còn chỗ, có phí (giữ chỗ tối đa 15 phút)
    [*] --> WAITLISTED: Hết chỗ
    WAITLISTED --> CONFIRMED: Có chỗ trống, miễn phí
    WAITLISTED --> PENDING_PAYMENT: Có chỗ trống, có phí
    PENDING_PAYMENT --> CONFIRMED: Đã thanh toán
    PENDING_PAYMENT --> CANCELLED: Hết giờ giữ chỗ hoặc hủy
    WAITLISTED --> CANCELLED: Đóng đăng ký hoặc hủy
    CONFIRMED --> CANCELLED: Hủy trước giờ bắt đầu, hoặc sự kiện bị hủy
```

### Tiền của sự kiện bị hủy

BizConnect **không chuyển tiền trả lại**. Phí đã vào thẳng tài khoản của hiệp hội, nên hiệp hội tự chuyển khoản cho doanh nghiệp bên ngoài hệ thống, rồi vào mục Theo dõi hoàn phí để **ghi nhận** ngày và mã giao dịch. Doanh nghiệp được báo khi hiệp hội ghi nhận.

Hợp đồng: [voting-event-lifecycle.md](../../contracts/api/voting-event-lifecycle.md), [event-fee-pricing.md](../../contracts/api/event-fee-pricing.md).

## 8. Khi nào hội viên được báo

Mọi dòng dưới đây vào chuông và đẩy ra điện thoại Android đã bật nhận thông báo. Không gửi email.

| Việc xảy ra | Ai được báo | `topic_code` |
|---|---|---|
| Xuất bản tin | Mọi hội viên còn hiệu lực | `ARTICLE_PUBLISHED` |
| Gửi hoặc nhắc lại thông báo từ hiệp hội | Người nhận đã chọn; nhắc thì chỉ người chưa đọc | `ASSOCIATION_NOTICE` |
| Khảo sát đến giờ mở | Đối tượng khảo sát | `SURVEY_OPENED` |
| Còn một ngày là đóng khảo sát | Người chưa trả lời | `SURVEY_UPDATED` |
| Hủy khảo sát sau giờ mở | Đối tượng khảo sát, kèm lý do | `SURVEY_UPDATED` |
| Biểu quyết bắt đầu | Danh sách cử tri | `VOTING_OPENED` |
| Còn một ngày là đóng phiên | Người chưa bỏ phiếu | `VOTING_UPDATED` |
| Đóng sớm hoặc hủy phiên | Danh sách cử tri, kèm lý do. Hủy khi chưa chốt danh sách thì không ai được báo | `VOTING_UPDATED` |
| Công bố kết quả biểu quyết | Danh sách cử tri | `VOTING_RESULTS_PUBLISHED` |
| Công bố sự kiện | Hội viên còn hiệu lực. Nếu hẹn giờ mở đăng ký thì ghi rõ giờ mở | `EVENT_PUBLISHED` |
| Đăng ký sự kiện mở theo giờ hẹn | Hội viên còn hiệu lực, trừ người vừa được báo là đang mở | `EVENT_PUBLISHED` |
| Đăng ký, chỗ ngồi, lịch, điểm danh hoặc ghi nhận hoàn phí thay đổi; nhắc trước một ngày; hủy sự kiện | Người đăng ký liên quan | `EVENT_REGISTRATION_UPDATED` |

Nhắc trước một ngày chỉ gửi một lần, và chỉ khi khảo sát hoặc phiên kéo dài hơn một ngày.

Riêng sự kiện:

- **Đổi giờ bắt đầu:** được nhắc lại trước giờ mới một ngày. Nếu giờ mới còn không quá 24 tiếng thì thông báo đổi lịch thay cho lời nhắc. Sửa tiêu đề, mô tả thì không nhắc lại.
- **Thông báo gửi chậm** được kiểm tra lại ngay trước khi gửi:

| Lúc chuẩn bị gửi | Sự kiện mới, Đã mở đăng ký | Nhắc lịch |
|---|---|---|
| Sự kiện đã hủy, đang hủy, đã bắt đầu hoặc đã kết thúc | Bỏ | Bỏ |
| Đã đóng đăng ký | Bỏ | Vẫn gửi |
| Đã đổi giờ bắt đầu | Gửi theo giờ mới | Bỏ, sẽ nhắc theo giờ mới |
| Người nhận đã hủy đăng ký | Không xét | Bỏ người đó |

- **Thông báo cho người đăng ký** cũng được kiểm tra lại trước khi gửi:

| Thông báo | Chỉ gửi khi |
|---|---|
| Đổi lịch, đổi địa điểm, đổi liên kết họp | Chưa có lần đổi cùng loại nào mới hơn, sự kiện chưa hủy và chưa kết thúc, người nhận còn đăng ký |
| Có chỗ, vui lòng thanh toán | Đúng lần đăng ký đó vẫn chờ thanh toán và còn hạn giữ chỗ |
| Đã xác nhận đăng ký | Đúng lần đăng ký đó vẫn còn hiệu lực, sự kiện chưa hủy |
| Sự kiện chờ xác nhận (gửi AA) | AA chưa xác nhận hoặc hủy |

- Thông báo hủy sự kiện, hủy đăng ký, ghi nhận hoặc rút lại ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài) **luôn được gửi**, dù chậm, và ghi rõ thời điểm.
- Không đọc được dữ liệu để kiểm tra thì giữ thông báo và thử lại, không bỏ.

### Khi hiệp hội bị tạm đình chỉ hoặc đã đóng

Lúc này hội viên không mở được nội dung cộng đồng, nên tin **rủ hội viên vào làm gì đó** phải chờ; tin **báo việc đã xảy ra** thì vẫn đi.

| Loại thông báo | Tạm đình chỉ | Đã đóng |
|---|---|---|
| Tin tức mới; thông báo từ hiệp hội và nhắc đọc; mời khảo sát và nhắc hạn; kết quả biểu quyết; sự kiện mới, mở đăng ký, nhắc lịch, chờ thanh toán, đổi liên kết họp | Giữ lại. Hoạt động lại thì xét lại: còn đúng mới gửi, một lần | Bỏ hẳn |
| Mời và nhắc bỏ phiếu | Không gửi, kể cả khi hiệp hội đã hoạt động lại, vì phiên sẽ bị hủy | Bỏ hẳn |
| Hủy phiên, hủy khảo sát, hủy sự kiện, hủy đăng ký; xác nhận đăng ký; đổi giờ, địa điểm; ghi nhận hoặc rút lại ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài); điểm danh; sự kiện chờ xác nhận (gửi AA) | Vẫn gửi | Vẫn gửi |

- Hiệp hội đã đóng rồi mở lại thì các tin đã bỏ **không** gửi lại, kể cả khi đóng và mở lại chỉ cách nhau vài phút: tin đến hạn trước lần đóng gần nhất đều bị bỏ, tin đến hạn sau vẫn gửi. Ví dụ khảo sát hẹn giờ mở sau khi hiệp hội mở lại thì vẫn có lời mời. Bài viết và thông báo từ hiệp hội vẫn xem được trong ứng dụng.
- Hội viên rời hiệp hội trong lúc tin bị giữ thì không nhận tin dành cho hội viên nữa. Người đã đăng ký hoặc trả phí sự kiện vẫn nhận đủ tin về đăng ký và tiền của mình, dù còn là hội viên hay không.

Lời mời vào hiệp hội (`MEMBERSHIP_INVITATION`) không thuộc mục Cộng đồng nhưng cũng chỉ báo trên ứng dụng: xem [membership-lifecycle.md](../../contracts/api/membership-lifecycle.md).

## 9. Dành cho dev

- **Quy tắc chuyển trạng thái** nằm ở một chỗ cho mỗi loại: `ArticleRules`, `AssociationNoticeRules`, `SurveyRules`, `VotingSessionRules`, `EventRules`, `EventRegistrationRules` trong `BizConnect.CommunityEvent.Domain/Rules`. Muốn đổi luồng thì bắt đầu từ đây.
- **Việc chạy theo giờ** do các worker trong `BizConnect.CommunityEvent.Infrastructure/Messaging` làm: `CommunityLifecycleWorker` (biểu quyết và sự kiện, gồm hết giờ giữ chỗ và hoàn tất hủy sự kiện có phí), `SurveyLifecycleWorker`, `EventFeeWorker` (tạo hóa đơn và nhận kết quả thanh toán), `NoticeDeliveryWorker`, `ArticleAnnouncementWorker`, `EventAnnouncementWorker`.
- **Thông báo** được ghi vào outbox trong cùng transaction với việc xảy ra, rồi worker mới gửi sang Notification. Notification tạm hỏng thì gửi lại sau đến khi được. Notification chỉ nhận mỗi `eventId` một lần nên gửi lại không bị trùng.
- **Tin sự kiện** (`DispatchEventAnnouncementCommandHandler`) chốt danh sách người nhận thành từng nhóm tối đa 1.000 người trong outbox rồi mới gửi. Nhóm nào lỗi chỉ gửi lại nhóm đó, nên hội viên ra vào giữa chừng không làm sót hay trùng. Thông báo cho người đăng ký cũng chia nhóm 1.000 người. Thông báo cần còn đúng lúc gửi thì mang `EventNoticeCondition` và được `DispatchLifecycleNoticeCommandHandler` kiểm tra; thông báo không có điều kiện thì luôn được gửi.
- **Thêm một loại thông báo mới** cần: mã trong `InAppTopics` và CHECK `topic_code` của Notification (migration), `objectType` có đường dẫn trong `notification_routes.dart` của ứng dụng.
