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
| Người mở | Hệ thống hoặc SA | SA, hoặc chính doanh nghiệp/hiệp hội (tự bổ sung) |
| Hạn | 14 ngày | 14 ngày |
| Điều kiện gửi | Đủ mọi loại được yêu cầu | Ít nhất 1 tệp |
| Quá hạn khi còn chờ nộp | Đình chỉ, `SuspendedByCase=true`; vẫn nộp được | `CANCELLED`, ghi lý do; không đình chỉ, không nộp muộn được |
| Bị từ chối | Đình chỉ, mở yêu cầu mới 14 ngày | `REJECTED`; không đình chỉ |

- Trộn hai nhóm trả 400: `VERIFICATION_DOCUMENT_GROUPS_MIXED` (doanh nghiệp), `LEGAL_DOCUMENT_GROUPS_MIXED` (hiệp hội).
- Tải tệp hoặc gửi yêu cầu `NOTICE` đã quá hạn mà lượt kiểm tra chưa kịp đóng trả 409: `VERIFICATION_REQUEST_EXPIRED`, `LEGAL_REQUEST_EXPIRED`.
- Yêu cầu `SUBMITTED` không bao giờ quá hạn nộp. Hạn đúng thời điểm `DueAt` đã tính là quá hạn.
- Gửi yêu cầu `SUSPEND` khi `now >= DueAt` mà lượt kiểm tra chưa kịp đình chỉ: vẫn nhận (200, `SUBMITTED`) và đình chỉ ngay trong cùng giao dịch, cùng lý do, `SuspendedByCase=true` và outbox như lượt kiểm tra (dùng chung `SuspendOverdueAsync`, `SuspendOverdue`). Không đình chỉ khi bên nộp không còn ACTIVE hoặc mọi loại được yêu cầu đã hết bắt buộc. Gửi thất bại (thiếu giấy tờ, sai phiên bản) thì không lưu gì.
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
2. Yêu cầu `SUSPEND` còn `AWAITING_OWNER`, đã quá `DueAt`, chưa đình chỉ và doanh nghiệp đang ACTIVE: đặt `SUSPENDED` với lý do "Quá hạn bổ sung giấy tờ bắt buộc của nền tảng.", `SuspendedByCase=true`, outbox `company.status_changed.v1`. Áp dụng cả với yêu cầu do SA mở. Bước này chạy trước bước 3 để loại bắt buộc mới không kéo dài một nghĩa vụ đã quá hạn.
3. Doanh nghiệp đã xác minh, ACTIVE, thiếu loại bắt buộc:
   - Chưa có yêu cầu mở: mở yêu cầu `SUSPEND`, `AWAITING_OWNER`, tối đa 10 loại còn thiếu, `OpenedByAccountId = Guid.Empty`; ghi lịch sử và outbox `Action=REQUESTED`.
   - Có yêu cầu `SUSPEND` chờ nộp, chưa quá hạn: thêm loại còn thiếu, `DueAt` = max(hạn cũ, sau 14 ngày) nếu chưa đình chỉ. `DecisionReason` (lời nhắn của SA) giữ nguyên; câu của hệ thống là một dòng lịch sử riêng. Không có loại mới thì không đổi gì.
   - Có yêu cầu `NOTICE` chờ nộp: đóng và mở yêu cầu `SUSPEND` mới.
   - Có yêu cầu `SUBMITTED`: giữ nguyên; lượt sau quyết định sẽ đòi loại còn thiếu.

SA yêu cầu bổ sung (`request-more-info`) kèm `documentTypes`:

- Các loại bắt buộc đang có trong yêu cầu được giữ lại, cộng với các loại SA chọn. Kết quả phải cùng một nhóm. Tổng tối đa 10; vượt thì 400 `VERIFICATION_DOCUMENT_TYPES_LIMIT`, không lưu gì. Tệp đã nộp vẫn còn, chủ doanh nghiệp chỉ nộp phần mới.
- `documentTypes` là toàn bộ danh sách mong muốn: loại không bắt buộc nằm ngoài danh sách thì thôi được yêu cầu, còn tệp đã nộp và lịch sử vẫn giữ.
- Không gửi `documentTypes` (hoặc gửi danh sách rỗng) thì giữ danh sách cũ, trừ các loại đã hết bắt buộc trong một yêu cầu bắt buộc. Web chỉ gửi khi SA thật sự đổi danh sách.
- `Severity` tính lại theo danh sách mới, `DueAt` = sau 14 ngày. Yêu cầu không còn loại bắt buộc thì đình chỉ do chính nó được gỡ ngay.

## Hiệp hội (platform-tenant-service)

`AssociationDocumentEnforcementWorker` chạy 1 phút sau khi khởi động rồi 2 phút một lần, với từng hiệp hội ACTIVE hoặc SUSPENDED gửi `EnforceAssociationDocumentsCommand(tenantId)`:

1. Sửa hồ sơ lệch nhóm hoặc `NOTICE` quá hạn theo bảng ở mục "Hai nhóm yêu cầu". Yêu cầu `NOTICE` có loại không còn dùng cho hiệp hội thì bỏ loại đó. Bước này chạy cả khi hiệp hội đang SUSPENDED; các bước còn lại chỉ với hiệp hội ACTIVE.
2. `SUSPEND`, còn chờ hiệp hội (DRAFT/NEED_MORE_INFO), đã quá `DueAt` và chưa đình chỉ: tạm đình chỉ (lịch sử trạng thái không ghi tài khoản), `SuspendedByCase=true`, outbox `platform.tenant.status_changed.v1`.
3. Thiếu loại bắt buộc: mở yêu cầu mới, thêm vào yêu cầu `SUSPEND` đang chờ, hoặc thay yêu cầu `NOTICE` đang chờ, giống doanh nghiệp. Hạn được kiểm tra lại trong khóa: vừa quá hạn thì đình chỉ như bước 2, không cộng thêm ngày. Hồ sơ SUBMITTED giữ nguyên. Outbox `platform.association.verification.v1` (side AA).

Mỗi lượt làm một bước cho mỗi hiệp hội, nên thay đổi có thể cần đến khoảng 2 phút.

Danh mục đọc qua endpoint nội bộ mới của company-membership, bằng chứng nhận máy của Platform cho đúng một hiệp hội:

`GET /api/internal/association-document-types/{tenantId}`: scheme `PlatformServiceRead` (dùng chung với `tenant-usage`), scope `company.tenant-usage.read`, claim `platform.tenant` phải bằng `tenantId` (403 `TENANT_SCOPE_MISMATCH`). Trả cùng danh sách với `GET /api/association-document-types`. Không đọc được danh mục thì bỏ qua hiệp hội đó ở lần chạy này: không mở yêu cầu, không đình chỉ.

## Hậu quả của thao tác SA

Backend là nơi duy nhất tính hậu quả, từ danh mục hiện tại, trạng thái hồ sơ và nguồn đình chỉ. Mỗi hậu quả gồm `{standing, next, code}`, `code` = `standing/next`.

| `standing` | Nghĩa |
|---|---|
| `UNCHANGED` | Đang hoạt động, vẫn hoạt động |
| `NOT_ACTIVATED` | Chỉ hiệp hội: chưa hoạt động, thao tác không đổi điều đó |
| `SUSPENDED` | Bị đình chỉ ngay |
| `RESTORED` | Đang bị đình chỉ vì hồ sơ này, hoạt động lại ngay |
| `STILL_SUSPENDED` | Tiếp tục bị đình chỉ vì hồ sơ này |
| `SUSPENDED_BY_ADMIN` | SA tự đình chỉ; chỉ nút Khôi phục mở lại |
| `SUSPENDED_BY_REQUEST` | Chỉ doanh nghiệp: bị đình chỉ vì một yêu cầu khác |

| `next` | Nghĩa |
|---|---|
| `DONE`, `CLOSED` | Được duyệt; được đóng |
| `CAN_PURCHASE`, `MAY_RESUBMIT` | Chỉ hồ sơ pháp lý ban đầu: được chọn gói; được nộp hồ sơ khác |
| `NEW_REQUEST` | Nhận ngay yêu cầu mới cho cùng giấy tờ, 14 ngày |
| `ASKED_AGAIN` | Đóng, rồi hệ thống tự đòi giấy tờ bắt buộc còn thiếu |
| `RETURNED` | Trả về, không có hạn |
| `RETURNED_MANDATORY`, `RETURNED_OPTIONAL` | Trả về 14 ngày; quá hạn thì đình chỉ, hoặc chỉ đóng |
| `RETURNED_REPLACED` | Trả về, nhưng sắp bị thay bằng yêu cầu bắt buộc |

- API xem hồ sơ của SA trả `consequences`; giá trị `null` nghĩa là thao tác đó hiện không làm được.
- Mỗi quyết định chỉ đọc danh mục một lần, dùng chung cho bước kiểm tra hậu quả và bước thực hiện. Danh mục đổi sau lần đọc đó thì lượt kiểm tra kế tiếp xử lý.
- Lệnh quyết định nhận `consequence` (không bắt buộc, tối đa 80 ký tự) là `code` SA đã đọc. Khác với hậu quả tính lại trong khóa thì trả 409 `VERIFICATION_CONSEQUENCE_CHANGED` hoặc `LEGAL_CONSEQUENCE_CHANGED`, không lưu gì. Bỏ trống thì không kiểm tra, để client cũ vẫn chạy; `version` vẫn chặn hai SA ghi đè nhau.

## Tự bổ sung giấy tờ không bắt buộc

Dùng lại `REVERIFICATION` + `NOTICE`, các trạng thái, bảng và lịch sử hiện có. Không có cột, bảng hay migration mới.

**Nhận biết hồ sơ tự bổ sung** (`selfSubmitted`), không dựa vào lý do hay ghi chú:

| | Điều kiện |
|---|---|
| Doanh nghiệp | `OpenedByAccountId` là tài khoản nộp hồ sơ đăng ký đã APPROVED của doanh nghiệp đó |
| Hiệp hội | Dòng lịch sử đầu tiên (`FromStatus = null`) do tài khoản quản trị của hiệp hội ghi (`AssociationRegistration.SubmittedByAccountId`) |

IAM giữ mỗi hiệp hội một tài khoản quản trị suốt vòng đời; bàn giao cho người khác vẫn là tài khoản đó. Người mở là SA, hệ thống (rỗng) hoặc không rõ thì không phải tự bổ sung, nên bên nộp không hủy được.

**Điều kiện bắt đầu, tải tệp và gửi**, Backend kiểm tra trong khóa:

| Lý do chặn | Doanh nghiệp | Hiệp hội |
|---|---|---|
| Chưa xác minh | `COMPANY_NOT_VERIFIED` | `LEGAL_NOT_VERIFIED` |
| Không đang hoạt động | `COMPANY_NOT_ACTIVE` | `TENANT_NOT_ACTIVE` |
| Còn thiếu giấy tờ bắt buộc | `MANDATORY_DOCUMENTS_MISSING` | `MANDATORY_DOCUMENTS_MISSING` |
| Người gọi không phải chủ sở hữu đã ghi nhận | `SELF_SUBMISSION_OWNER_UNKNOWN` | `SELF_SUBMISSION_OWNER_UNKNOWN` |
| Có hồ sơ khác đang mở | `VERIFICATION_CASE_ALREADY_OPEN` | `LEGAL_VERIFICATION_ALREADY_OPEN` |
| Loại giấy tờ là bắt buộc | `DOCUMENT_TYPE_MANDATORY` | `LEGAL_VERIFICATION_NOT_OPEN` |
| Quá 10 loại trong hồ sơ | `VERIFICATION_DOCUMENT_TYPES_LIMIT` | `LEGAL_DOCUMENT_TYPES_LIMIT` |

- Tệp đầu tiên lưu thành công mới tạo hồ sơ; hạn = lúc đó + 14 ngày và không dời khi thêm, thay, xóa tệp.
- Tải nhiều tệp một lượt: mọi tệp vào cùng một hồ sơ. Hồ sơ bị hủy hoặc thay thế giữa chừng thì client dừng, báo số tệp đã tải, không tự mở hồ sơ mới.
- Xóa tệp và hủy vẫn làm được khi đang bị đình chỉ.
- SA rút/hủy hồ sơ tự bổ sung: từ chối với `VERIFICATION_CASE_SELF_SUBMITTED` / `LEGAL_VERIFICATION_SELF_SUBMITTED`. Yêu cầu bổ sung giữ nguyên danh sách giấy tờ.
- Trạng thái trong bảng giấy tờ (`progress`: `REQUESTED`, `DRAFT`, `NEEDS_MORE`, `IN_REVIEW`) và bản đang có hiệu lực được tính khi đọc, không lưu.
- `verifiedAt` của hiệp hội và nhãn công khai bỏ qua hồ sơ tự bổ sung; cờ "đang xác minh lại" trong danh sách hội viên cũng vậy.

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
