# Quy tắc dữ liệu đầu vào

BE quyết định quyền, trạng thái và dữ liệu hợp lệ; Web/Mobile kiểm tra trước để người dùng sửa ngay. Trường tùy chọn vẫn được bỏ trống. Không coi chuyển hướng PayOS là đã trả tiền.

## Liên hệ và nội dung

- Điện thoại tài khoản và hiệp hội: tùy chọn; nếu nhập, đúng 10 chữ số ASCII và bắt đầu bằng `0`. Điện thoại doanh nghiệp tiếp tục bắt buộc theo hợp đồng hồ sơ doanh nghiệp.
- Mã số thuế doanh nghiệp: 10 chữ số, hoặc 13 chữ số dạng `0123456789-001` cho đơn vị phụ thuộc; mã mới hoặc mã thay đổi phải đúng chữ số kiểm tra. Lưu các mã/số điện thoại dạng chuỗi, giữ số 0 đầu; chỉ cắt khoảng trắng hai đầu.
- Email hiệp hội được kiểm tra ở BE khi tạo và cập nhật. Tên được phép có tiếng Việt/số/ký tự tên thông thường; không chứa ký tự điều khiển.
- Mô tả hiệp hội tối đa 4.000 ký tự, địa chỉ tối đa 500. Mô tả sự kiện/biểu quyết/khảo sát tối đa 10.000; mô tả mỗi hoạt động lịch trình tối đa 2.000. Nội dung dài được xuống dòng; trường đơn dòng không nhận ký tự điều khiển.

## Tiền

- Giá gói, phí sự kiện và số thực trả qua luồng thanh toán hiện tại là số nguyên VND từ 1.000 đến 50.000.000, kiểm tra ngay từ cấu hình tới phát hành hóa đơn/checkout.
- Tiền giảm cố định/trần tiền giảm là số nguyên VND; tỷ lệ phần trăm vẫn được tối đa hai chữ số thập phân. Ưu đãi phải để lại số tiền thực trả hợp lệ.
- Form phí sự kiện nhận chữ số không dấu phân cách, không tự biến số thập phân thành giá trị khác.

## Sự kiện, biểu quyết, khảo sát, B2B

- Sự kiện nháp được lưu để sửa. Trước khi công bố phải có thời điểm bắt đầu ở tương lai, và có địa điểm/địa chỉ hoặc liên kết HTTP(S). URL không chứa user/password. Lịch trình nằm trong sự kiện, thứ tự không âm.
- Phương án biểu quyết không trùng sau cắt khoảng trắng và so không phân biệt hoa/thường. Phương án trong một câu khảo sát cũng không trùng. Các kiểm tra loại câu, tỷ lệ, thời gian và quyền vẫn giữ nguyên.
- B2B giữ tùy chọn các thông tin giao dịch. Bài có hạn giao hàng đã qua không được công bố/kích hoạt lại; cần cập nhật thời gian trước. Hạn giao hàng không tự thay thế hạn hiển thị và không tự đóng bài đang công bố.

## Tài liệu hồ sơ

- PDF, PNG, JPEG: tối đa 10 MB/tệp, 20 tệp/hồ sơ, tổng 50 MB/hồ sơ. PDF từ 1–200 trang; ảnh tối đa 20 triệu điểm ảnh.
- BE kiểm tra cấu trúc bằng bộ đọc PDF/giải mã ảnh; MIME và tên tệp không phải bằng chứng tệp hợp lệ. MIME lưu lấy từ kết quả đọc phía server. Checksum và phạm vi object key vẫn bắt buộc.
- Quy tắc áp dụng ở kho Development hiện có; kho triển khai khác phải thực thi cùng hợp đồng. Tệp cũ bị hỏng không bị xóa tự động; khi đọc/nộp/duyệt, tệp không đọc được được báo lỗi để thay thế.
- Các mã lỗi thêm: `DOCUMENT_CONTENT_INVALID`, `DOCUMENT_PAGE_LIMIT`, `DOCUMENT_IMAGE_DIMENSIONS_INVALID`, `REGISTRATION_DOCUMENT_COUNT_LIMIT`, `REGISTRATION_DOCUMENT_TOTAL_LIMIT`.

## Tránh ghi đè hồ sơ hiệp hội

- `PUT /platform-tenant/api/tenants/{tenantId}/profile` và `/branding` gửi thêm `expectedUpdatedAt`, bằng `updatedAt` nhận được từ GET gần nhất.
- Kiểm tra thời điểm trong transaction giữ khóa tenant. Thiếu/khác thời điểm trả 409; tải lại, đối chiếu rồi lưu lại. Không tự ghi đè hoặc tự lặp lại lệnh trên dữ liệu mới.
- GET branding chưa từng thiết lập trả các trường null và `updatedAt = 0001-01-01T00:00:00+00:00`, không tạo bản ghi. Gửi nguyên giá trị đó khi thiết lập lần đầu; nếu một người khác đã thiết lập trước, trả 409.
- `updatedAt` chuẩn hóa UTC đến microsecond của PostgreSQL và tăng sau mỗi lần cập nhật, kể cả đồng hồ chưa đổi.

## Phản hồi lỗi

- Các kiểm tra mới của Community trả ProblemDetails với `code`, `field` (ví dụ `options`, `description`, `startsAt`); không trả giá trị đã nhập, stack trace hay bí mật.
- Hồ sơ hiệp hội trả `PROFILE_FIELD_INVALID` và `field` cho lỗi trường. Web chỉ giữ mã trường có cú pháp an toàn để đánh dấu lỗi; diễn giải bằng tiếng Việt.
- Constraint DB bổ sung chỉ chốt những bất biến ổn định: định dạng mã số thuế/điện thoại khi có giá trị, tiền và độ dài nội dung/thứ tự. Không đưa điều kiện phụ thuộc thời gian hiện tại vào CHECK constraint, không thay các chốt quyền/điều kiện nghiệp vụ ở BE.
