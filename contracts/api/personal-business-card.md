# Danh thiếp doanh nghiệp và QR cố định

Mỗi doanh nghiệp có đúng một nội dung QR ổn định: `bizconnect:company:v1:<companyId dạng UUID chuẩn chữ thường>`. QR được tính từ định danh doanh nghiệp có sẵn; không sinh mã bí mật, không đổi theo tài khoản, lần mở, cập nhật hồ sơ hoặc hiệp hội đang xem. Đây là định danh để mở hồ sơ, không phải bằng chứng quyền truy cập hay gói dịch vụ.

## API qua Gateway /b2b-networking

- `GET /api/companies/{companyId}/b2b/business-cards/personal`: BUSINESS_OWNER có scope COMPANY đúng doanh nghiệp và còn đại diện hợp lệ. Trả `{details:BusinessCardDetails,qrData:string}`. Đọc thông tin hiện tại, không tạo bản ghi danh thiếp hoặc mã QR trong DB. Không yêu cầu chọn hiệp hội để xem danh thiếp bản thân.
- `POST /api/b2b/business-cards/resolve`, body `{qrData}`: chỉ chấp nhận đúng định dạng QR doanh nghiệp nêu trên. Công ty phải ACTIVE và đủ điều kiện gói B2B theo kiểm tra authority hiện hành. Trả `BusinessCardDetails` với thông tin được công khai; không trả dữ liệu riêng của chủ tài khoản.
- `POST /api/companies/{companyId}/b2b/business-cards/connection-requests`, body `{qrData,tenantId,reason?}`: BUSINESS_OWNER, giữ luồng kết nối DIRECT và các kiểm tra hội viên/gói/không tự kết nối. Quét QR chỉ xác định doanh nghiệp nhận lời mời.

`BusinessCardDetails`: companyId, companyDisplayName, representativeName nullable, legalName nullable, taxId nullable, description nullable, email nullable, phone nullable, address nullable, foundedDate nullable (YYYY-MM-DD), verified boolean, industries [{industryId,name}].

Danh thiếp bản thân lấy hồ sơ Company đã xác thực và tên người đại diện từ IAM. Sau khi quét, dữ liệu lấy từ public-profile của Company; email/điện thoại/địa chỉ/giới thiệu/ngày thành lập/tên đại diện tuân theo PublicShow* hiện có. LegalName/TaxId không được trả cho người quét. Không tự công khai thông tin liên hệ cá nhân trong IAM.

## Giao diện

“Danh thiếp của tôi” là một nút mở chi tiết, dùng cả ở hồ sơ cá nhân và trang danh thiếp Web/Mobile. Chi tiết gồm thông tin doanh nghiệp, người đại diện, ngành nghề, liên hệ, địa chỉ, giới thiệu, ngày thành lập và QR; không thêm trường chức danh. Web giữ lưu ảnh QR. Mobile dùng camera quét QR đối tác để xem và kết nối; Web hướng dẫn quét bằng ứng dụng điện thoại.

Không có ô nhập/dán mã, nút đổi QR, thao tác phát hành/thu hồi mã hoặc danh sách nhiều danh thiếp. API cũ issue/list/revoke/rotate và POST personal đã retire. Client dùng GET personal và qrData thay cho qrToken.

## DB và chuyển đổi

Migration B2B `20261026135329_RetireIssuedBusinessCardsForFixedCompanyQr` bỏ bảng BusinessCard gồm tám cột, trong đó có QrTokenHash; không thêm cột/bảng QR thay thế. Ngừng dùng Data Protection, key ring và cơ chế fingerprint/expiry của danh thiếp cũ. Giữ nguyên hồ sơ doanh nghiệp, hội viên, kết nối, tin nhắn, lịch hẹn và lịch sử outbox; tên người gửi/người dự họp lấy từ IAM authority hiện hành.

QR cũ dạng bc1. hoặc token 43 ký tự không còn resolve. Người dùng mở danh thiếp và lưu/chia sẻ QR doanh nghiệp mới một lần; từ đó nội dung QR giữ nguyên. Backup DB trước migration giữ dữ liệu phát hành cũ để khôi phục nếu cần. Các migration lịch sử được giữ nguyên để dựng DB mới đúng chuỗi nâng cấp.
