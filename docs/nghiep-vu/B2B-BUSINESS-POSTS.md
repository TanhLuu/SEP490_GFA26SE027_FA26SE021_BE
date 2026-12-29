# B2B giữa doanh nghiệp

## Luồng hiện tại

1. Business tạo **Bài đăng B2B**, chọn **Muốn mua (BUY)** hoặc **Muốn bán (SELL)**.
2. Bài mới là bản nháp. Business công bố, sửa, tạm dừng hoặc đóng bài của mình.
3. Business khác thấy bài trong “Bài đăng phù hợp” khi được matching chọn, hoặc tự tìm bài theo phạm vi hiển thị; có thể lưu bài và gửi yêu cầu kết nối.
4. Chủ doanh nghiệp nhận yêu cầu chấp nhận/từ chối. Chỉ khi kết nối được chấp nhận, hai bên mới nhắn tin và hẹn gặp.
5. Gợi ý đối tác xét nội dung bài, hồ sơ/năng lực doanh nghiệp và bài đang công bố. Gợi ý không tự tạo hoặc chấp nhận kết nối.

**AA** quản lý quyền lợi/hạn mức trong gói hội viên và xem thống kê B2B. AA không đăng cơ hội, giới thiệu hay duyệt kết nối thay Business.

## API

Tất cả đi qua Gateway, prefix `/b2b-networking`. Các đường dẫn sau nằm trong B2B service:

| API | Tác dụng | Người dùng |
|---|---|---|
| GET/POST `/api/companies/{companyId}/b2b/needs` | Bài của tôi / tạo bản nháp | Business Owner của company |
| GET/PUT `/api/companies/{companyId}/b2b/needs/{id}` | Xem / sửa bài của tôi | Chủ bài |
| POST `.../needs/{id}/activate`, `/pause`, `/close` | Quản lý trạng thái | Chủ bài |
| GET `/api/tenants/{tenantId}/b2b/needs` và `/needs/{id}` | Khám phá bài được phép thấy | Business |
| GET/POST `/api/companies/{companyId}/b2b/needs/{id}/recommendations` | Đọc / làm mới gợi ý | Chủ bài |
| GET `/api/companies/{companyId}/b2b/recommended-posts?tenantId=...` | Bài đăng của doanh nghiệp khác phù hợp với mình | Business được matching chọn |
`recommended-posts` đọc kết quả matching đã lưu, trả tên doanh nghiệp, BUY/SELL, giá/số lượng (`trade`, `unitName`) và tiêu đề bài của mình được ghép (`matchedPostTitle`). Tìm bài trong hiệp hội trả thêm `companyName`; gợi ý đối tác trả thêm `trade`, `unitName` trong `relatedPost`. Backend kiểm tra lại phạm vi bài, thời hạn, hội viên ACTIVE, cặp bị chặn và gợi ý đã bị ẩn. API chỉ đọc, không tạo quan hệ và không gọi provider AI.

Tên kỹ thuật `BusinessNeed`, `/needs` giữ nguyên để dùng một nguồn bài đăng. Web/Mobile hiển thị “Bài đăng B2B”. Các API cơ hội, lời mời tham gia cơ hội và giới thiệu do AA đã được gỡ. Giới thiệu giữa Business với Business vẫn giữ; không tạo quan hệ kết nối tự động.

Phạm vi hiển thị, trạng thái doanh nghiệp/hội viên, gói B2B và hạn mức hội viên vẫn được kiểm tra ở Backend. PRIVATE không tham gia tìm kiếm/gợi ý. Không đưa bài riêng tư, hết hạn hoặc tạm dừng vào dữ liệu ứng viên AI.

## Database và migration

- **B2B — `20261014184121_UnifyBusinessB2BPosts`:** gỡ `TradeOpportunity`, `TradeOpportunityRequirement`, `OpportunityInvitation`, `OpportunityRecommendationSet`, `OpportunityRecommendationItem`, `SavedOpportunity`; tạo `SavedPost`; gỡ `BusinessIntroduction.TradeOpportunityId`.
- **B2B — `20261027051419_RemoveSavedPostsAndPostPolicy`:** bỏ chức năng lưu bài và cấu hình thời hạn: xóa bảng `SavedPost`, `BusinessPostPolicy`; thời hạn mặc định là hằng số 30 ngày (`BusinessNeed.DefaultLifetimeDays`).
- Giữ bài `BusinessNeed`; chuyển `FIND_SUPPLIER` thành `BUY`. Phân loại cũ không suy ra được BUY/SELL sẽ làm migration dừng để xử lý có chủ đích.
- Giữ bookmark của bài Business; bỏ bookmark của cơ hội đã gỡ. Migration chỉ tự gỡ cơ hội/giới thiệu AA được xác định bằng marker demo. Gặp dữ liệu thật hoặc kết nối phụ thuộc cơ hội/giới thiệu AA sẽ dừng.
- **IAM — `20261014190500_RetireAssociationB2BPermissions`:** gỡ hai permission AA cũ và các role/scope mapping tương ứng.
- **Insights — `20261014190600_RetireTradeOpportunityMetric`:** gỡ metric/snapshot phái sinh cho cơ hội AA; giữ `BUSINESS_NEEDS` để đếm bài B2B.
- **AI — `d6f204b981a7`:** chỉ nhận subject `NEED`; gỡ kết quả/gợi ý phái sinh `OPPORTUNITY`. Giữ lịch sử execution và token.
- Không đổi bảng connection, conversation, message, meeting hoặc dữ liệu thanh toán.

Dữ liệu mẫu có bài BUY/SELL: `tools/development/demo_seed` (bước `b2b`).

Sau migration, restart B2B, IAM, Insights và AI để các process nạp code mới. Integration suite có tạo DB/container không được chạy trong đợt refactor này.

Kiểm tra local bằng EF trong transaction READ ONLY đã chạy thành công các truy vấn recommended-posts và enrichment cho hai cặp company/tenant hiện có; model không có thay đổi schema chưa được migration.

## Kết quả đợt cập nhật

Cả 4 migration trên đã được áp dụng vào DB local. Đã đối chiếu trước/sau: số bản ghi của 10 bảng bài đăng, kết nối, hội thoại, tin nhắn, lịch hẹn và kết quả hợp tác giữ nguyên. Đã sửa owner 6 bảng gợi ý B2B cũ từ `postgres` về `b2b_networking_user` để tài khoản service có quyền đúng.

| Kiểm tra | Kết quả |
|---|---|
| Build B2B, IAM, Insights (Release, gồm compile IntegrationTests) | Qua, 0 warning / 0 error |
| Unit B2B / IAM / Insights | 20 / 34 / 50 test qua |
| AI không cần DB | 12 test qua |
| Web typecheck / lint / build | Qua; build còn cảnh báo chunk lớn |
| Web Vitest | 325/325 qua |
| Mobile analyzer | Không có lỗi/cảnh báo |
| Mobile test toàn bộ, chạy tuần tự | 154/154 qua |
| Kế hoạch seed B2B/AI đối chiếu cột DB thật | 69 dòng hợp lệ trong memory; không chạy INSERT |

Một test notification Mobile dùng thời gian thực đã fail khi chạy toàn suite song song; chạy riêng 4/4 và toàn suite tuần tự 154/154 đều qua. Không sửa logic notification trong đợt B2B này.

Chưa kiểm thử E2E qua Gateway với hai tài khoản thật hoặc gọi model/provider AI thật. Không chạy integration suite tạo DB/container, không chạy lại toàn bộ seed, không commit/push. Migration lịch sử và test từ chối luồng cũ vẫn giữ để kiểm chứng nâng cấp/loại bỏ quyền; không được xóa chỉ để ripgrep hết tên cũ.
