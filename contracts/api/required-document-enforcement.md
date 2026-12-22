# Bắt buộc giấy tờ cho doanh nghiệp và hiệp hội đang hoạt động

Cập nhật 23/12/2026. Không có migration hay bảng mới; cột `severity` và `due_at` vẫn dùng, giá trị do hệ thống đặt.

## Quy tắc (BR65)

- Doanh nghiệp ACTIVE phải có mọi loại giấy tờ `RegistrationDocumentType` đang `ACTIVE`, `IsRequired` và `ForBusiness` trong hồ sơ đăng ký đã APPROVED hoặc hồ sơ xác minh lại đã APPROVED.
- Hiệp hội ACTIVE phải có mọi loại giấy tờ hiệp hội có `Required` (theo `RequiredForAssociation` của danh mục) trong các hồ sơ pháp lý đã APPROVED.
- Áp dụng cả với bản ghi tạo trước khi loại giấy tờ trở thành bắt buộc.

## Hai nhóm yêu cầu

Mỗi yêu cầu `REVERIFICATION` chỉ chứa một nhóm. `Severity` do hệ thống suy ra từ giấy tờ; API không nhận `severity` và `dueDays`.

| | `SUSPEND`: toàn bắt buộc | `NOTICE`: toàn không bắt buộc |
|---|---|---|
| Người mở | Hệ thống hoặc SA | SA |
| Hạn | 14 ngày | 14 ngày |
| Điều kiện gửi | Đủ mọi loại được yêu cầu | Ít nhất 1 tệp |
| Quá hạn khi còn chờ nộp | Đình chỉ, `SuspendedByCase=true`; vẫn nộp được | `CANCELLED`, ghi lý do; không đình chỉ, không nộp muộn được |
| Bị từ chối | Đình chỉ, mở yêu cầu mới 14 ngày | `REJECTED`; không đình chỉ |

- Trộn hai nhóm trả 400: `VERIFICATION_DOCUMENT_GROUPS_MIXED` (doanh nghiệp), `LEGAL_DOCUMENT_GROUPS_MIXED` (hiệp hội).
- Tải tệp hoặc gửi yêu cầu `NOTICE` đã quá hạn mà lượt kiểm tra chưa kịp đóng trả 409: `VERIFICATION_REQUEST_EXPIRED`, `LEGAL_REQUEST_EXPIRED`.
- Yêu cầu `SUBMITTED` không bao giờ quá hạn nộp. Hạn đúng thời điểm `DueAt` đã tính là quá hạn.
- Duyệt chỉ khôi phục khi `SuspendedByCase=true`, nên đình chỉ do SA không bao giờ được tự mở lại.
- Tối đa 10 loại bắt buộc cho mỗi bên; thêm nữa trả 409 `MANDATORY_DOCUMENT_TYPE_LIMIT`. Đếm trong khóa danh mục nên hai SA lưu cùng lúc cũng không vượt. Đã có hơn 10 thì vẫn dùng; mỗi yêu cầu đòi 10 loại, phần còn lại được đòi sau.
- Mọi thay đổi đọc lại dữ liệu trong khóa của doanh nghiệp/hiệp hội, nên nộp giấy tờ và lượt kiểm tra chạy cùng lúc thì chỉ một bên thắng.

Hệ thống tự sửa yêu cầu cũ hoặc yêu cầu lệch nhóm sau khi SA đổi danh mục, bất kể ai mở:

| Yêu cầu đang có | Xử lý |
|---|---|
| `SUSPEND`, chờ nộp, có loại không còn bắt buộc | Bỏ loại đó, ghi một dòng lịch sử có trạng thái trước và sau giống nhau, người thực hiện rỗng |
| `SUSPEND`, không còn loại bắt buộc nào | `CANCELLED`; khôi phục nếu `SuspendedByCase=true` |
| `SUSPEND`, `SUBMITTED`, `SuspendedByCase=true`, không còn loại bắt buộc nào | Khôi phục, hồ sơ vẫn chờ SA duyệt |
| `NOTICE`, chờ nộp, có loại đã thành bắt buộc | Đóng, mở yêu cầu `SUSPEND` mới hạn 14 ngày; tệp cũ ở lại yêu cầu đã đóng |
| `NOTICE`, chờ nộp, đã quá hạn | `CANCELLED` |

## Doanh nghiệp (company-membership-service)

`RequiredDocumentEnforcementWorker` chạy 1 phút sau khi khởi động rồi 10 phút một lần, gửi `EnforceRequiredDocumentsCommand`. SA lưu loại giấy tờ (tạo/sửa) đánh thức một lượt ngay (`RequiredDocumentEnforcementSignal`).

Mỗi lượt làm theo thứ tự:

1. Sửa các yêu cầu lệch nhóm hoặc `NOTICE` quá hạn theo bảng trên. Đóng vì quá hạn gửi outbox `company.verification_updated.v1` với `Action=EXPIRED`; đóng vì hết bắt buộc gửi `Action=CANCELLED`. Khôi phục doanh nghiệp thì kích hoạt cả các kỳ gói đã trả trong lúc đình chỉ.
2. Doanh nghiệp đã xác minh, ACTIVE, thiếu loại bắt buộc:
   - Chưa có yêu cầu mở: mở yêu cầu `SUSPEND`, `AWAITING_OWNER`, tối đa 10 loại còn thiếu, `OpenedByAccountId = Guid.Empty`; ghi lịch sử và outbox `Action=REQUESTED`.
   - Có yêu cầu `SUSPEND` chờ nộp: thêm loại còn thiếu, `DueAt` = max(hạn cũ, sau 14 ngày) nếu chưa đình chỉ. `DecisionReason` (lời nhắn của SA) giữ nguyên; câu của hệ thống là một dòng lịch sử riêng. Không có loại mới thì không đổi gì.
   - Có yêu cầu `NOTICE` chờ nộp: đóng và mở yêu cầu `SUSPEND` mới.
   - Có yêu cầu `SUBMITTED`: giữ nguyên; lượt sau quyết định sẽ đòi loại còn thiếu.
3. Yêu cầu `SUSPEND` còn `AWAITING_OWNER`, đã quá `DueAt`, chưa đình chỉ và doanh nghiệp đang ACTIVE: đặt `SUSPENDED` với lý do "Quá hạn bổ sung giấy tờ bắt buộc của nền tảng.", `SuspendedByCase=true`, outbox `company.status_changed.v1`. Áp dụng cả với yêu cầu do SA mở.

SA yêu cầu bổ sung (`request-more-info`) kèm `documentTypes`:

- Các loại bắt buộc đang có trong yêu cầu được giữ lại, cộng với các loại SA chọn. Kết quả phải cùng một nhóm. Tổng tối đa 10; vượt thì 400 `VERIFICATION_DOCUMENT_TYPES_LIMIT`, không lưu gì. Tệp đã nộp vẫn còn, chủ doanh nghiệp chỉ nộp phần mới.
- `documentTypes` là toàn bộ danh sách mong muốn: loại không bắt buộc nằm ngoài danh sách thì thôi được yêu cầu, còn tệp đã nộp và lịch sử vẫn giữ.
- Không gửi `documentTypes` (hoặc gửi danh sách rỗng) thì giữ danh sách cũ, trừ các loại đã hết bắt buộc trong một yêu cầu bắt buộc. Web chỉ gửi khi SA thật sự đổi danh sách.
- `Severity` tính lại theo danh sách mới, `DueAt` = sau 14 ngày. Yêu cầu không còn loại bắt buộc thì đình chỉ do chính nó được gỡ ngay.

## Hiệp hội (platform-tenant-service)

`AssociationDocumentEnforcementWorker` chạy 1 phút sau khi khởi động rồi 2 phút một lần, với từng hiệp hội ACTIVE hoặc SUSPENDED gửi `EnforceAssociationDocumentsCommand(tenantId)`:

1. Sửa hồ sơ lệch nhóm hoặc `NOTICE` quá hạn theo bảng ở mục "Hai nhóm yêu cầu". Yêu cầu `NOTICE` có loại không còn dùng cho hiệp hội thì bỏ loại đó. Bước này chạy cả khi hiệp hội đang SUSPENDED; các bước còn lại chỉ với hiệp hội ACTIVE.
2. `SUSPEND`, còn chờ hiệp hội (DRAFT/NEED_MORE_INFO), đã quá `DueAt` và chưa đình chỉ: tạm đình chỉ (lịch sử trạng thái không ghi tài khoản), `SuspendedByCase=true`, outbox `platform.tenant.status_changed.v1`.
3. Thiếu loại bắt buộc: mở yêu cầu mới, thêm vào yêu cầu `SUSPEND` đang chờ, hoặc thay yêu cầu `NOTICE` đang chờ, giống doanh nghiệp. Hồ sơ SUBMITTED giữ nguyên. Outbox `platform.association.verification.v1` (side AA).

Mỗi lượt làm một bước cho mỗi hiệp hội, nên thay đổi có thể cần đến khoảng 2 phút.

Danh mục đọc qua endpoint nội bộ mới của company-membership, bằng chứng nhận máy của Platform cho đúng một hiệp hội:

`GET /api/internal/association-document-types/{tenantId}`: scheme `PlatformServiceRead` (dùng chung với `tenant-usage`), scope `company.tenant-usage.read`, claim `platform.tenant` phải bằng `tenantId` (403 `TENANT_SCOPE_MISMATCH`). Trả cùng danh sách với `GET /api/association-document-types`. Không đọc được danh mục thì bỏ qua hiệp hội đó ở lần chạy này: không mở yêu cầu, không đình chỉ.

## Giao diện

- Web AA: trong thời gian ân hạn, đăng nhập hiện hộp thoại MSG86; sau đó thanh trên cùng có nút "Bổ sung hồ sơ · hạn dd/MM" (đỏ "Quá hạn bổ sung hồ sơ" khi quá hạn, di chuột xem đủ nội dung MSG86) mở trang Hồ sơ pháp lý — không còn banner đầu mỗi trang; ẩn ở chính trang Hồ sơ pháp lý. Khi bị đình chỉ, thanh trên cùng hiện nút "Tạm đình chỉ" (MSG87) có đường dẫn bổ sung hồ sơ pháp lý. Đang đình chỉ, AA chỉ thao tác được ở Hồ sơ pháp lý, Hỗ trợ và Tài khoản.
- Web AA: popup hiện lại trong cùng phiên khi danh sách loại được yêu cầu thay đổi; dữ liệu đọc lại mỗi lần chuyển trang.
- Mobile Business: popup "Cần bổ sung giấy tờ" mỗi lần đăng nhập/mở app, hiện lại khi yêu cầu thêm loại mới (kiểm tra cả lúc app quay lại từ nền), liệt kê tên giấy tờ; banner ở trang Doanh nghiệp giữ nguyên.

## Nhắc SA duyệt trong 7 ngày

Chỉ là cảnh báo cho SA: không có worker, không có cột mới, không tự quyết định.

| Hàng chờ | Endpoint, tham số `reviewOverdue=true` | Mốc tính |
|---|---|---|
| Hồ sơ đăng ký doanh nghiệp | `GET /company-membership/api/admin/business-registrations` | `lastSubmittedAt` (lần gửi gần nhất trong lịch sử; `submittedAt` là lần đầu) |
| Đổi thông tin, xác minh lại của doanh nghiệp | `GET /company-membership/api/admin/verification-cases` | `submittedAt` |
| Hồ sơ pháp lý hiệp hội | `GET /platform-tenant/api/admin/association-verifications` | `submittedAt` |
| Yêu cầu đổi thông tin hiệp hội | `GET /platform-tenant/api/admin/tenant-change-requests` | `submittedAt` |

- `reviewOverdue=true` chỉ trả hồ sơ đang `SUBMITTED` có lần nộp gần nhất sớm hơn hiện tại trừ 7 × 24 giờ. Đúng 7 ngày thì chưa quá hạn.
- Backend lọc và xếp trước khi phân trang: hồ sơ chờ SA đứng trước, chờ lâu nhất ở trên cùng.
- `overdue` (hạn nộp của doanh nghiệp/hiệp hội) và `reviewOverdue` (hạn duyệt của SA) là hai khái niệm khác nhau.
