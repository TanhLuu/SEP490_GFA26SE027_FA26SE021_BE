# Bài đăng B2B rút gọn và đơn vị tính

Form chính gồm: Muốn mua/Muốn bán, tiêu đề, mô tả và hiệp hội đăng bài. Tên sản phẩm, quy cách, chứng nhận và yêu cầu được ghi trong tiêu đề/mô tả. Không có ô phân loại ngành nghề riêng của bài. Ngành nghề doanh nghiệp và CRUD ngành nghề của SA không thay đổi.

## Hợp đồng bài đăng

Gateway prefix `/b2b-networking`. POST `/api/companies/{companyId}/b2b/needs` nhận `{title,description,needType,associationScopeTenantIds,trade?}`; PUT `/{businessNeedId}` nhận thêm `expectedVersion`. Title tối đa 250, description tối đa 4000. Không tự cắt nội dung cũ trong DB.

`trade` tùy chọn, chỉ gồm:

| Trường | Quy tắc |
|---|---|
| price | VNĐ, số dương, tối đa 999999999999999; tối đa 2 số thập phân; null là liên hệ trao đổi giá |
| priceBasis | TOTAL hoặc PER_UNIT; khi không có price thì chuẩn hóa TOTAL |
| quantity | Số dương, tối đa 999999999999; tối đa 3 số thập phân; tùy chọn |
| unitId | UUID từ danh mục; bắt buộc khi có quantity hoặc price tính PER_UNIT |
| location | Tối đa 300 ký tự; tùy chọn |
| requiredFrom / requiredUntil | ISO UTC, thời gian giao hàng/thực hiện; cho phép một đầu mốc; nếu có cả hai thì từ <= đến |

Response có `trade` và `unitName` ở cấp bài. Không nhận tên đơn vị từ client. Khi sửa không gửi trade thì giữ thông tin cũ; gửi trade={} xóa thông tin tùy chọn. Đơn vị ngừng sử dụng vẫn hiển thị trên bài đã dùng, không được chọn mới. Payload chứa trường đã bỏ bị từ chối 400, không âm thầm bỏ qua.

Không còn lịch hiển thị bài. Bản nháp được công bố ngay khi chủ bài bấm Công bố; tạm ẩn hoặc đóng bằng thao tác chủ động. Trạng thái bài chỉ gồm DRAFT, ACTIVE, PAUSED, CLOSED. Thời gian giao hàng không làm bài tự hết hạn.

## Danh mục đơn vị

Backend B2B sở hữu MeasurementUnit. SA quản lý `/api/admin/measurement-units`; doanh nghiệp đọc đơn vị hoạt động tại `/api/measurement-units`. GET nhận search/page/pageSize; SA thêm active tùy chọn. POST/PUT nhận name, isActive; PUT bắt buộc expectedVersion. DELETE `/{id}?expectedVersion=`. Mã do Backend sinh DVT-<UUID viết hoa không dấu gạch>, bất biến; không nhận code trong payload ghi. Xóa đơn vị đã được tham chiếu trả 409 MEASUREMENT_UNIT_IN_USE; có thể ngừng sử dụng. Mã cũ được giữ, bài hiển thị tên hiện tại. Catalog do SA nhập, không hardcode/seed đơn vị trong client.

SA được xác minh từ IAM với SUPER_ADMIN @ PLATFORM và MFA, không dựa vào giao diện. Bài chỉ công bố/đọc được trong hiệp hội đã chọn khi cả hai doanh nghiệp và tư cách hội viên đều hoạt động. Các kiểm tra quyền, gói và hạn mức giữ nguyên.

## Gợi ý và nhận xét

Matching dùng tiêu đề, mô tả, giá/cách tính, số lượng/đơn vị, địa điểm và thời gian giao hàng đã cung cấp. Query tối đa 8000 ký tự; hồ sơ ứng viên tối đa 20000, chứa bài hoạt động trong cùng hiệp hội và ngành nghề của doanh nghiệp. Không có điểm số có trọng số riêng cho từng tiêu chí hay quy đổi đơn vị tự động. Điểm là độ liên quan/tương đồng doanh nghiệp, không phải xác suất giao dịch thành công.

`relatedPost` (businessNeedId/title/direction) là bài đối ứng được chọn theo từ khóa làm dẫn chứng. Nhận xét tiếng Việt dùng prompt recommendation.explanation v2; dữ liệu thiếu không đồng nghĩa không đáp ứng, chứng nhận tự khai chưa được xác minh. Backend lấy bằng chứng được phép đọc, không dùng tin nhắn/tài liệu riêng. Thay đổi cách tạo hồ sơ và bằng chứng tăng khóa phiên bản để không dùng lại cache cũ. Thành công được tái sử dụng theo snapshot; lỗi/hủy cho phép thử lại bằng attempt key kế tiếp, không tự gọi vòng lặp.

## Migration và triển khai

Migration `20261019005338_SimplifyBusinessNeedForm` bỏ 8 cột BusinessNeed: OfferingName, IndustryId, IndustryName, Requirements, PriceMode, PriceTo, ValidFrom, ValidUntil; đổi PriceFrom thành Price. Không xóa bảng, bài đăng hay liên kết hiệp hội.

Trước khi bỏ cột, tên sản phẩm/ngành, yêu cầu và khoảng giá cũ được nối vào mô tả. Giá cố định giữ nguyên; khoảng giá không bị lấy một đầu mốc làm giá cố định. Bài ACTIVE hẹn tương lai chuyển PAUSED, ACTIVE quá hạn hoặc EXPIRED chuyển CLOSED; yêu cầu trả hạn mức được ghi cùng transaction vào outbox có retry. Tăng Version để client cũ không ghi đè dữ liệu sau nâng cấp. Muốn khôi phục đầy đủ schema/dữ liệu cũ phải dùng bản sao lưu đã kiểm tra; Down chỉ tái lập schema và ánh xạ giá hiện tại.

Cần triển khai Web, Mobile và B2B cùng hợp đồng mới; khởi động lại Company để bỏ endpoint tra cứu ngành riêng cho bài đã không còn người gọi. AI không đổi schema hay model. Các migration lịch sử được giữ phục vụ triển khai DB từ đầu.
