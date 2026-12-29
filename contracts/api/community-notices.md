# Thông báo từ hiệp hội

Luồng tổng thể và sơ đồ: [Vòng đời cộng đồng](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md).

Gateway prefix `/community-event`. Khác tin tức (bài để đọc và lưu trữ), thông báo là tin ngắn hiệp hội cần **chắc chắn đúng hội viên nhận được**: chọn người nhận, biết ai đã đọc và nhắc lại người chưa đọc. Gửi bằng thông báo trong ứng dụng (topic `ASSOCIATION_NOTICE`, objectType `NOTICE`) và push do Notification sinh kèm; không chọn kênh, không gửi email.

## Quản trị hiệp hội (quyền `COMMUNITY_CONTENT_MANAGE`)

- `POST /api/tenants/{tenantId}/notices` body `{title, body, priority: NORMAL|IMPORTANT, audienceType: ALL_MEMBERS|MEMBERSHIP_PACKAGE|EXPIRING_MEMBERS, packageIds?, expiringWithinDays?}` → 201 `NoticeView`.
  - Tiêu đề 1–150 ký tự, nội dung 1–2000 ký tự (cho phép xuống dòng).
  - Đúng một kiểu người nhận: `MEMBERSHIP_PACKAGE` cần 1–50 gói khác nhau; `EXPIRING_MEMBERS` cần 1–90 ngày; trường không thuộc kiểu đã chọn phải trống. Sai → 400 `NOTICE_AUDIENCE_INVALID`. DB có CHECK tương ứng.
  - Thông báo ở trạng thái `SENDING`; worker lấy từng trang 100 doanh nghiệp từ Company Membership (`member-owner-accounts` với `packageIds` hoặc `expiringWithinDays`), gửi thông báo rồi chốt danh sách người nhận; trang cuối chuyển `SENT`. Danh sách người nhận cố định tại thời điểm gửi.
- `GET /api/tenants/{tenantId}/notices?page&pageSize` → `PageResult<NoticeView>`, mới nhất trước.
- `GET /api/tenants/{tenantId}/notices/{noticeId}` → `NoticeView`.
- `GET /api/tenants/{tenantId}/notices/{noticeId}/recipients?unreadOnly&page&pageSize` → `{companyId, companyName, accountId, deliveredAt, readAt}`; chưa đọc lên trước. Tên doanh nghiệp `null` khi dịch vụ hội viên không trả lời.
- `POST /api/tenants/{tenantId}/notices/{noticeId}/reminders` body `{version}` → `NoticeView`. Chỉ gửi lại cho người chưa đọc (tối đa 500 mỗi bước), tiêu đề `"Nhắc lại: …"`. Tối đa 3 lần, cách nhau ít nhất 24 giờ. Lỗi 400 với `code`: `NOTICE_NOT_SENT`, `NOTICE_NOTHING_TO_REMIND`, `NOTICE_REMINDER_LIMIT`, `NOTICE_REMINDER_TOO_SOON`; sai version → 409.

`NoticeView`: `{noticeId, tenantId, title, body, priority, audienceType, packageIds, expiringWithinDays, status, recipientCount, readCount, reminderCount, lastRemindedAt, reminderBlockedBy, createdAt, sentAt, version}`. `reminderBlockedBy` là mã lý do không nhắc được lúc này, `null` khi được phép.

## Hội viên

- `GET /api/tenants/{tenantId}/my-notices?page&pageSize` → `PageResult<MemberNoticeView>` `{noticeId, tenantId, title, body, priority, deliveredAt, readAt}`; thông báo quan trọng chưa đọc lên đầu, còn lại mới nhất trước.
- `GET /api/tenants/{tenantId}/my-notices/{noticeId}` → `MemberNoticeView`. Chỉ người nhận thấy; người khác nhận 404.
- `POST /api/tenants/{tenantId}/my-notices/{noticeId}/read` → 204. Chỉ lần mở đầu tiên được ghi. "Đọc tất cả" ở chuông thông báo không gọi API này, nên không được tính là đã đọc.

## DB và triển khai

- Community migration `20261107161039_AddAssociationNotices`: bảng `association_notices`, `association_notice_recipients` (khóa `(notice_id, account_id)`), CHECK priority/status/audience/counts, bật row-level security như các bảng hiệp hội khác.
- Notification migration `AllowAssociationNoticeTopic` (schema chung và schema hiệp hội): thêm `ASSOCIATION_NOTICE` vào CHECK `topic_code`; push xếp vào kênh Community.
- Outbox `CommunityNoticeSent` (theo trang) và `CommunityNoticeReminder` (theo khóa tài khoản). Thông báo đi trước khi ghi DB và dùng mã lô ổn định, nên bước thử lại không mất hay nhân đôi thông báo.
- Hiệp hội tạm đình chỉ: từ 22/12/2026, khi hiệp hội không hoạt động, worker giữ lại thông báo và lời nhắc đọc (outbox `FAILED`, `last_error = ASSOCIATION_NOT_ACTIVE`, 5 phút xét lại, không tính lần thử); hiệp hội `CLOSED` thì bỏ phần đẩy thông báo nhưng vẫn chốt danh sách người nhận, để thông báo còn trong `my-notices`, mở lại không gửi bù (so hạn gửi của tin với `lastClosedAt` mà Platform trả về). Không đọc được trạng thái hiệp hội thì thử lại. Bảng đầy đủ: [VONG-DOI-CONG-DONG.md](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md) mục 8.
