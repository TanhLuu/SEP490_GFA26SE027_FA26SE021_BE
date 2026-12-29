# Bài đăng B2B rút gọn và đơn vị tính

Form chính gồm: Muốn mua/Muốn bán, tiêu đề, mô tả và hiệp hội đăng bài. Tên sản phẩm, chứng nhận và yêu cầu được ghi trong tiêu đề/mô tả; quy cách ngắn có ô riêng `trade.specification` (07/11/2026). Không có ô phân loại ngành nghề riêng của bài. Ngành nghề doanh nghiệp và CRUD ngành nghề của SA không thay đổi.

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
| specification | Quy cách ngắn, tối đa 300 ký tự, không ký tự điều khiển; hiển thị cạnh bài đối tác, không so sánh tự động. Lỗi INVALID_NEED_SPECIFICATION |
| minOrderQuantity | Đơn tối thiểu, chỉ bài SELL; cần quantity; 0 < giá trị ≤ quantity; tối đa 3 số thập phân; cùng đơn vị với bài. Lỗi INVALID_NEED_MIN_ORDER |
| packContentQuantity / packContentUnitId | Quy cách đóng gói "1 [unitId] = packContentQuantity [packContentUnitId]"; hai trường cùng có hoặc cùng trống; số dương, 3 số thập phân; cần unitId; khác unitId. Lỗi INVALID_NEED_PACKAGING. Không cho khai khi unitId là đơn vị chuẩn (có hoặc làm đơn vị gốc): NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT |

Response có `trade`, `unitName` và `packContentUnitName` ở cấp bài. Không nhận tên đơn vị từ client. Khi sửa không gửi trade thì giữ thông tin cũ; gửi trade={} xóa thông tin tùy chọn. Đơn vị ngừng sử dụng vẫn hiển thị trên bài đã dùng, không được chọn mới. Payload chứa trường đã bỏ bị từ chối 400, không âm thầm bỏ qua.

Không còn lịch hiển thị bài. Bản nháp được công bố ngay khi chủ bài bấm Công bố; tạm ẩn hoặc đóng bằng thao tác chủ động. Trạng thái bài chỉ gồm DRAFT, ACTIVE, PAUSED, CLOSED. Thời gian giao hàng không làm bài tự hết hạn.

## Danh mục đơn vị

Backend B2B sở hữu MeasurementUnit. SA quản lý `/api/admin/measurement-units`; doanh nghiệp đọc đơn vị hoạt động tại `/api/measurement-units`. GET nhận search/page/pageSize; SA thêm active tùy chọn. POST/PUT nhận name, isActive, baseUnitId?, factorToBase?; PUT bắt buộc expectedVersion. Item trả thêm baseUnitId, baseUnitName, factorToBase và isStandard (có quy đổi chuẩn hoặc là đơn vị gốc của đơn vị khác; form ẩn ô đóng gói với đơn vị này). DELETE `/{id}?expectedVersion=`. Mã do Backend sinh DVT-<UUID viết hoa không dấu gạch>, bất biến; không nhận code trong payload ghi. Xóa đơn vị đã được tham chiếu (đơn vị bài, đơn vị trong quy cách đóng gói, hoặc đơn vị gốc của đơn vị khác) trả 409 MEASUREMENT_UNIT_IN_USE; có thể ngừng sử dụng. Mã cũ được giữ, bài hiển thị tên hiện tại. Client không hardcode đơn vị.

Quy đổi chuẩn: một đơn vị khai baseUnitId và factorToBase (1 tấn = 1000 kg). Chỉ một cấp: đơn vị gốc không có gốc, đơn vị đang làm gốc không được gán gốc, không tự làm gốc của chính mình; factor > 0, tối đa 10 số thập phân. Lỗi INVALID_MEASUREMENT_UNIT_CONVERSION. Migration `AddTradeSpecificationsAndUnitConversion` nạp sẵn danh mục chuẩn (mã `DVT-STD-…`): khối lượng (gốc kg: mg, g, yến, tạ, tấn, pound, ounce khối lượng), thể tích (gốc lít: ml, m³, fl oz Mỹ, gallon Mỹ, thùng dầu), chiều dài (gốc m: mm, cm, km, inch, foot, yard), diện tích (gốc m²: cm², ha, km², ft²), đếm (gốc cái: tá; gốc quả: trái), năng lượng (gốc kWh: Wh, MWh), container (gốc TEU: 20 feet = 1, 40 feet = 2), cùng các đơn vị không quy đổi (chiếc, con, cây, viên, tờ, bộ, đôi, cặp, bó, tấm, thanh, thùng, hộp, bao, gói, túi, kiện, chai, lon, can, phuy, két, khay, vỉ, lọ, ống, cuộn, ram, sọt, pallet, lô, giờ, ngày, tuần, tháng, năm, lượt, chuyến, suất). Đơn vị cùng tên/bí danh đã có được dùng lại, quy đổi SA đã đặt không bị ghi đè; chạy lại không tạo trùng. Cố ý không nạp: chục, sào, mẫu, công, lạng, cân ta, giạ, thúng, "ton"; không quy đổi khối lượng ↔ thể tích, cái ↔ chiếc, giờ ↔ ngày ↔ tháng.

SA được xác minh từ IAM với SUPER_ADMIN @ PLATFORM và MFA, không dựa vào giao diện. Bài chỉ công bố/đọc được trong hiệp hội đã chọn khi cả hai doanh nghiệp và tư cách hội viên đều hoạt động. Các kiểm tra quyền, gói và hạn mức giữ nguyên.

## Gợi ý và nhận xét

Hệ thống chỉ so bài BUY với bài SELL còn hiệu lực trong cùng hiệp hội và trong phạm vi người xem có
quyền. Bài đối ứng phải thuộc doanh nghiệp hội viên đủ điều kiện; bài đã ẩn, hết hạn hoặc bị loại không
được đưa vào gợi ý. Hồ sơ giới thiệu doanh nghiệp không thay thế bài giao dịch.

Xếp hạng dựa trên tiêu đề, chiều BUY/SELL, danh mục, quy cách sản phẩm và mô tả bài. Tìm kiếm dùng
embedding khi khả dụng, kết hợp PostgreSQL FTS; nếu không có embedding thì dùng FTS. Giá, số lượng,
đơn vị, thời gian và địa điểm không được trộn vào điểm liên quan sản phẩm. Sau bước tìm ứng viên, AI
kiểm tra từng cặp xem hàng hóa/dịch vụ bên SELL có trực tiếp đáp ứng bài BUY không; danh mục con đã biết
mà xung đột sẽ bị loại. Đây là gợi ý, không phải xác nhận chất lượng hay cam kết giao dịch.

`scoreKind` phân biệt `EMBEDDING_COSINE`, `LEXICAL_FTS` và `BASIC_KEYWORD`. Trên danh sách lưu,
`rankingMethod=BASIC_KEYWORD` báo rằng kết quả hiện tại chỉ xếp theo từ khóa, chưa được AI xác minh cùng
sản phẩm. Danh sách dự phòng không có nhận xét AI hoặc `supplyPlan`; người dùng cần xác nhận mặt hàng
và quy cách với đối tác. Khi đang có danh sách AI đã xác minh còn hiệu lực, lỗi làm mới giữ danh sách
đó và báo trạng thái lỗi thay vì thay bằng kết quả dự phòng.

`relatedPost` xác định đúng bài BUY/SELL đã ghép, gồm mã bài và phiên bản. B2B kiểm tra lại quyền,
trạng thái và phiên bản trước khi hiển thị; nếu dữ liệu đổi giữa lúc xếp hạng thì yêu cầu cập nhật thay
vì lưu danh sách rỗng giả. Nhận xét AI chỉ dựa trên đúng bài và phiên bản đã ghép, không quyết định thứ
hạng. Điểm liên quan không phải xác suất thành công.

`conditions` đối chiếu PRICE, QUANTITY, MIN_ORDER (khi bài bán có đơn tối thiểu) và TIME thành
`MET`/`NOT_MET`/`UNKNOWN`. Thiếu dữ liệu hoặc không quy đổi được thì `UNKNOWN`. Số lượng được quy đổi qua
quy cách đóng gói đã khai báo rồi qua đơn vị chuẩn của danh mục khi có; không suy đoán quy cách còn
thiếu. Điều kiện này được trình bày riêng với điểm liên quan và vẫn cần hai bên xác nhận.

`relatedPost.specification` là quy cách của bài đối tác. `supplyPlan` là phương án tham khảo từ danh sách
AI đã xác minh, có thể gom nguồn cung hoặc phân phối lô hàng; nó không đặt hàng, giữ hàng hay gửi lời
mời. Khi danh sách đang `PENDING` hoặc chỉ có xếp hạng từ khóa, `supplyPlan` là `null`.

Vector được lưu theo đoạn và model. Khi bài chưa được lập chỉ mục đầy đủ, API trả
`AI_MATCHING_INDEXING_IN_PROGRESS` để worker thử lại; giao diện không diễn giải trạng thái này thành
“không tìm thấy”. Chi tiết thuật toán, migration và giới hạn kiểm chứng ở
`docs/nghiep-vu/GHEP-DOI-TAC-B2B.md` của BE.

## Migration và triển khai

Migration `20261019005338_SimplifyBusinessNeedForm` bỏ 8 cột BusinessNeed: OfferingName, IndustryId, IndustryName, Requirements, PriceMode, PriceTo, ValidFrom, ValidUntil; đổi PriceFrom thành Price. Không xóa bảng, bài đăng hay liên kết hiệp hội.

Trước khi bỏ cột, tên sản phẩm/ngành, yêu cầu và khoảng giá cũ được nối vào mô tả. Giá cố định giữ nguyên; khoảng giá không bị lấy một đầu mốc làm giá cố định. Bài ACTIVE hẹn tương lai chuyển PAUSED, ACTIVE quá hạn hoặc EXPIRED chuyển CLOSED; yêu cầu trả hạn mức được ghi cùng transaction vào outbox có retry. Tăng Version để client cũ không ghi đè dữ liệu sau nâng cấp. Muốn khôi phục đầy đủ schema/dữ liệu cũ phải dùng bản sao lưu đã kiểm tra; Down chỉ tái lập schema và ánh xạ giá hiện tại.

Cần triển khai Web, Mobile và B2B cùng hợp đồng mới; khởi động lại Company để bỏ endpoint tra cứu ngành riêng cho bài đã không còn người gọi. Model AI giữ nguyên; schema ghép đối tác được bổ sung theo tài liệu GHEP-DOI-TAC-B2B.md. Các migration lịch sử được giữ phục vụ triển khai DB từ đầu.
