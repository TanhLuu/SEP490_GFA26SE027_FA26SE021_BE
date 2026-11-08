# Tin tức Hiệp hội

Gateway prefix `/community-event`. AA/Staff dùng quyền `COMMUNITY_CONTENT_READ` và `COMMUNITY_CONTENT_MANAGE`; Business đọc qua feed với tư cách hội viên được xác minh trực tiếp. Khách chỉ đọc bài PUBLIC đã xuất bản qua API public.

## Phạm vi hiển thị

Tin tức chỉ có `PUBLIC` (Công khai) và `MEMBERS_ONLY` (Trong hiệp hội). Bài nội bộ chỉ dành cho hội viên ACTIVE được xác minh tại đúng hiệp hội. Bài nháp/lưu trữ không có trong feed; API public chỉ đọc PUBLIC/PUBLISHED, kể cả khi tải tệp.
Request/response tin tức không còn `audiences`; không có bộ chọn doanh nghiệp, tài khoản hoặc gói hội viên. Bộ chọn đối tượng của khảo sát được giữ riêng.

## Soạn và quản lý

Giữ API articles hiện có: `GET/POST /api/tenants/{tenantId}/articles`, `GET/PUT /{articleId}`, `POST /{articleId}/publish`, `POST /{articleId}/archive`.

Request nội dung thêm `bodyFormat:TEXT|MARKDOWN` (mặc định TEXT), `coverObjectKey?:string|null`. Ảnh bìa phải trùng objectKey của ảnh trong media. Markdown hỗ trợ tiêu đề #/##/###, đậm **, nghiêng *, danh sách -, đánh số, bảng dùng |, liên kết HTTPS và ảnh `![mô tả](file:UUID)`. HTML không được thực thi; không tải ảnh từ URL ngoài.

- Sửa được DRAFT và PUBLISHED. Sửa bài đã đăng lưu lịch sử trước khi sửa; không phát lại thông báo. Bài ARCHIVED phải khôi phục trước.
- `POST /{articleId}/restore` body `{version}`: ARCHIVED → PUBLISHED, giữ PublishedAt, không gửi lại thông báo.
- `DELETE /{articleId}?version=N`: chỉ xóa DRAFT, 204.
- `GET /{articleId}/revisions?page=1`: tối đa 20 phiên bản trước mỗi trang, mới nhất trước. `{revisionId,version,savedAt,editedByAccountId}[]`, không tải nội dung tất cả phiên bản cùng lúc.
- `GET /{articleId}/revisions/{revisionId}`: metadata và `content:ArticleResponse` của một phiên bản, chỉ người có quyền quản lý/đọc tin tức hiệp hội.
- `GET /{articleId}/statistics`: `{uniqueReaders,lastReadAt}`. Không công khai danh sách tài khoản đọc.
- List/feed thêm `search` tối đa 200 ký tự (tìm tiêu đề), giữ publishedFrom,publishedTo,page,pageSize.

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

Worker dùng API S2S hiện có `GET /api/internal/community/tenants/{tenantId}/member-owner-accounts?page=1` → `{tenantId,accountIds,page,hasMore}`. Xác thực RSA Community, tenant trong token phải khớp. Notification dùng trust Community đã có, dedup event/page.

Worker chỉ xử lý sự kiện xuất bản mới có `notifyReaders=true`, không thông báo lại bài cũ khi nâng cấp. Mỗi giao dịch xử lý một trang người nhận, lưu công việc trang tiếp trong cùng transaction. Khi phụ thuộc lỗi, `outbox_messages.next_attempt_at` lưu lịch thử lại tăng dần; gửi lại dùng mã ổn định. Sửa/khôi phục không tạo thông báo xuất bản mới. Thông báo không chép nội dung bài riêng tư vào hộp thư.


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


## Thông báo rõ nội dung, công bố không thông báo, tỷ lệ đọc (07/11/2026)

- `POST /{articleId}/publish` body `{version, notifyMembers?: boolean = true}`. `notifyMembers=false` công bố bài mà không gửi thông báo (payload `notifyReaders=false`, worker bỏ qua). Lưu trữ/khôi phục bỏ qua trường này.
- Thông báo `ARTICLE_PUBLISHED` ghi rõ bài: tiêu đề `"Tin mới: {tiêu đề}"` (tối đa 300 ký tự), nội dung là tóm tắt của bài (tối đa 200 ký tự) hoặc câu mặc định khi bài không có tóm tắt. Không chép thân bài vào thông báo.
- `GET /{articleId}/statistics` → `{uniqueReaders,lastReadAt,memberCount}`; `memberCount` là số tài khoản chủ doanh nghiệp hội viên đang hoạt động (mẫu số tỷ lệ đọc), `null` khi dịch vụ hội viên không trả lời.
- API S2S `member-owner-accounts` trả thêm `companyIds` và `owners:[{companyId,accountId}]`, nhận thêm `expiringWithinDays` (1–90; chỉ hội viên có ngày kết thúc trong khoảng đó).
