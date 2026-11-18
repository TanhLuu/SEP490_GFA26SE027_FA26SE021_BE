# Cập nhật Tin tức – 15/10/2026

> Ghi chú 18/11/2026: quy tắc xóa bên dưới đã được cập nhật theo code hiện hành. Các kết quả triển khai/kiểm thử còn lại ghi nhận tại thời điểm 15/10; hợp đồng hiện hành xem [community-news.md](../contracts/api/community-news.md).

## Chức năng đã làm

**AA/nhân sự có quyền**, tại **Cộng đồng → Tin tức**:

- Soạn bài với tiêu đề, tóm tắt, danh mục và phạm vi xem. Thanh công cụ hỗ trợ tiêu đề, đậm/nghiêng, danh sách, bảng, liên kết; nội dung định dạng dùng Markdown giới hạn, có xem trước.
- Upload ảnh/tài liệu, chọn ảnh bìa và chèn ảnh vào nội dung. Mỗi bài tối đa 50 mục đính kèm; mỗi tệp tối đa 10 MiB.
- Lưu nháp, xuất bản, sửa cả bài đã đăng, lưu trữ, khôi phục và xóa vĩnh viễn bài ở mọi trạng thái. Sửa bài lưu phiên bản trước cùng tài khoản thực hiện; không tự gửi lại thông báo xuất bản.
- Xem thống kê số tài khoản đã đọc và thời điểm đọc gần nhất. Một tài khoản chỉ tính một lần trên cả Web/Mobile, không đếm khách chưa đăng nhập.
- Xem danh sách phiên bản và mở nội dung một phiên bản. Danh sách không tải toàn bộ nội dung lịch sử cùng lúc.
- Tìm theo tiêu đề, danh mục, khoảng ngày đăng; giữ lọc trạng thái/phạm vi. Có cảnh báo khi rời trang chưa lưu.

**Business trên Web và Android**:

- Tìm tin theo tiêu đề, danh mục và khoảng ngày đăng; phân trang trên server.
- Đọc nội dung định dạng, ảnh bìa, ảnh trong bài, mở video và tải tài liệu. Android dùng hộp thoại lưu tệp của hệ thống.
- Nhận thông báo trong ứng dụng và mở đúng bài, đúng tenant được ghi trong thông báo.
- Hội viên hết hạn hoặc không thuộc đối tượng nhận không được đọc bài riêng tư hay tải tệp của bài đó.

**Khách trên trang giới thiệu hiệp hội**: bấm tiêu đề tin để mở popup đọc bài công khai và tệp công khai. Không ghi lượt đọc cá nhân cho khách.

## Luồng hoạt động

AA soạn → tải ảnh/tài liệu → chọn phạm vi → xem trước → lưu nháp → xuất bản → hội viên phù hợp nhận thông báo → đọc/tải tài liệu.

Nháp và bài đã xuất bản được chỉnh sửa; bài lưu trữ cần khôi phục trước. Khôi phục giữ ngày xuất bản đầu tiên. Xóa vĩnh viễn áp dụng cho DRAFT, PUBLISHED và ARCHIVED, yêu cầu quyền quản lý đúng hiệp hội, version hiện tại và xác nhận thao tác trên Web.

Xóa bài sẽ xóa kèm metadata media, lượt đọc và các phiên bản lịch sử; nút/API Khôi phục không lấy lại được bài đã xóa. Tệp upload được giữ vì có thể được bản sao khác sử dụng. Thông báo đã gửi không bị thu hồi, nhưng liên kết cũ không mở lại được nội dung. Dùng Lưu trữ khi chỉ muốn ngừng hiển thị mà vẫn giữ dữ liệu để khôi phục.

Phạm vi vẫn gồm PUBLIC, MEMBERS_ONLY và TARGETED theo doanh nghiệp/gói hội viên. BE kiểm tra lại quyền đọc khi tải tệp, không dựa vào việc ẩn nút ở FE.

## BE và API

Community & Event sở hữu bài, tệp, phiên bản, lượt đọc và worker thông báo. Company cung cấp danh sách chủ doanh nghiệp là hội viên ACTIVE theo phạm vi; Notification lưu và phát thông báo qua cơ chế in-app hiện có. Không thêm email/FCM cho tin tức.

Các API mới:

- Upload/tải tệp nháp và tệp trong bài.
- Khôi phục bài lưu trữ; xóa vĩnh viễn bài ở mọi trạng thái theo version.
- Danh sách phiên bản, chi tiết phiên bản và thống kê đọc.
- Ghi nhận đã đọc; danh mục bài người gọi được phép xem.
- Chi tiết bài công khai và tệp công khai.
- Company: API nội bộ nhận visibility/targets và trả tài khoản nhận thông báo theo trang.

Contract đầy đủ: `contracts/api/community-news.md`, được đồng bộ sang `contracts/openapi/community-news.md` của Web và Mobile.

Thông báo được ghi outbox cùng việc xuất bản. Worker xử lý từng trang người nhận; lỗi dịch vụ có lịch thử lại và mã gửi ổn định. Không thông báo lại toàn bộ bài cũ khi nâng cấp. Sửa bài và khôi phục không phát sự kiện xuất bản mới.

## Database đã migration trên local

| Migration | Thay đổi |
| --- | --- |
| `20261015064250_CompleteAssociationNews` | Thêm `articles.body_format`, `articles.cover_object_key`; tạo `article_files`, `article_revisions`, `article_reads` và các khóa/index |
| `20261015070014_ArticleNotificationRetry` | Thêm `outbox_messages.next_attempt_at` và index phục vụ thử lại |

- `article_files`: tệp nhị phân, tên, MIME, tenant, người upload, thời điểm và dấu đã lưu vào bài.
- `article_revisions`: nội dung trước khi sửa, số phiên bản, tài khoản thực hiện và thời điểm.
- `article_reads`: khóa duy nhất bài/tài khoản, thời điểm đọc đầu và gần nhất; tải lại không tăng số người đọc.
- Hai bài cũ vẫn giữ nguyên, `body_format=TEXT`; không chuyển văn bản cũ thành HTML/Markdown ngoài ý muốn.
- Không reset DB, không xóa dữ liệu thật. Các bản ghi thử nghiệm đều rollback.

## Dọn logic cũ và bảo vệ dữ liệu

- Bỏ giới hạn chỉ sửa bản nháp; bỏ cách diễn đạt lưu trữ không thể hoàn tác.
- Thay giao diện chỉ lưu metadata ảnh/tệp bằng luồng upload/download thực tế.
- Tái sử dụng `article_media`, `article_audiences`, danh mục và quyền hiện có; không tạo nhóm quyền hay bảng tin tức song song.
- HTML/SVG và ảnh từ URL ngoài không được thực thi/tải tự động. Link hỗ trợ HTTPS.
- Kiểm tra chữ ký tệp, đuôi/MIME, kích thước ảnh và cấu trúc Office; ảnh tối đa 8.000 pixel mỗi chiều và 32 megapixel.
- Tệp mới phải thuộc đúng tenant và người upload; tệp chưa gửi không dùng URL công khai. Tệp bỏ dở được dọn sau một ngày; tệp từng lưu giữ để bảo toàn lịch sử.
- Không đụng đến bình chọn, khảo sát, thanh toán hay các thay đổi khác đang có trong workspace.

## Kiểm tra

| Phần | Kết quả |
| --- | --- |
| Community, Company, Notification | Build Release thành công, 0 error/0 warning |
| Community unit test | 45/45 |
| Company unit test | 113/113 |
| Notification unit test | 32/32 |
| Web | Typecheck, eslint, production build qua; toàn bộ 378 test qua. Sau chỉnh validation/MIME, 25 test liên quan cũng qua |
| Mobile | Analyze sạch, toàn bộ 160 test qua |
| PostgreSQL thật | 30 trường hợp qua; toàn bộ dữ liệu thử rollback |

Kiểm tra DB gồm upload, không đọc nháp, danh mục đúng phạm vi, chặn gắn tệp của người khác, đọc/tải tệp, hội viên hết hạn, sửa bài đã đăng, lịch sử, version cũ, tìm kiếm tiếng Việt không phân biệt hoa/thường, lưu trữ, khôi phục và xóa nháp. Dispatcher được kiểm tra với PostgreSQL thật và HTTP transport giả: lỗi → backoff → thử lại → trang kế → hoàn tất; không gửi thông báo thật.

Chưa chạy toàn bộ integration suite tạo database/container. Chưa kiểm thử thủ công qua Gateway/trình duyệt/thiết bị thật sau khi restart. APK debug chưa build được vì máy chưa có cấu hình Android SDK (`No Android SDK found`). Vite còn cảnh báo dung lượng chunk chung nhưng build thành công.

## Để dùng bản mới

Khởi động lại **Community & Event, Company & Membership, Notification**, tải lại Web và chạy lại ứng dụng Android. Dùng cấu hình Community → Company/Notification hiện có; không cần nhập thêm API key. Máy teammate cần cập nhật cả hai migration trước khi chạy code mới.

Chưa commit/push.
