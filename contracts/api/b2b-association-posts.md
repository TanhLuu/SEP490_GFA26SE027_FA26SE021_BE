# Giao thương B2B trong hiệp hội

Luồng chính: Business đăng bài **Muốn Mua / Muốn Bán** → nhận gợi ý → Business khác gửi lời mời → bên nhận chấp nhận hoặc từ chối → trao đổi trực tiếp và đặt lịch hẹn. AA chỉ quản lý quyền sử dụng qua gói hội viên và xem thống kê; không đăng bài hoặc quyết định kết nối thay doanh nghiệp.

## Bài đăng và phạm vi

- Gateway prefix: `/b2b-networking`. Các đường dẫn bên dưới là đường dẫn tại service.
- Tạo/sửa bài: `/api/companies/{companyId}/b2b/needs`. Payload gồm `title`, `description`, `needType` (`BUY`/`SELL`), `associationScopeTenantIds`, thông tin giao dịch `trade` tùy chọn. Sửa phải gửi `expectedVersion`.
- Bắt buộc chọn ít nhất một hiệp hội mà doanh nghiệp là hội viên ACTIVE. Bài đăng không có lựa chọn công khai, liên hiệp hội hoặc riêng tư; trường `visibility` đã bị loại bỏ và bị từ chối nếu vẫn gửi.
- Danh sách/chi tiết để khám phá: `/api/tenants/{tenantId}/b2b/needs[/{businessNeedId}]`. BE kiểm tra bài ACTIVE, có scope đúng hiệp hội, cả tác giả và người xem đều là doanh nghiệp ACTIVE với tư cách hội viên ACTIVE trong hiệp hội đó. Không biết ID là có quyền đọc.
- Chủ bài xem được bản nháp và quản lý bài qua đường dẫn company của chính mình.
- Bài có bốn trạng thái DRAFT, ACTIVE, PAUSED, CLOSED. Chủ bài công bố, tạm ẩn hoặc đóng. Bài ACTIVE/PAUSED tự đóng khi hết hạn hiển thị: chủ bài chọn ngày kết thúc, không chọn thì mặc định 30 ngày kể từ lúc công bố (hằng số `BusinessNeed.DefaultLifetimeDays`); chủ bài có thể gia hạn. Thời gian giao hàng chỉ là thông tin giao dịch; không quyết định hiển thị bài. Tạm ẩn/đóng vẫn trả hạn mức qua cơ chế hiện tại.

- Hai doanh nghiệp đã chặn nhau theo một trong hai chiều sẽ không thấy bài của nhau khi tìm kiếm hoặc mở chi tiết. Bộ lọc chạy trước khi phân trang. Chi tiết bài có thể trả thêm `connection` với `connectionId`, `status`, `isIncoming`, `version` và `retryAt` nếu đang trong thời gian chờ gửi lại. Mobile giữ `tenantId` của nguồn khi mở bài và hồ sơ.
- Khi đồng bộ việc rời hội hoặc chấm dứt tư cách, hệ thống gỡ phạm vi hiệp hội tương ứng khỏi bài chưa đóng và gửi yêu cầu trả hạn mức của bài đang hoạt động qua outbox. Bài đang hoạt động mất phạm vi cuối cùng chuyển sang PAUSED. Gia nhập lại không tự khôi phục phạm vi cũ. Việc tạm ngưng hội viên không xóa phạm vi. Company gửi mốc rời hội gần nhất qua trường gRPC tùy chọn `last_cancelled_at`. Nếu lần đồng bộ kế tiếp hội viên đã trở lại, chỉ gỡ phạm vi được thêm trước hoặc đúng mốc này.

## Gợi ý

- Chỉ trả gợi ý có căn cứ từ các phiên bản bài hiện hành, còn hiệu lực, ngược chiều mua bán và cùng phạm vi hiệp hội. Ẩn đối tác trên một bài của tôi áp dụng cho bài đó ở mọi hiệp hội, không ẩn gợi ý ở chiều ngược lại.

- Gợi ý và nội dung đưa vào AI chỉ lấy trong hiệp hội tương ứng, không gồm tin nhắn, lịch hẹn hay tài liệu riêng.
- Chỉ ghép bài ngược chiều BUY ↔ SELL đang hoạt động trong cùng hiệp hội. Lọc danh mục đã biết và dùng model xác minh mặt hàng/dịch vụ trước khi xếp hạng; không có cặp phù hợp thì trả danh sách rỗng.
- Loại tác giả, doanh nghiệp bị chặn và gợi ý đã ẩn. BE kiểm tra lại kết quả AI trước khi trả về và khi đọc danh sách đã lưu.
- Giao diện hiển thị **thứ hạng**, không đổi điểm lexical/cosine thành phần trăm phù hợp hoặc cam kết thành công.
- Danh sách lưu sẵn được worker cập nhật; thay đổi điều kiện ghép BUY/SELL dùng chung cách tính phiên bản với worker để tránh làm mới lặp lại khi dữ liệu không đổi.
- Kết quả từ thuật toán cũ chưa xác minh sản phẩm được ẩn và trả `PENDING` trong lúc worker tính lại; danh sách đã xác minh nhưng không có đối tác là `READY` với `items: []`.

## Kết nối và lịch hẹn

Prefix company: `/api/companies/{companyId}/b2b`.

| API | Quy tắc |
| --- | --- |
| `GET /connections?status=&direction=&page=&pageSize=` | Chỉ kết nối của doanh nghiệp; `direction` là `INCOMING`/`OUTGOING`. Lọc trước khi phân trang. Danh sách bao gồm các hiệp hội của doanh nghiệp; tên hai bên có trong response. |
| `POST /connections` | Xác minh hai doanh nghiệp đủ điều kiện trong `tenantId`; gửi mới hoặc gửi lại cặp đã DECLINED/CLOSED/CANCELLED sau thời gian chờ. Gửi lại không xóa lịch sử và phải được đối tác chấp nhận lại. |
| `POST /connections/{id}/accept`, `/decline` | Chỉ bên nhận lời mời PENDING; gửi `expectedVersion`. |
| `POST /connections/{id}/withdraw` | Chỉ bên gửi lời mời PENDING; chuyển CANCELLED. |
| `POST /connections/{id}/block` | Ghi `blockedByCompanyId`; hai bên không gửi lại khi còn BLOCKED. |
| `POST /connections/{id}/unblock` | Chỉ bên chặn; chuyển CLOSED và giữ cuộc trò chuyện cũ để xem lại. Muốn nhắn lại cần gửi và chấp nhận lời mời mới. |
| `GET /connections/{connectionId}/participants` | Chỉ bên tham gia kết nối CONNECTED; trả người đại diện của đối tác đã được IAM xác minh (`companyId`, `accountId`, `displayName`). Không suy ra từ lịch sử/tin nhắn. |

Các thao tác thay đổi trạng thái dùng phiên bản hiện tại; phiên bản cũ trả 409. `Networking:RetryCooldownSeconds` mặc định 86.400 giây, cấu hình từ 1 đến 604.800 giây. Mỗi lần gửi lại là một lượt yêu cầu mới theo hạn mức gói.

Kết nối được chấp nhận lại mở lại cuộc trò chuyện cũ, giữ tin nhắn và lịch sử. Từ chối lịch hẹn hủy đề xuất; đề xuất chưa xác nhận quá giờ bắt đầu tự chuyển CANCELLED với lịch sử EXPIRED. Không tự đánh dấu cuộc hẹn đã diễn ra. Sau giờ bắt đầu, BE không nhận phản hồi chấp nhận/từ chối nữa.

## Thông báo và cấu hình

- B2B ghi outbox cùng giao dịch nghiệp vụ. Dispatcher claim bằng lease, gửi ngoài transaction, thử lại có giới hạn; Notification chống trùng bằng event ID.
- Các topic: `B2B_CONNECTION_UPDATED`, `B2B_MESSAGE`, `B2B_MEETING_UPDATED`, `B2B_INTRODUCTION`. Nội dung không chứa tin nhắn riêng, URL họp hay hồ sơ doanh nghiệp.
- Dùng in-app/SignalR và FCM Mobile hiện có. Các topic này không tự gửi email.
- Cấu hình B2B: `NotificationInApp:BaseUrl`, `KeyId`, `Credential`. Notification lưu khóa tương ứng tại `B2BInternalNotification:Credentials:{KeyId}`. Dùng secret store hoặc biến môi trường; không ghi credential vào Git.
- Local: chạy `deploy/local-dev/Configure-LocalDevelopment.ps1` từ BE để cấp cấu hình/trust, rồi khởi động các service như bình thường. API tra người đại diện dùng trust B2B → IAM hiện có.

## DB và seed

Migration `20261017074438_AssociationOnlyBusinessPostsAndDelivery` bỏ `BusinessNeed.Visibility`, thêm `Connection.BlockedByCompanyId` và ba cột claim/retry trong `OutboxMessage`. Bài cũ PRIVATE hoặc không có scope hội viên hợp lệ được đưa về DRAFT; không tự mở rộng quyền đọc. Giữ bài đăng, scope, lịch sử và tin nhắn; chỉ bỏ cache gợi ý của phạm vi cũ không còn áp dụng. Migration lịch sử được giữ nguyên. Downgrade không khôi phục giá trị visibility cũ; cần bản sao lưu nếu phải phục hồi dữ liệu nguyên trạng.

Bộ seed `tools/development/demo_seed` tạo bài BUY/SELL có scope hiệp hội qua API.
