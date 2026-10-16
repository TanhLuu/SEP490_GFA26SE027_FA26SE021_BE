# Hồ sơ doanh nghiệp — 16/10/2026

- Company giữ tên pháp lý, tên hiển thị, mã số thuế, ngày thành lập, giới thiệu, logo; thêm email, phone, address (tùy chọn). Thiếu thông tin thì giao diện ghi “Không có”. Email/số điện thoại doanh nghiệp khác email/số điện thoại tài khoản IAM.
- OwnerProfile: `{company,industries}`. `PUT /api/companies/{id}` nhận `{displayName,email,phone,address,foundedDate,description,logoObjectKey,version}`; không cho sửa tên pháp lý, mã số thuế hoặc trạng thái hệ thống.
- Đã bỏ bảng/entity/API CRUD CompanyContact, ProductService và CompanyVisibilityPolicy; không còn loại/nhãn liên hệ hoặc cấu hình phạm vi hồ sơ. Bài đăng Muốn Mua/Muốn Bán của B2B vẫn được giữ.
- PublicProfile: `{company,industries}` chỉ có định danh giới thiệu của Company ACTIVE; không trả mã số thuế, tên pháp lý, email, phone, address, tài khoản hay giấy tờ. Quyền thành viên/gói/truy cập B2B vẫn kiểm tra ở BE.
- IndustryView: `{industryId,code,name}`. PUT/DELETE `/api/companies/{id}/industries/{industryId}` nhận `{version}`; không còn ngành chính/phụ.
- SA có một trang Doanh nghiệp, hai tab Đã duyệt / Hồ sơ đăng ký. Chi tiết company và hồ sơ dùng cùng giao diện: thông tin, giấy tờ, xét duyệt, lịch sử theo mốc. Không có nút kiểm tra quyền thủ công; IAM vẫn là nguồn quyết định quyền Business.
- SA xem giấy tờ inline qua GET `/api/admin/business-registrations/{id}/documents/{documentId}/view`; kiểm tra quyền và scope, nosniff/sandbox, chỉ định dạng được phép. Không có nút tải xuống tại SA. Không thể cam kết ngăn người có quyền xem sao chép tài liệu bằng trình duyệt.
- Tên người đại diện lấy từ IAM: SA dùng GET `/iam/api/admin/companies/{companyId}/owners` với `iam.accounts.read` @ PLATFORM; AA dùng accounts từ hồ sơ hội viên; Business dùng tài khoản đang đăng nhập. Không tạo lại entity/chức danh đại diện riêng.
- Company snapshot sang B2B không còn profile_visibility (protobuf field 5 reserved); snapshot sang AI không còn products (field 11 reserved). B2B dùng profile3 version để đồng bộ lại; không gửi email/phone/address vào AI.
- Migration Company chuyển EMAIL/PHONE/ADDRESS hiện có trước khi drop bảng; dừng nếu dữ liệu mâu thuẫn hoặc không thể chuyển an toàn. Migration B2B/AI chỉ làm sạch projection sinh lại được, giữ bài đăng/kết nối/lịch sử nghiệp vụ.
- Gateway Company prefix: `/company-membership`; API tự tải giấy tờ của Business được giữ.

QR danh thiếp: POST `/b2b-networking/api/b2b/business-cards/resolve` chỉ nhận `{qrToken}`. Tenant không còn dùng để kiểm tra phạm vi hồ sơ. Khi gửi yêu cầu kết nối, `tenantId` vẫn bắt buộc và BE kiểm tra tư cách hội viên/gói của hai bên.
