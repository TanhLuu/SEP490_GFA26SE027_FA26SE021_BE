# Tin tức Hiệp hội

Luồng tổng thể và sơ đồ: [Vòng đời cộng đồng](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md).

Gateway prefix `/community-event`. AA/Staff dùng quyền `COMMUNITY_CONTENT_READ` và `COMMUNITY_CONTENT_MANAGE`; Business đọc qua feed với tư cách hội viên được xác minh trực tiếp. Khách chỉ đọc bài PUBLIC đã xuất bản qua API public.

## Phạm vi hiển thị

Tin tức chỉ có `PUBLIC` (Công khai) và `MEMBERS_ONLY` (Trong hiệp hội). Bài nội bộ chỉ dành cho hội viên ACTIVE được xác minh tại đúng hiệp hội. Bài nháp/lưu trữ không có trong feed; API public chỉ đọc PUBLIC/PUBLISHED, kể cả khi tải tệp.
Request/response tin tức không còn `audiences`; không có bộ chọn doanh nghiệp, tài khoản hoặc gói hội viên. Bộ chọn đối tượng của khảo sát được giữ riêng.

## Soạn và quản lý

Giữ API articles hiện có: `GET/POST /api/tenants/{tenantId}/articles`, `GET/PUT /{articleId}`, `POST /{articleId}/publish`, `POST /{articleId}/archive`.

Request nội dung thêm `bodyFormat:TEXT|MARKDOWN` (mặc định TEXT), `coverObjectKey?:string|null`. Ảnh bìa phải trùng objectKey của ảnh trong media. Markdown hỗ trợ tiêu đề #/##/###, đậm **, nghiêng *, danh sách -, đánh số, bảng dùng |, liên kết HTTPS và ảnh `![mô tả](file:UUID)`. HTML không được thực thi; không tải ảnh từ URL ngoài.

- Sửa được DRAFT, PUBLISHED và ARCHIVED; trạng thái giữ nguyên. Sửa bài đã đăng hoặc đã lưu trữ lưu lịch sử trước khi sửa; không phát lại thông báo. Bài ARCHIVED vẫn ẩn trong lúc sửa, hiển thị lại khi khôi phục.
- `POST /{articleId}/restore` body `{version}`: ARCHIVED → PUBLISHED với nội dung hiện tại, giữ PublishedAt, không gửi lại thông báo.
- `DELETE /{articleId}?version=N`: xóa vĩnh viễn bài ở trạng thái DRAFT, PUBLISHED hoặc ARCHIVED; yêu cầu quyền `COMMUNITY_CONTENT_MANAGE` của đúng hiệp hội và version hiện tại, trả 204. Xóa kèm metadata media, lượt đọc và các phiên bản lịch sử của bài; không thể lấy lại bằng API khôi phục.
- Tệp upload không bị xóa ngay vì bản sao có thể dùng chung; tiến trình dọn tệp xóa khi không còn bài hay phiên bản lịch sử nào tham chiếu (xem mục 20/12/2026). Thông báo đã gửi không bị thu hồi, nhưng liên kết tới bài đã xóa không mở lại được nội dung. Nếu chỉ muốn ngừng hiển thị và còn có thể khôi phục, dùng Lưu trữ thay vì Xóa vĩnh viễn.
- `GET /{articleId}/revisions?page=1`: tối đa 20 phiên bản trước mỗi trang, mới nhất trước. Từ 20/12/2026 trả `{items:[{revisionId,version,savedAt,editedByAccountId}],totalCount,page,pageSize}` (trước đó là mảng), không tải nội dung tất cả phiên bản cùng lúc.
- `GET /{articleId}/revisions/{revisionId}`: metadata và `content:ArticleResponse` của một phiên bản, chỉ người có quyền quản lý/đọc tin tức hiệp hội.
- `GET /{articleId}/statistics`: `{uniqueReaders,lastReadAt}`. Không công khai danh sách tài khoản đọc.
- List/feed thêm `search` tối đa 200 ký tự (tìm tiêu đề, không phân biệt dấu, hoa/thường, khoảng trắng), giữ publishedFrom,publishedTo,page,pageSize.

## Upload và tải file

- `POST /api/tenants/{tenantId}/articles/uploads`, multipart field `file`, tối đa 10 MiB, PNG/JPEG/WebP/PDF/DOCX/XLSX. Trả `{fileId,fileName,contentType,size,mediaType:IMAGE|FILE}`.
- Ảnh giới hạn 8.000 pixel mỗi chiều, 32 megapixel; không nhận SVG/HTML. Word/Excel kiểm tra cấu trúc ZIP, giới hạn giải nén và không nhận VBA. Tệp chưa được lưu vào bài sẽ dọn sau một ngày; tệp từng được lưu được giữ để bảo toàn lịch sử.
- Đưa file vào media bằng `{mediaType,fileName,objectKey:fileId,sortOrder}`. File mới phải do người soạn upload trong đúng tenant. Media cũ được giữ nguyên để tương thích.
- Quản lý tải file đã gắn: `GET /api/tenants/{tenantId}/articles/{articleId}/files/{fileId}`.
- File chưa lưu vào bài: `GET /api/tenants/{tenantId}/articles/uploads/{fileId}` chỉ người upload có quyền quản lý.
- Business: `GET /api/tenants/{tenantId}/content/feed/{articleId}/files/{fileId}`; luôn kiểm tra quyền đọc bài trước khi trả bytes.
- Khách: `GET /api/public/tenants/{tenantId}/articles/{articleId}`, và `/files/{fileId}`; chỉ PUBLIC/PUBLISHED. Không ghi lượt đọc ẩn danh.
- Danh sách khách: `GET /api/public/tenants/{tenantId}/articles?page=1&pageSize=9` trả `{items:[{articleId,title,summary,publishedAt,coverObjectKey}],totalCount,page,pageSize}`. Chỉ bài PUBLIC/PUBLISHED có ngày đăng trong đúng tenant; mới nhất trước và ArticleId phân định khi trùng ngày. Page từ 1 đến 1.000.000, pageSize từ 1 đến 30; sai giới hạn trả 400. Không trả nội dung đầy đủ hoặc thông tin người đọc trong danh sách.
- Landing công khai: `GET /api/public/tenants/{tenantId}/landing?events=0&articles=6` trả mỗi bài `{articleId,title,summary,publishedAt,coverObjectKey}`. `coverObjectKey` nullable; tải ảnh bìa qua API public `/articles/{articleId}/files/{fileId}` ở trên, không dùng URL upload quản trị. Bài không có ảnh bìa vẫn đọc được nội dung đầy đủ.
- Download trả binary + tên file, nosniff, no-store. Client dùng Gateway core API, không đưa bearer vào URL.

## Đọc và thông báo

`POST /api/tenants/{tenantId}/content/feed/{articleId}/read` → 204. Ghi duy nhất một tài khoản/bài; refresh không tăng uniqueReaders, Web/Mobile dùng chung bản ghi.

Lần xuất bản đầu phát sự kiện `CommunityArticlePublished` trong cùng transaction. Worker gửi topic `ARTICLE_PUBLISHED`, objectType `ARTICLE`, objectId articleId đến Business Owner của hội viên ACTIVE tại đúng hiệp hội. Bài công khai thông báo đến hội viên hiện có, không thông báo khách. Mở lại/sửa bài không gửi lại.

Hiệp hội tạm đình chỉ: từ 22/12/2026, khi hiệp hội không hoạt động, worker giữ lại thông báo tin mới (outbox `FAILED`, `last_error = ASSOCIATION_NOT_ACTIVE`, 5 phút xét lại, không tính lần thử); hiệp hội `CLOSED` thì bỏ thông báo, bài viết giữ nguyên, mở lại không gửi bù (so hạn gửi của tin với `lastClosedAt` mà Platform trả về). Không đọc được trạng thái hiệp hội thì thử lại. Bảng đầy đủ: [VONG-DOI-CONG-DONG.md](../../docs/nghiep-vu/VONG-DOI-CONG-DONG.md) mục 8.

Worker dùng API S2S hiện có `GET /api/internal/community/tenants/{tenantId}/member-owner-accounts?page=1` → `{tenantId,accountIds,page,hasMore}`. Xác thực RSA Community, tenant trong token phải khớp. Notification dùng trust Community đã có, dedup event/page.

Xuất bản luôn tạo công việc thông báo trong cùng transaction với bài viết. Payload `CommunityArticlePublished` mới dùng phiên bản 2, không có lựa chọn `notifyReaders`. Mỗi giao dịch worker xử lý một trang người nhận, lưu công việc trang tiếp trong cùng transaction. Khi phụ thuộc lỗi, `outbox_messages.next_attempt_at` lưu lịch thử lại tăng dần; gửi lại dùng mã ổn định. Sửa/khôi phục không tạo thông báo xuất bản mới. Thông báo không chép thân bài riêng tư vào hộp thư.


## Business: danh sách tin tức (17/10/2026)

`ArticleSummary` bổ sung `coverObjectKey` nullable từ trường đã có trên Article, không thay schema. Web dùng endpoint file có sẵn `/api/tenants/{tenant}/content/feed/{article}/files/{objectKey}` để tải ảnh sau xác thực; không dựng URL storage công khai hoặc tải detail cho từng thẻ tin. Không có ảnh thì thẻ chỉ hiện nội dung. Bộ lọc ngày Web dùng đầu/cuối ngày theo múi giờ máy người dùng, gửi ISO UTC cho API.


## Bỏ danh mục tin tức (24/10/2026)

Tin tức không còn phân loại theo danh mục. AA/Staff vẫn tạo, sửa, xuất bản, lưu trữ, khôi phục và xem lịch sử bài viết theo quyền hiện có. Business Web/Mobile giữ tìm tiêu đề và lọc ngày đăng; bài công khai trên subdomain giữ nguyên luồng đọc.

- Xóa API quản lý `/api/tenants/{tenantId}/content/categories` và API `/api/tenants/{tenantId}/content/feed/categories` (404).
- `ArticleWriteRequest` không còn `categoryId`; `ArticleResponse` không còn `category`; `ArticleSummary` không còn `categoryId`, `categoryName`; `ContentQuery` không còn bộ lọc `categoryId`.
- Migration Community `20261024124929_RemoveNewsCategories` xóa FK/index liên quan, cột `articles.category_id` và bảng `content_categories`. Không xóa bài, media, file, lượt đọc, bản lịch sử hoặc thông báo.
- Snapshot JSON lịch sử cũ có thể còn trường `Category`; vẫn đọc được nội dung với hợp đồng mới và không trả danh mục trong response. Không sửa/xóa nội dung lịch sử cũ.
- Community dùng cùng chuỗi EF migration cho `public` và các schema `t_<tenantId>`. Máy đã có schema riêng phải áp migration dùng chung rồi chạy `tenant-schemas upgrade` trước khi khởi động service mới. Schema tạo mới tự áp migration này.
- `Down` chỉ dựng lại cấu trúc danh mục rỗng và RLS; không phục hồi tên danh mục hoặc liên kết đã xóa.


## Xuất bản tự thông báo và tỷ lệ đọc (18/11/2026)

- `POST /{articleId}/publish` body `{version}`. Xuất bản luôn tự gửi thông báo tới chủ doanh nghiệp hội viên đủ điều kiện; client không có lựa chọn tắt. Trường `notifyMembers` cũ không còn trong DTO và không thể tắt thông báo nếu client cũ vẫn gửi.
- Thông báo `ARTICLE_PUBLISHED` ghi rõ bài: tiêu đề `"Tin mới: {tiêu đề}"` (tối đa 300 ký tự), nội dung là tóm tắt của bài (tối đa 200 ký tự) hoặc câu mặc định khi bài không có tóm tắt. Không chép thân bài vào thông báo.
- `GET /{articleId}/statistics` → `{uniqueReaders,lastReadAt}`. `memberCount` (mẫu số tỷ lệ đọc) đã bỏ từ 20/12/2026.
- API S2S `member-owner-accounts` trả thêm `companyIds` và `owners:[{companyId,accountId}]`, nhận thêm `expiringWithinDays` (1–90; chỉ hội viên có ngày kết thúc trong khoảng đó).

### Nâng cấp hàng đợi cũ

Migration `20261118003000_RetireLegacyQuietArticleAnnouncements` đóng các sự kiện v1 PENDING/FAILED có `notifyReaders=false` hoặc thiếu cờ trước khi worker bỏ điều kiện opt-in. Trạng thái outbox PUBLISHED kèm `last_error=LEGACY_ARTICLE_ANNOUNCEMENT_SKIPPED` có nghĩa công việc cũ được đóng **không gửi**, không phải xác nhận đã gửi push. Giữ payload, mã sự kiện và lịch sử gốc; không phát lại bài cũ, không đổi sự kiện thông báo độc lập.

Dừng Community/worker, backup và áp migration public cùng `tenant-schemas upgrade` trước khi chạy bản mới. Schema tạo mới dùng cùng migration. Down giữ công việc cũ đã đóng và thêm marker tương thích cho công việc v2 đang chờ để worker cũ tiếp tục xử lý; không mở lại công việc đã bỏ qua.

Thông báo trong ứng dụng và push Android sử dụng pipeline Notification hiện có. Bài xuất bản không chờ FCM gửi thành công; nếu dịch vụ gửi lỗi, công việc được thử lại. Mục Thông báo hiệp hội (`ASSOCIATION_NOTICE`) giữ nguyên.

## Sắp xếp, tìm kiếm, thống kê và sửa bài lưu trữ (20/12/2026)

- Feed của doanh nghiệp (`GET /content/feed`) sắp xếp theo `publishedAt` mới nhất, `articleId` phân định khi trùng; bài soạn từ lâu mới đăng vẫn đứng đầu, thống nhất với trang công khai. Danh sách quản lý (`GET /articles`) giữ thứ tự `createdAt` mới nhất.
- `search` (list và feed) tìm trong tiêu đề, không phân biệt dấu tiếng Việt (Đ/đ tính là d), chữ hoa/thường và mọi khoảng trắng: "hoa binh", "HÒA   bình" đều tìm thấy "Hội nghị Hòa Bình". Lọc trong SQL trước khi đếm và phân trang, cùng cách với danh bạ hiệp hội.
- `GET /{articleId}/statistics` chỉ trả `{uniqueReaders,lastReadAt}`; bỏ `memberCount` và tỷ lệ đọc vì người đọc (mọi tài khoản được phép mở bài) không cùng nhóm với số chủ doanh nghiệp hội viên hiện tại. Web hiện "N tài khoản đã đọc".
- `PUT /{articleId}` nhận cả bài `ARCHIVED`; sửa không đổi trạng thái, vẫn lưu lịch sử và không gửi thông báo. Bài lưu trữ vẫn ẩn với hội viên tới khi `restore`, lúc đó hiển thị nội dung hiện tại.
- Dọn tệp (mỗi giờ, tệp tạo trước hơn 1 ngày): xóa tệp không còn bài nào gắn (bản sao dùng chung tệp với bài gốc nên vẫn giữ) và không còn phiên bản lịch sử nào liệt kê. Gồm tệp tải lên không dùng và tệp của bài đã xóa vĩnh viễn. Không đổi schema.
- Mobile: ghi nhận lượt đọc thất bại do mất mạng hoặc lỗi máy chủ được giữ trong phiên và gửi lại cùng lần ghi nhận kế tiếp thành công hoặc khi ứng dụng trở lại foreground; lượt bị từ chối (bài đã xóa, mất quyền) bỏ qua. Không làm gián đoạn việc đọc, không hiện lỗi. Backend tính mỗi tài khoản một lần nên gửi lại an toàn.

## Popup soạn tin, ảnh của bài và lịch sử phiên bản (20/12/2026)

- Popup Chèn ảnh, Thêm bảng: nút Hủy/Chèn nằm ở chân popup, luôn thấy khi danh sách ảnh hoặc bảng dài. Tải ảnh mới và chọn ảnh có sẵn đều chỉ chọn ảnh; bấm Chèn ảnh mới đặt vào vị trí con trỏ. Popup Thêm bảng chỉ dùng để thêm; sửa bảng trực tiếp trong trình soạn thảo.
- Popup Chèn ảnh, Thêm bảng, Thêm liên kết, Thêm/Sửa video không đóng khi bấm ra ngoài; đóng bằng Hủy, nút X hoặc Esc.
- Ảnh được lưu cùng bài khi nằm trong nội dung, là ảnh bìa, hoặc là ảnh đính kèm riêng đã có từ trước (bài cũ). Sửa tiêu đề hay phần khác không làm mất ảnh đính kèm riêng; ảnh vừa tải mà chưa chèn không được lưu. Mỗi bài tối đa 10 tệp (ảnh bìa, ảnh trong nội dung, ảnh đính kèm riêng và tài liệu). Dùng lại cùng một ảnh trong bài không tạo thêm tệp. Liên kết video không chiếm suất tệp. Tổng số mục gồm cả liên kết vẫn tối đa 50. Bài cũ vượt giới hạn vẫn đọc và lưu trữ được, cần gỡ bớt trước khi lưu, sao chép, xuất bản hoặc khôi phục.
- Trong popup Chèn ảnh, chỉ gỡ ảnh khỏi bản soạn khi người dùng xác nhận. Hủy, đóng bằng nút X hoặc Esc giữ nguyên bản soạn. Tệp vừa tải chưa được sử dụng không được lưu cùng bài.
- Ảnh bìa hiện một lần ở đầu bài; nếu cùng ảnh có trong nội dung thì không lặp lại, trên Web quản trị/xem trước, trang công khai và Mobile.
- `GET /{articleId}/revisions/{revisionId}/files/{fileId}` (mới): tải ảnh/tệp mà phiên bản liệt kê, kể cả tệp đã gỡ ở lần sửa sau; cùng quyền với đọc phiên bản, tệp không có trong `media` của phiên bản trả 404. Popup Lịch sử chỉnh sửa hiện tiêu đề, trạng thái, phạm vi, tóm tắt, ảnh bìa, nội dung có ảnh và tệp đính kèm của phiên bản (chỉ đọc, chưa có khôi phục phiên bản).
- Thống kê: lượt đọc chỉ được ghi nhận khi doanh nghiệp mở bài trên ứng dụng di động; Web không gọi API ghi nhận.
