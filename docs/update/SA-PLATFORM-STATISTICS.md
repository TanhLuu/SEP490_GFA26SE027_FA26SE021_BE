# Thống kê nền tảng dành cho Super Admin

## Phạm vi

- Menu, nút và tiêu đề SA thống nhất thành **Thống kê nền tảng** và **Nhật ký hoạt động**. URL không đổi (`/admin/insights`, `/admin/insights/audit`). Tên và luồng báo cáo của AA giữ nguyên.
- Tổng quan SA có các thẻ tổng hiệp hội, hiệp hội hoạt động và gói đăng ký hiệu lực. Chỉ số thiếu hiển thị `—`, không biến thành số 0.
- Bấm xem hiệp hội hoạt động lọc danh sách hiện tại về ACTIVE. Danh sách có tên, trạng thái, kỳ đăng ký và liên kết đến hồ sơ SA đã có.
- Báo cáo hội viên, sự kiện và B2B là số tổng hợp phía Backend từ các hiệp hội đã đồng bộ, không phải báo cáo của một AA và không cộng dữ liệu trên trình duyệt.
- Có biểu đồ các khoảng ngày đã ghi nhận, số liệu phân bổ theo hiệp hội, xem toàn bộ chỉ số của một hiệp hội trong kỳ và mở hồ sơ hiệp hội.

## Contract bổ sung

Giữ `GET /api/admin/insights/reports/{code}` và quyền `INSIGHTS_REPORT_READ` hiện tại. `ReportResult` bổ sung hai trường optional:

- `tenantBreakdown`: `{tenantId, metrics: MetricRow[]}`; chỉ trả cho báo cáo SA tổng hợp hội viên/sự kiện/B2B.
- `trend`: `{code, semantics, start, end, value, capturedAt, sourceTenantCount}[]`; các cửa sổ nguồn thực sự đã ghi nhận. Đối với tổng quan PLATFORM, `sourceTenantCount = 0` vì đây là số tổng nền tảng, không phải tổng từ tenant.

Route báo cáo AA không trả chi tiết tổng hợp cấp nền tảng. Không thêm endpoint, không đổi quyền, không thêm bảng/cột/migration.

## Quy tắc số liệu

- Trạng thái (gauge): lấy lần ghi nhận mới nhất của từng hiệp hội khi tính tổng kỳ; không cộng trạng thái của nhiều ngày.
- Phát sinh (flow): cộng các cửa sổ nguồn khác nhau; cửa sổ được ghi nhận lại chỉ lấy bản mới nhất.
- Chi tiết từng hiệp hội cộng lại phải bằng số tổng của cùng chỉ số.
- Biểu đồ không tự điền ngày thiếu bằng 0 và không kéo số trạng thái cũ sang ngày chưa ghi nhận.
- Mỗi điểm chỉ rõ số hiệp hội đóng góp. Phạm vi đồng bộ thay đổi không được diễn giải tự động thành tăng trưởng.
- Nếu chỉ có một ngày, giao diện báo chưa đủ dữ liệu để thể hiện xu hướng.
- Thời điểm cập nhật số tổng là nguồn đóng góp cũ nhất, tránh dùng nguồn mới để che dữ liệu cũ.
- Danh sách hồ sơ hiệp hội lấy trạng thái hiện tại từ Platform; số thống kê của kỳ lịch sử có thể khác. Giao diện nêu rõ điều này.
- Tên hiệp hội lấy qua API Platform quản trị đã có, tối đa 10 hiệp hội của trang chi tiết và 4 request đồng thời. Lỗi lấy tên không làm mất số liệu; không dùng UUID làm tên.

## Giới hạn thực tế

- Không thêm doanh thu phí nền tảng: adapter Billing hiện chỉ cung cấp số thu theo tenant, chưa tách số thu phí nền tảng được xác minh. Không trình bày số đó như doanh thu của SA.
- Không suy ra tỷ lệ tăng trưởng khi không có kỳ trước hoặc phạm vi tenant tương đương.
- Backend đang chạy cần được khởi động lại bằng bản mới để trả `tenantBreakdown` và `trend`; bản cũ vẫn hiển thị số tổng và thông báo thiếu dữ liệu chi tiết.
