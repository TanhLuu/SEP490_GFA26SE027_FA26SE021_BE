# Hồ sơ pháp lý hiệp hội

## Danh mục giấy tờ dùng chung (Company & Membership)

- Một danh mục `RegistrationDocumentType` cho cả Doanh nghiệp và Hiệp hội. SA chọn cho từng loại: `forBusiness`, `isRequired` (bắt buộc với doanh nghiệp), `forAssociation`, `requiredForAssociation`.
- Quy tắc: loại đang dùng phải hiện cho ít nhất một đối tượng (`DOCUMENT_TYPE_AUDIENCE_REQUIRED`); chỉ bắt buộc với đối tượng đang thấy loại đó (`DOCUMENT_TYPE_REQUIRED_AUDIENCE_MISMATCH`); loại bắt buộc với bên nào cũng không xóa được (`REQUIRED_DOCUMENT_TYPE_PROTECTED`).
- `GET /company-membership/api/admin/registration-document-types?audience=BUSINESS|ASSOCIATION` (SA) lọc theo đối tượng. POST/PUT nhận thêm 3 trường `forBusiness`, `forAssociation`, `requiredForAssociation` (bỏ trống: giữ giá trị cũ; loại mới mặc định chỉ hiện cho Doanh nghiệp).
- `GET /company-membership/api/association-document-types` (mọi tài khoản đăng nhập): loại đang dùng hiện cho hiệp hội `{code,name,description,required}`. Platform đọc bằng token của chính người dùng; lỗi thì từ chối (503), không đoán danh mục.
- Hồ sơ, xác minh lại và yêu cầu thay đổi của doanh nghiệp chỉ dùng loại `forBusiness`. Hai loại có sẵn giữ nguyên: chỉ hiện cho Doanh nghiệp, bắt buộc như cũ.

## Hồ sơ pháp lý (Platform & Tenant)

Trạng thái: `DRAFT → SUBMITTED → NEED_MORE_INFO → … → APPROVED | REJECTED | CANCELLED`. Mỗi hiệp hội tối đa 1 hồ sơ đang mở. Loại: `INITIAL` (trước gói đầu tiên) hoặc `REVERIFICATION` (hệ thống hoặc SA yêu cầu nộp lại, hoặc hiệp hội tự bổ sung giấy tờ không bắt buộc).

| Ai | Endpoint |
|---|---|
| AA khi đang khởi tạo (chưa có quyền hiệp hội) | `/platform-tenant/api/association-registrations/{registrationId}/legal-verification` |
| AA/nhân sự khi hiệp hội hoạt động hoặc bị tạm đình chỉ | `/platform-tenant/api/tenants/{tenantId}/legal-verification` (đọc: `TENANT_PROFILE_READ`, ghi: `TENANT_PROFILE_UPDATE`; không yêu cầu đang hoạt động) |
| SA | `/platform-tenant/api/admin/tenants/{tenantId}/legal-verification`, `/platform-tenant/api/admin/association-verifications/...` |
| Công khai | `GET /platform-tenant/api/public/associations/{tenantId}/legal-badge` → `{verified, verifiedAt, reverificationOverdue}` |

Phía hiệp hội (cả 2 cửa): `GET` (xem trạng thái, checklist, hồ sơ trước, toàn bộ giấy tờ đã nộp), `POST documents` (multipart `file`, `documentType`, `verificationId`, `version` — bỏ `verificationId` và `version` khi chưa có hồ sơ mở), `DELETE documents/{id}` `{version}`, `POST submit` `{verificationId, version}`, `GET documents/{id}/view`. Chỉ cửa của hiệp hội đang hoạt động có thêm `POST cancel` `{verificationId, version}`: AA hủy hồ sơ giấy tờ không bắt buộc do chính mình bổ sung (hồ sơ khác trả `LEGAL_VERIFICATION_NOT_OWN`).

Tải tệp, gửi và hủy phải kèm mã hồ sơ đang xem: `version` của mọi hồ sơ bắt đầu từ 1 nên một mình nó có thể trùng với hồ sơ mới. Không khớp thì trả 409 `CONCURRENCY_CONFLICT`. Kết quả tải tệp có `savedVerificationId`: hồ sơ đã nhận tệp, kể cả khi hồ sơ khác vừa mở thay.

View có thêm `documents` (mọi loại giấy tờ, bản đang có hiệu lực, tiến độ, `canAdd`), `selfSubmissionBlocked` (lý do chưa tự bổ sung được, `null` là được), và trên từng hồ sơ `selfSubmitted`. Quy tắc: [tự bổ sung giấy tờ](required-document-enforcement.md#tự-bổ-sung-giấy-tờ-không-bắt-buộc).

Phía SA: `GET api/admin/association-verifications?status=SUBMITTED|OPEN|…&reviewOverdue=` (hàng đợi, chờ duyệt lâu nhất trước; `reviewOverdue=true` chỉ lấy hồ sơ chờ quá 7 ngày), `POST …/{id}/approve|reject|request-more-info|cancel` `{version, reason?, consequence?}` (từ chối, bổ sung, hủy cần lý do ≥ 5 ký tự; `consequence` là hậu quả SA đã đọc trong `current.consequences`, xem [hậu quả của thao tác SA](required-document-enforcement.md#hậu-quả-của-thao-tác-sa)), `POST api/admin/tenants/{tenantId}/legal-verification/reverification` `{documentTypes[1..10], reason}` (hạn luôn 14 ngày; toàn loại bắt buộc hoặc toàn loại không bắt buộc, trộn thì 400 `LEGAL_DOCUMENT_GROUPS_MIXED`), `POST …/{id}/suspend` `{version}` (chỉ khi yêu cầu giấy tờ bắt buộc đã quá hạn).

Quy tắc chính:

- Tệp: PDF, PNG, JPEG đúng chữ ký nội dung, 12 byte–5 MB, tối đa 20 tệp mỗi hồ sơ; lưu ở kho tệp riêng `tenant-legal`, có SHA-256; SA và hiệp hội xem trong khung sandbox, không có nút tải.
- Khi tải lên, mã, tên và mức bắt buộc của loại giấy tờ được chép vào hồ sơ: sửa/tắt danh mục sau đó không đổi lịch sử.
- Gửi hồ sơ ban đầu cần đủ các loại đang bắt buộc với hiệp hội; xác minh lại giấy tờ bắt buộc cần đủ các loại được yêu cầu, giấy tờ không bắt buộc cần ít nhất 1 tệp; tải sau lần yêu cầu (hoặc sau lần "cần bổ sung" gần nhất).
- **Chặn mua gói:** chọn gói kỳ đầu trả `409 LEGAL_VERIFICATION_REQUIRED`; endpoint trạng thái thanh toán cho Billing trả `VERIFICATION_REQUIRED` với hiệp hội PENDING chưa được duyệt nên Billing từ chối tạo thanh toán (`TENANT_ON_HOLD`); hoàn tất khởi tạo cũng kiểm tra lại.
- Yêu cầu giấy tờ không bắt buộc quá hạn: hệ thống tự đóng, không đình chỉ, không nộp muộn được (409 `LEGAL_REQUEST_EXPIRED`).
- Yêu cầu giấy tờ bắt buộc quá hạn: hệ thống tự tạm đình chỉ ở lần kiểm tra kế tiếp (2 phút một lần), hoặc ngay lúc hiệp hội gửi hồ sơ nếu gửi trước lần kiểm tra đó (hồ sơ vẫn được nhận); SA vẫn có thể bấm tạm đình chỉ ngay (dùng luồng tạm đình chỉ hiện có, có lịch sử và thông báo).
- Hiệp hội ACTIVE thiếu loại giấy tờ bắt buộc trong các hồ sơ đã APPROVED: hệ thống tự mở `REVERIFICATION` mức `SUSPEND`, hạn 14 ngày, đúng các loại còn thiếu (xem `required-document-enforcement.md`). Duyệt hoặc hủy yêu cầu đó thì khôi phục, nếu lần đình chỉ gần nhất đúng là do yêu cầu này.
- Danh bạ hiệp hội `GET /platform-tenant/api/associations` có thêm `legalVerifiedAt`.
- Khi đang khởi tạo, danh sách/chi tiết hiệp hội của SA (`onboarding`) và hồ sơ khởi tạo của AA (`activation.onboarding`) trả bước hiện tại, tính từ hồ sơ mới nhất đã gửi. `NEEDS_SUPPLEMENT` (sửa cùng hồ sơ) và `DOCUMENTS_REJECTED` (lập hồ sơ mới) kèm `reason`. Bản nháp hồ sơ mới chưa gửi không che kết quả lần trước. Xem [vòng đời hiệp hội](../../docs/nghiep-vu/VONG-DOI-HIEP-HOI.md).

## Yêu cầu thay đổi hồ sơ hiệp hội

- Mỗi tệp đính kèm phải chọn loại giấy tờ hiện cho hiệp hội: multipart thêm `documentType` (`DOCUMENT_TYPE_REQUIRED`, `DOCUMENT_TYPE_NOT_ACTIVE`). Tệp cũ không có loại vẫn hiển thị bình thường.
- `GET /platform-tenant/api/tenants/{tenantId}/change-requests/document-types` trả danh sách loại cho form.
- Tệp của yêu cầu thay đổi xuất hiện trong mục "Giấy tờ đã nộp" của hồ sơ pháp lý.

## Thông báo

Outbox `platform.association.verification.v1`, gửi qua notification-service với topic `TENANT_STATUS_CHANGED`, `objectType = ASSOCIATION_VERIFICATION`:

- AA gửi hồ sơ → SA ("Có hồ sơ pháp lý hiệp hội cần duyệt", `objectId` = tenantId).
- AA gửi giấy tờ tự bổ sung → SA, câu chữ riêng ("Có giấy tờ hiệp hội tự bổ sung cần duyệt"). Kết quả về AA cũng có câu chữ riêng và không nhắc đến đình chỉ hay chọn gói.
- SA duyệt / từ chối / yêu cầu bổ sung / mở hoặc hủy xác minh lại → AA. Hiệp hội đang khởi tạo (chưa có quyền hiệp hội) được gửi tới tài khoản AA được giao.

## DB

| DB | Migration | Thay đổi |
|---|---|---|
| company_membership_db (public) | `20261031025914_AddDocumentTypeAudiences` | `RegistrationDocumentType.for_business` (mặc định true), `for_association`, `required_for_association`; cập nhật ràng buộc bắt buộc và thêm ràng buộc đối tượng |
| company_membership_db (schema hiệp hội) | `20261031025924_AddDocumentTypeAudiences` | Chỉ cập nhật snapshot; chạy `tenant-schemas upgrade` |
| platform_tenant_db | `20261031030700_AddAssociationLegalVerification` | Bảng `association_verifications`, `association_verification_documents`, `association_verification_history`; `tenant_change_attachments.document_type_code/name` |

Hiệp hội đang hoạt động sẵn được coi là "chưa xác minh" và không bị chặn; SA mở yêu cầu xác minh lại khi cần. Hiệp hội đang chờ kích hoạt phải nộp và được duyệt hồ sơ trước khi chọn gói.
