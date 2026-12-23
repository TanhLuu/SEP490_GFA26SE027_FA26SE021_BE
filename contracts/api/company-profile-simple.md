# Hồ sơ doanh nghiệp — 16/10/2026

- Company giữ tên pháp lý, tên hiển thị, mã số thuế, ngày thành lập, giới thiệu, logo; email, phone, address bắt buộc trong thao tác tạo/sửa hồ sơ. Dữ liệu cũ thiếu thông tin vẫn đọc được và giao diện ghi “Không có”. Email/số điện thoại doanh nghiệp khác email/số điện thoại tài khoản IAM.
- OwnerProfile: `{company,industries,registrationId}`. `registrationId` là hồ sơ APPROVED của chính applicant đang đăng nhập và đúng company; trả null nếu không có, không làm thay đổi quyền truy cập hồ sơ. `PUT /api/companies/{id}` nhận `{displayName,email,phone,address,foundedDate,description,logoObjectKey,version}`; không cho sửa tên pháp lý, mã số thuế hoặc trạng thái hệ thống.
- Đã bỏ bảng/entity/API CRUD CompanyContact, ProductService và CompanyVisibilityPolicy; không còn loại/nhãn liên hệ hoặc cấu hình phạm vi hồ sơ. Bài đăng Muốn Mua/Muốn Bán của B2B vẫn được giữ.
- PublicProfile: `{company,industries}` của Company ACTIVE; không trả mã số thuế, tên pháp lý, tài khoản hay giấy tờ. Email/phone/address chỉ trả khi owner đồng ý công khai theo mục thiết lập bên dưới. Quyền thành viên/gói/truy cập B2B vẫn kiểm tra ở BE.
- IndustryView: `{industryId,code,name}`. PUT/DELETE `/api/companies/{id}/industries/{industryId}` nhận `{version}`; không còn ngành chính/phụ.
- SA có một trang Doanh nghiệp, hai tab Đã duyệt / Hồ sơ đăng ký. Chi tiết company và hồ sơ dùng cùng giao diện: thông tin, giấy tờ, xét duyệt, lịch sử theo mốc. Không có nút kiểm tra quyền thủ công; IAM vẫn là nguồn quyết định quyền Business.
- SA xem giấy tờ inline qua GET `/api/admin/business-registrations/{id}/documents/{documentId}/view`; kiểm tra quyền và scope, nosniff/sandbox, chỉ định dạng được phép. Không có nút tải xuống tại SA. Không thể cam kết ngăn người có quyền xem sao chép tài liệu bằng trình duyệt.
- Tên người đại diện lấy từ IAM: SA dùng GET `/iam/api/admin/companies/{companyId}/owners` với `iam.accounts.read` @ PLATFORM; AA dùng accounts từ hồ sơ hội viên; Business dùng tài khoản đang đăng nhập. Không tạo lại entity/chức danh đại diện riêng.
- Company snapshot sang B2B không còn profile_visibility (protobuf field 5 reserved); snapshot sang AI không còn products (field 11 reserved). B2B dùng profile3 version để đồng bộ lại; không gửi email/phone/address vào AI.
- Migration Company chuyển EMAIL/PHONE/ADDRESS hiện có trước khi drop bảng; dừng nếu dữ liệu mâu thuẫn hoặc không thể chuyển an toàn. Migration B2B/AI chỉ làm sạch projection sinh lại được, giữ bài đăng/kết nối/lịch sử nghiệp vụ.
- Gateway Company prefix: `/company-membership`; API tự tải giấy tờ của Business được giữ.

QR danh thiếp: POST `/b2b-networking/api/b2b/business-cards/resolve` chỉ nhận `{qrToken}`. Tenant không còn dùng để kiểm tra phạm vi hồ sơ. Khi gửi yêu cầu kết nối, `tenantId` vẫn bắt buộc và BE kiểm tra tư cách hội viên/gói của hai bên.

## Hồ sơ cần bổ sung và xóa giấy tờ — 17/10/2026

- SA chỉ nhận xét duyệt, duyệt hoặc yêu cầu bổ sung. POST `/api/admin/business-registrations/{id}/reject` đã được gỡ.
- Hồ sơ REJECTED cũ vẫn đọc và sửa/gửi lại được để giữ lịch sử; không tạo quyết định REJECTED mới. Quyết định gia nhập hiệp hội của AA không thay đổi.
- DELETE `/api/business-registrations/{id}/documents/{documentId}`, JSON `{version}`, trả 204. Chỉ applicant của hồ sơ được xóa khi DRAFT hoặc NEED_MORE_INFO; Company phải PENDING_VERIFICATION.
- Giới hạn hồ sơ hiện tại là 20 tệp, 5 tệp mỗi loại và tổng 50 MB, bao gồm các tệp giữ lại khi bổ sung. Tệp từng nộp bị gỡ vẫn được lưu để SA xem lại. API danh sách của SA trả thêm `removedAt`; tệp có giá trị này không còn thuộc hồ sơ hiện tại. Tại thời điểm nộp T, hồ sơ gồm các tệp có `uploadedAt <= T` và `removedAt` trống hoặc sau T.
- BE kiểm tra phiên bản hồ sơ, quyền sở hữu và document thuộc đúng hồ sơ. Xóa cập nhật phiên bản/thời điểm hồ sơ; tệp vật lý chỉ được dọn sau khi DB commit và không còn tham chiếu trong hồ sơ.
- Đã gửi/đang xét duyệt/đã duyệt không được xóa giấy tờ. Xóa giấy chứng nhận không bỏ qua điều kiện gửi lại: phải tải giấy hợp lệ lên và BE kiểm tra lại nội dung tệp.

## Một tài khoản — một hồ sơ doanh nghiệp (17/10/2026)

- POST `/api/business-registrations`: chỉ tạo khi applicant chưa có hồ sơ ở bất kỳ trạng thái nào. BE khóa transaction theo account trong PostgreSQL rồi kiểm tra lại; tạo trùng trả 409 `REGISTRATION_ALREADY_EXISTS`, không thêm Company/BusinessRegistration.
- Web/Mobile mở hồ sơ hiện có để sửa/bổ sung. Không hiện form/nút tạo khi danh sách hiện có hồ sơ hoặc chưa tải được danh sách. DB cũ có hồ sơ trùng được giữ để đối soát, không tự xóa; nộp/duyệt bị chặn bằng 409 `REGISTRATION_ACCOUNT_CONFLICT` đến khi dữ liệu được xử lý có chủ đích.
- Các trường bắt buộc (trim trước khi lưu): mã số thuế; tên pháp lý và tên hiển thị (2–255 ký tự); email (tối đa 320 ký tự, đúng định dạng); điện thoại (đúng 10 chữ số, bắt đầu bằng 0, không dấu + hoặc dấu phân cách); địa chỉ (5–500 ký tự); ngày thành lập (01/01/1900 đến hôm nay theo giờ Việt Nam); giới thiệu (10–4.000 ký tự).
- Mã số thuế gồm 10 chữ số, hoặc 13 chữ số của đơn vị phụ thuộc (chi nhánh) dạng `0123456789-001`; dấu `-` có thể bỏ khi nhập, hệ thống luôn lưu dạng có dấu `-` và giữ số 0 đầu. Mã mới nhập hoặc mã thay đổi phải đúng chữ số kiểm tra (chữ số thứ 10 = 10 − (tổng 9 chữ số đầu nhân lần lượt 31, 29, 23, 19, 17, 13, 7, 5, 3) mod 11) và 3 số cuối từ 001 đến 999; sai trả 400 `COMPANY_TAX_ID_INVALID`. Mã đã lưu trước đó không bị kiểm tra lại khi không đổi. Mã trùng với hồ sơ đã gửi hoặc đã duyệt (so trên toàn bộ mã) trả 409 `COMPANY_TAX_ID_IN_USE`; bản nháp và hồ sơ đã hủy không giữ mã. Super Admin có thể tra cứu thông tin công khai của cơ quan thuế qua `GET /api/admin/companies/tax-registry/{taxId}` để đối chiếu; kết quả chỉ để tham khảo, không chặn việc duyệt.
- Ký tự điều khiển bị từ chối; riêng giới thiệu cho phép xuống dòng và tab. Tham chiếu logo là nội bộ/tùy chọn, không bắt người dùng điền mã tệp.
- BE kiểm tra trên create, edit, submit/resubmit, approve và sửa profile đã duyệt. Hồ sơ cũ thiếu thông tin phải bổ sung trước khi nộp/duyệt; SA yêu cầu bổ sung trên chính hồ sơ đó. Giấy tờ bắt buộc theo danh mục do SA cấu hình; kiểm tra quyền/phiên bản vẫn giữ nguyên.
- Migration `20261017010358_OneRegistrationPerApplicant` thêm unique index `UX_BusinessRegistration_ApplicantAccount` trên `BusinessRegistration.applicant_account_id`. DB cũng chặn một tài khoản tạo hồ sơ thứ hai, kể cả khi bypass rào application; BE trả 409 `REGISTRATION_ALREADY_EXISTS`. Migration không tự xóa hồ sơ: DB khác có dữ liệu trùng phải đối soát trước khi áp dụng.

## Khu vực doanh nghiệp: hồ sơ và giấy tờ — 17/10/2026

- Web `/business/company` có ba mục: thông tin, giấy tờ và lịch sử hồ sơ; ngày duyệt lấy từ Company.verifiedAt. Preview công khai mở trong popup bằng projection PublicProfile hiện có, không đưa thông tin riêng vào public API.
- GET `/api/business-registrations/{id}/documents/{documentId}/view`: applicant tự xem PDF/ảnh inline. Dùng cùng kiểm tra quyền chủ hồ sơ, document thuộc hồ sơ và đọc file/checksum như download; trả `inline`, `nosniff`, CSP sandbox và no-store. Định dạng ngoài PDF/PNG/JPEG/WebP trả 415 `DOCUMENT_PREVIEW_UNSUPPORTED`.
- Trang Business dùng nút xem trong popup, không bố trí nút tải xuống; các download API đang được Mobile và luồng khác sử dụng vẫn giữ. Xem trực tiếp không thể ngăn tuyệt đối việc sao chép bằng trình duyệt.
- Hồ sơ đã duyệt chỉ đọc; quy tắc sửa/xóa/nộp lại vẫn do RegistrationService quyết định. Không thêm bảng, cột hoặc migration.

## Thông tin công khai do Business thiết lập — 17/10/2026

- Business → Doanh nghiệp → Thông tin công khai. Tên hiển thị và ngành nghề luôn có; chủ doanh nghiệp chọn giới thiệu, ngày thành lập, email, điện thoại, địa chỉ doanh nghiệp. Trường thiếu dữ liệu không bật được. Giấy tờ, lịch sử, mã số thuế, tên pháp lý và thông tin liên hệ tài khoản không được công khai bởi thiết lập này; tên đại diện chỉ có khi bật lựa chọn mới bên dưới.
- Company lưu 5 boolean: public_show_description/public_show_founded_date mặc định true để giữ hành vi cũ; public_show_email/public_show_phone/public_show_address mặc định false. Không tạo lại bảng Contact/Product/VisibilityPolicy đã gỡ.
- GET company trả các cờ PublicShow* theo camelCase trong company như các thuộc tính hiện có. PUT `/api/companies/{companyId}/public-profile-settings` nhận đủ `{showDescription,showFoundedDate,showEmail,showPhone,showAddress,version}`; tất cả cờ bắt buộc, null/thiếu trả 400; bật field trống trả `PUBLIC_PROFILE_FIELD_EMPTY`. Chỉ owner COMPANY đúng scope, company ACTIVE và đúng version được lưu.
- GET public-profile vẫn anonymous, chỉ Company ACTIVE. BE áp dụng cờ trước khi tạo PublicCompany; field tắt không xuất hiện trong JSON, không chỉ bị ẩn ở FE. Tên/logo/ngành nghề giữ contract cũ; contact email/phone/address chỉ có khi chính owner bật. Các API hồ sơ riêng của SA/AA/Business và projection B2B/AI không thay đổi quyền.
- Web xem trước bằng public-profile thực tế đã lưu; không dùng object hồ sơ private để giả preview. Đổi cờ chưa lưu có ghi chú rõ ràng.
- Migration CompanyPublicProfileSettings chỉ thêm 5 cột boolean, không xóa hay reset dữ liệu. Seed mới khai báo các cờ; script không được chạy trong đợt này.

## Hoàn thiện nhận diện công khai và ngành nghề đăng ký — 17/10/2026

- PublicCompany thêm `verified` (từ Company.VerifiedAt, không phải chứng nhận pháp lý) và `representativeName` tùy chọn. Không lấy tên chủ tài khoản từ input/client hoặc applicant cũ. Cờ Company.public_show_representative mặc định false, migration CompanyPublicRepresentative chỉ thêm một boolean, không lưu bản sao tên.
- PUT public-profile-settings thêm `showRepresentative` boolean, mặc định false nếu client cũ không gửi. Company chỉ đọc tên trực tiếp từ IAM khi cờ được bật. Nếu IAM không khả dụng hoặc không có duy nhất một tài khoản giữ quyền BUSINESS_OWNER hiện hành tại company, tên không được hiển thị.
- IAM nội bộ GET `/api/internal/company/{companyId}/representative` yêu cầu JWT máy CompanyService, scope `iam.company-owner.manage`, company_id ký khớp URL. Chỉ trả `{displayName}`; không trả email, phone, accountId. Dùng trust Company→IAM hiện có, không thêm secret hardcode. Không dành endpoint này cho FE.
- Web public hiển thị dấu hồ sơ đã duyệt với giải thích giới hạn; email/phone bấm mailto/tel. Nút Business khác chỉ dẫn tới trang chi tiết B2B đã có guard, không tự POST kết nối hoặc mở chat. Khách được mời đăng nhập. Preview của chủ doanh nghiệp không có nút tự kết nối.
- RegistrationInput thêm `industryIds` tùy chọn, tối đa 20 UUID khác nhau và khác UUID rỗng. Client cũ không gửi thì giữ ngành hiện có khi sửa; [] xóa lựa chọn. Chỉ thêm ngành ACTIVE từ danh mục SA. GET registration trả `industries` cùng dữ liệu company để form sửa dùng lại; dữ liệu lưu trực tiếp CompanyIndustry và được giữ khi duyệt. Ngành không hợp lệ trả INVALID_INDUSTRY_SELECTION/INDUSTRY_NOT_ACTIVE.
- Create/edit registration dùng khóa catalog để tránh danh mục bị thay đổi giữa kiểm tra và lưu. Unique index theo applicant vẫn chặn tạo công ty trùng; không tạo bảng ngành nghề đăng ký riêng. Mọi rào quyền/trạng thái/phiên bản/nộp lại vẫn giữ.
- Seed thêm public_show_representative=false; chưa chạy lại seed.

## Danh sách SA chờ xét duyệt — 19/10/2026

- GET `/api/admin/business-registrations` khi không truyền `status` chỉ trả `SUBMITTED`, `UNDER_REVIEW`, `NEED_MORE_INFO`. Bộ lọc áp dụng trước khi đếm và phân trang. Bản nháp, hồ sơ đã duyệt và hồ sơ từ chối cũ không nằm trong hàng đợi mặc định.
- `status` cụ thể vẫn được hỗ trợ để truy vấn/đối soát theo hợp đồng cũ; Web chờ duyệt chỉ cung cấp ba trạng thái đang xử lý. Quyền SA và kiểm tra trạng thái hợp lệ giữ nguyên.
- Duyệt xong, hồ sơ rời hàng đợi; doanh nghiệp xuất hiện trong danh sách đã xác minh. Hồ sơ, giấy tờ và lịch sử giữ nguyên, xem trong chi tiết doanh nghiệp. Không cần migration DB.
