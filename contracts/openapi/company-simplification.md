# Company — đơn giản hóa 10/11/2026

Gateway prefix: /company-membership. Quyền actor và kiểm tra phiên bản giữ nguyên.

- Đăng ký: SA duyệt/yêu cầu bổ sung trực tiếp từ SUBMITTED; applicant sửa/gửi lại chỉ ở NEED_MORE_INFO. UNDER_REVIEW chỉ đọc trong lịch sử, bỏ REJECTED.
- Yêu cầu thay đổi thông tin doanh nghiệp: chỉ submit/cancel; hủy rồi tạo yêu cầu mới nếu cần. Không đổi yêu cầu thay đổi hiệp hội của platform-tenant.
- Chính sách AI: GET/PUT, muốn quay về mặc định thì lưu nội dung mặc định.
- Đếm xác minh: client đếm theo status của danh sách trang đã tải, không phải tổng toàn hệ thống. Dashboard không còn badge doanh nghiệp.
- Kỳ gói hội viên trả trước tự bắt đầu theo lịch; không có thao tác kích hoạt ngay. Đổi gói và gói nền tảng platform-tenant giữ nguyên.
