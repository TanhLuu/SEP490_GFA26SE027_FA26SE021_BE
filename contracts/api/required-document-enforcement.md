# Bắt buộc giấy tờ cho doanh nghiệp và hiệp hội đang hoạt động

Cập nhật 15/11/2026 (bổ sung chiều 15/11: thêm/bỏ loại bắt buộc vào yêu cầu đang mở). Không có migration hay bảng mới.

## Quy tắc (BR65)

- Doanh nghiệp ACTIVE phải có mọi loại giấy tờ `RegistrationDocumentType` đang `ACTIVE`, `IsRequired` và `ForBusiness` trong hồ sơ đăng ký đã APPROVED hoặc hồ sơ xác minh lại đã APPROVED.
- Hiệp hội ACTIVE phải có mọi loại giấy tờ hiệp hội có `Required` (theo `RequiredForAssociation` của danh mục) trong các hồ sơ pháp lý đã APPROVED.
- Áp dụng cả với bản ghi tạo trước khi loại giấy tờ trở thành bắt buộc.

## Doanh nghiệp (company-membership-service)

`RequiredDocumentEnforcementWorker` chạy 1 phút sau khi khởi động rồi 10 phút một lần, gửi `EnforceRequiredDocumentsCommand`. SA lưu loại giấy tờ (tạo/sửa) đánh thức một lượt ngay (`RequiredDocumentEnforcementSignal`).

1. Doanh nghiệp đã xác minh, ACTIVE, thiếu loại bắt buộc và không có `REVERIFICATION` đang mở (AWAITING_OWNER hoặc SUBMITTED): mở `CompanyVerificationCase` loại `REVERIFICATION`, trạng thái `AWAITING_OWNER`, `Severity=NOTICE`, `RequestedDocumentTypes` = các loại còn thiếu (tối đa 10), `DueAt` = sau 14 ngày, `OpenedByAccountId = Guid.Empty` (hệ thống tự mở). Ghi lịch sử (người thực hiện rỗng) và outbox `company.verification_updated.v1` với `Action=REQUESTED`.
1a. Doanh nghiệp đã có `REVERIFICATION` đang `AWAITING_OWNER` (do hệ thống hay SA mở) mà thiếu loại bắt buộc chưa có trong yêu cầu: thêm loại đó vào `RequestedDocumentTypes` (tối đa 10), `DueAt` = max(hạn cũ, sau 14 ngày) nếu chưa đình chỉ, outbox `Action=REQUESTED`. Yêu cầu đang SUBMITTED giữ nguyên; lượt sau quyết định sẽ đòi loại còn thiếu.
1b. Yêu cầu do hệ thống mở, còn `AWAITING_OWNER`, có loại không còn bắt buộc: bỏ loại đó khỏi yêu cầu. Không còn loại nào thì chuyển CANCELLED với lý do "Nền tảng không còn bắt buộc giấy tờ đã yêu cầu.", ghi lịch sử (người thực hiện rỗng), outbox `Action=CANCELLED`; nếu doanh nghiệp đang SUSPENDED do chính yêu cầu này thì khôi phục ACTIVE và kích hoạt các kỳ gói đã trả trong lúc đình chỉ. Yêu cầu SA mở không bị bỏ loại.
2. Yêu cầu do hệ thống mở, còn `AWAITING_OWNER`, đã quá `DueAt`, chưa đình chỉ và doanh nghiệp đang ACTIVE: đặt doanh nghiệp `SUSPENDED` với lý do "Quá hạn bổ sung giấy tờ bắt buộc của nền tảng.", `SuspendedByCase=true`, outbox `company.status_changed.v1`. SA duyệt hoặc rút yêu cầu thì khôi phục theo luồng hiện có (chỉ khi `SuspendedByCase`).

Yêu cầu do SA mở với mức NOTICE vẫn không tự đình chỉ.

## Hiệp hội (platform-tenant-service)

`AssociationDocumentEnforcementWorker` chạy 1 phút sau khi khởi động rồi 2 phút một lần, với từng hiệp hội ACTIVE hoặc SUSPENDED gửi `EnforceAssociationDocumentsCommand(tenantId)`:

1. Có hồ sơ đang mở là `REVERIFICATION` mức `SUSPEND`, còn chờ hiệp hội (DRAFT/NEED_MORE_INFO), đã quá `DueAt` và chưa đình chỉ: tạm đình chỉ hiệp hội (lịch sử trạng thái không ghi tài khoản), `SuspendedByCase=true`, outbox `platform.tenant.status_changed.v1`. Áp dụng cả với yêu cầu do SA mở.
0. Hồ sơ đang mở do hệ thống tạo (`Reason` = lý do mặc định của kiểm tra), còn DRAFT/NEED_MORE_INFO, có loại không còn bắt buộc: bỏ loại đó; không còn loại nào thì CANCELLED, ghi lịch sử và nếu hiệp hội đang tạm đình chỉ do hồ sơ này thì khôi phục ACTIVE (`platform.tenant.status_changed.v1`). Bước này chạy cả khi hiệp hội đang SUSPENDED; các bước còn lại chỉ với hiệp hội ACTIVE.
1a. Hồ sơ `REVERIFICATION` đang DRAFT/NEED_MORE_INFO thiếu loại bắt buộc mới: thêm vào `RequestedDocumentTypes` (tối đa 10), `DueAt` = max(hạn cũ, sau 14 ngày) nếu chưa đình chỉ, outbox `platform.association.verification.v1`. Hồ sơ SUBMITTED giữ nguyên.
2. Không có hồ sơ đang mở và thiếu loại bắt buộc: mở `REVERIFICATION` trạng thái DRAFT, mức `SUSPEND`, hạn 14 ngày, đúng các loại còn thiếu; outbox `platform.association.verification.v1` (side AA).

Danh mục đọc qua endpoint nội bộ mới của company-membership, bằng chứng nhận máy của Platform cho đúng một hiệp hội:

`GET /api/internal/association-document-types/{tenantId}`: scheme `PlatformServiceRead` (dùng chung với `tenant-usage`), scope `company.tenant-usage.read`, claim `platform.tenant` phải bằng `tenantId` (403 `TENANT_SCOPE_MISMATCH`). Trả cùng danh sách với `GET /api/association-document-types`. Không đọc được danh mục thì bỏ qua hiệp hội đó ở lần chạy này: không mở yêu cầu, không đình chỉ.

## Giao diện

- Web AA: trong thời gian ân hạn, đăng nhập hiện hộp thoại MSG86; sau đó thanh trên cùng có nút "Bổ sung hồ sơ · hạn dd/MM" (đỏ "Quá hạn bổ sung hồ sơ" khi quá hạn, di chuột xem đủ nội dung MSG86) mở trang Hồ sơ pháp lý — không còn banner đầu mỗi trang; ẩn ở chính trang Hồ sơ pháp lý. Khi bị đình chỉ, thanh trên cùng hiện nút "Tạm đình chỉ" (MSG87) có đường dẫn bổ sung hồ sơ pháp lý. Đang đình chỉ, AA chỉ thao tác được ở Hồ sơ pháp lý, Hỗ trợ và Tài khoản.
- Web AA: popup hiện lại trong cùng phiên khi danh sách loại được yêu cầu thay đổi; dữ liệu đọc lại mỗi lần chuyển trang.
- Mobile Business: popup "Cần bổ sung giấy tờ" mỗi lần đăng nhập/mở app, hiện lại khi yêu cầu thêm loại mới (kiểm tra cả lúc app quay lại từ nền), liệt kê tên giấy tờ; banner ở trang Doanh nghiệp giữ nguyên.
