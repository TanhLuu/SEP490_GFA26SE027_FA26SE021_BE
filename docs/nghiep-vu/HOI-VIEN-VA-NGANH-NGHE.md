# Hội viên và danh mục ngành nghề — 16/10/2026

## Sử dụng

- **SA → Danh mục hệ thống → Ngành nghề**: tìm kiếm, lọc trạng thái, thêm/sửa bằng popup, ngừng sử dụng/kích hoạt lại và xóa ngành chưa được dùng. Không cho xóa ngành đang có doanh nghiệp hoặc ngành con. Mã ngành giữ nguyên sau khi tạo.
- **Business → Doanh nghiệp → Ngành nghề**: chọn ngành theo tên từ danh mục chung trên Web và Mobile; không nhập ID. Ngành ngừng sử dụng không được chọn mới; liên kết cũ vẫn được giữ.
- **AA → Hội viên → Chi tiết**: thông tin công ty, mã số thuế, địa chỉ, ngành nghề, tài khoản Business, hồ sơ SA đã duyệt, thông tin hội viên và lịch sử gói/hóa đơn. Không còn form liên hệ riêng, website, chức danh hoặc trường mã tài khoản.
- Hồ sơ của AA mở trong nền tảng, không có nút tải xuống; áp dụng cả hồ sơ gia nhập và chi tiết hội viên. Khung PDF của trình duyệt không bảo đảm ngăn việc lưu/chụp tài liệu đã được phép xem.
- AA chỉ xem doanh nghiệp thuộc hiệp hội mình. Hồ sơ pháp lý lấy từ đăng ký doanh nghiệp đã được SA duyệt. Thông tin tài khoản lấy từ IAM; không nhập lại trong hội viên.

## Backend và DB

- CRUD danh mục ngành nghề thuộc **Company/Membership**, chỉ SUPER_ADMIN. Dùng bảng Industry/CompanyIndustry hiện có.
- Thay đổi ngành cập nhật phiên bản các công ty liên quan để B2B/AI nhận dữ liệu qua cơ chế đồng bộ hiện có. Việc gán ngành và sửa danh mục dùng chung khóa giao dịch để tránh chọn ngành vừa bị ngừng sử dụng/xóa.
- IAM bổ sung trường phone đã có sẵn vào phản hồi tra cứu chủ doanh nghiệp nội bộ; không thêm cột IAM.
- Đã gỡ API, handler, service, entity, mapping và giao diện của liên hệ riêng theo membership. Liên hệ gốc CompanyContact vẫn được giữ.
- Đã áp migration **20261016041709_RemoveMembershipContacts** lên company_membership_db: bỏ một bảng MembershipContact cùng index/FK của bảng. Không thêm bảng/cột ngành nghề.
- Đã sao lưu 4 liên hệ cũ trước khi bỏ bảng. Giữ nguyên 5 công ty, 5 liên hệ công ty, 4 hội viên, 5 giấy tờ và 4 kỳ đăng ký gói.
- Seed mới không còn tạo MembershipContact. Đã kiểm tra phần lập seed với schema thật của 9 DB trong giao dịch chỉ đọc: 332 bản ghi dự kiến, không chạy ghi lại seed.
- Bản sao source, SQL khôi phục bảng liên hệ và kết quả kiểm tra nằm tại `../../audit-member-industry-2026-10-16/` tính từ thư mục docs.

Contract: [member-profile-industries.md](../../contracts/api/member-profile-industries.md), đã đồng bộ sang Web/Mobile.

## Kiểm tra

- Company: 136/136 unit test; IAM: 57/57 unit test.
- Build Release cả solution Company và IAM: không lỗi/cảnh báo. Integration project chỉ build, không chạy suite tạo DB/container.
- Web: 439/439 test; TypeScript và ESLint toàn src/tests sạch; build thành công, còn cảnh báo bundle lớn hơn 500 kB.
- Mobile: 176/176 test; flutter analyze sạch.
- PostgreSQL thật: kiểm tra chỉ đọc tìm kiếm ngành không phân biệt hoa thường, lọc ngành ACTIVE, lịch sử migration và EF model đều qua. Không có model drift.
- Bổ sung test ngăn đọc tài liệu của công ty khác/tenant khác, từ chối nội dung không hỗ trợ và kiểm tra lịch sử đúng hội viên.
- Đã đồng bộ các test gói hội viên theo nhãn giao diện hiện tại; đưa lỗi lưu gói vào popup và sửa bước nhập giá để các mức phí nguyên hợp lệ có thể lưu.

## Nạp bản mới

Stop rồi chạy lại **IAM** và **Company/Membership** trong Visual Studio; tải lại Web. Hai tiến trình Debug đang chạy lúc kiểm tra chưa được tự ý dừng. Chưa kiểm thử thao tác đăng nhập và toàn luồng qua Gateway/trình duyệt với hai tiến trình đã restart.

Không commit/push, không tạo hoặc reset database/container.
