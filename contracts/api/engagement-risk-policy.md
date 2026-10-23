# Điểm hoạt động hội viên — engagement-risk-v3

Điểm phản ánh hoạt động trong 30 ngày, không phải xác suất rời hiệp hội.
Tình trạng gói và gia hạn được theo dõi riêng, không cộng hoặc trừ điểm.

## Tiêu chí mặc định

| Mã | Tiêu chí | Trọng số | Giới hạn đếm |
|---|---|---:|---:|
| OWNER_SIGNED_IN | Đăng nhập ứng dụng | 15 | 1 |
| EVENTS_ATTENDED | Check-in sự kiện | 10 | 3 |
| COMMUNITY_PARTICIPATIONS | Khảo sát không ẩn danh và biểu quyết | 5 | 2 |
| B2B_POSTS_PUBLISHED | Bài Muốn Mua/Muốn Bán đăng lần đầu | 5 | 3 |
| B2B_CONNECTIONS_MADE | Kết nối B2B được chấp nhận | 10 | 3 |

Đăng nhập là hoạt động toàn nền tảng. Sự kiện đếm theo sự kiện khác nhau, không theo số lần quét.
Khảo sát và biểu quyết dùng chung giới hạn, không đọc câu trả lời hoặc lá phiếu.
B2B chỉ lấy số lượng có phạm vi hiệp hội, không lấy đối tác, tin nhắn hay lịch hẹn.
Bài private/draft không được tính. Tạm dừng rồi kích hoạt lại không tạo thêm lượt đăng đầu tiên.

## Tính điểm

- Kỳ 30 ngày, điểm nền 0. Trọng số tối đa hai chữ số thập phân; cap là số nguyên 1–1.000.000.
- Điểm thô = tổng `weight × min(value, cap thực tế)` của tiêu chí áp dụng.
- Với sự kiện/khảo sát/biểu quyết, cap thực tế không vượt số cơ hội hội viên có thể tham gia
  trong chính các kỳ PAID, đúng đối tượng/gói. Không tính cơ hội trước ngày gia nhập hoặc trong khoảng gián đoạn.
- Mẫu số = tổng `weight × cap thực tế` của tiêu chí áp dụng.
  Điểm = điểm thô / mẫu số × 100, làm tròn hai chữ số thập phân. Mẫu số mặc định tối đa 100.
- Không có cơ hội hoặc không có quyền dùng tính năng: loại tiêu chí khỏi mẫu số.
  Chỉ có đăng nhập hoặc không có mẫu số: `score=null`, `riskLevel=UNKNOWN`, hiện “Chưa đủ dữ liệu”.
- Có cơ hội nhưng không tham gia có thể nhận 0 thật. Service lỗi/thiếu trường trả lỗi, không tự tính thành 0.
- Ngưỡng mặc định: từ 70 → LOW (hoạt động cao), từ 40 → MEDIUM, dưới 40 → HIGH (hoạt động thấp).
  Đây là quy ước nghiệp vụ, không phải dự đoán đã được kiểm chứng thống kê.

## API Web (Gateway prefix `/insights-audit`)

| Quyền | Phương thức | Đường dẫn |
|---|---|---|
| SA | GET | `/api/admin/insights/engagement-signals` |
| SA | PUT | `/api/admin/insights/engagement-signals/{code}` |
| SA | GET / PUT | `/api/admin/insights/engagement-policy` |
| AA / nhân sự có INSIGHTS_REPORT_READ | GET | `/api/insights/tenants/{tenantId}/engagement-signals` và `/engagement-policy` |
| AA | PUT / DELETE | `/api/insights/tenants/{tenantId}/engagement-policy` |
| AA / nhân sự có INSIGHTS_REPORT_READ | GET | `/api/insights/tenants/{tenantId}/engagement?riskLevel=LOW|MEDIUM|HIGH|UNKNOWN` |
| Cùng quyền đọc | POST | `/api/insights/tenants/{tenantId}/engagement/{companyId}/analyze` |
| Cùng quyền đọc, có AI_ACCESS | POST | `/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` |

Phân tích và AI giải thích dùng ADVANCED_ANALYTICS; giải thích chịu hạn mức tháng, không phụ thuộc AI_ACCESS. BE kiểm tra scope/quyền.
SA sửa metadata tiêu chí có sẵn; đã bỏ POST tạo tín hiệu tùy ý. Mã/source/direction phải khớp điểm đo thật.
Chính sách giữ cấu hình trọng số, cap, ngưỡng, lịch tự động, số ngày nhắc gia hạn và expectedVersion;
`windowDays=30`, `baseScore=0`.

Projection thêm `score: number|null`, `availablePoints`, `renewalStatus: ACTIVE|EXPIRING|EXPIRED|NONE`,
`membershipEndsAt: string|null`, `renewed`; `contributionsJson=[{code,value,points,available}]`.
PolicyVersion có tiền tố `activity-v3:`. Web hiện điểm và gia hạn riêng; không gọi AI khi UNKNOWN.
Mobile chỉ phục vụ Business, không có màn quản trị engagement nên không thêm màn AA/SA.

## Nguồn nội bộ

Insights đọc Company trước để xác minh membership. Company trả `signals={}`, `membershipId`,
`availability`, `renewal={status,endsAt,renewed}`, `membershipPeriods=[{start,end,packageId}]`.
Gia hạn dựa kỳ PAID hiện tại và kỳ nối tiếp, không dựa riêng Membership.EndsAt đã được kéo dài.
Sau đó đọc IAM, Community, B2B qua `GET /api/internal/insights/engagement-signals/{companyId}?tenantId&start&end`.
Community nhận thêm membershipId và membershipPeriods JSON (tối đa 64 khoảng/16 KiB), trả availability/opportunityCounts.
Không nhận số đếm từ browser. Billing không còn endpoint engagement; báo cáo tài chính và thanh toán giữ nguyên.

AI tính qua `POST /internal/ai/engagement/risk/v2`, thuật toán `engagement-risk-v3`, không gọi provider/không dùng token.
Đã gỡ HTTP/RPC risk-v1 và source API `/engagement` cũ.
Automation lấy ACTIVE/EXPIRED có lịch sử PAID, loại hội viên đã rời/bị hủy/chưa trả phí;
worker mặc định 15 phút, policy mặc định tính lại 24 giờ.
AI giải thích chỉ dùng số liệu đã xác minh và hồ sơ cùng tenant; không thay đổi trạng thái nghiệp vụ.
Thiếu dữ liệu trả `422 ENGAGEMENT_DATA_INSUFFICIENT` trước khi gọi model.

## DB và seed

- B2B `20261015030120_TrackBusinessNeedFirstPublication`: thêm PublishedAt và index.
  Bài cũ ưu tiên activation event đầu tiên; thiếu event thì ACTIVE/PAUSED/EXPIRED dùng UpdatedAt gần đúng,
  CLOSED không có bằng chứng giữ NULL. Bài mới ghi thời điểm đăng lần đầu chính xác.
- B2B `20261015032719_ExcludePrivateBusinessNeedPublication`: xóa mốc công khai của bài PRIVATE.
  Bài riêng tư chuyển sang công khai khi đang ACTIVE ghi mốc lần đầu; scope hiệp hội được thêm sau mốc này
  không được nhận điểm hồi tố. PublishedAt là mốc công bố/kích hoạt, không phải bằng chứng bài đã được xem.
- Insights `20261015030849_ActivityEngagementScoring`: thay 14 tiêu chí bằng 5, chuẩn hóa mọi policy,
  thêm trường mẫu số/gia hạn, cho phép điểm NULL/UNKNOWN. Điểm tổng hợp cũ được đánh dấu cần tính lại.
- AI `f23c8519a604`: thêm available_points và CHECK cho v3/UNKNOWN. Giữ nguyên lịch sử AI cũ;
  các ràng buộc v1/v2 còn lại chỉ phục vụ lịch sử, không phải đường phân tích đang chạy.
- Seed ghi PublishedAt cho bài mẫu; không tự tạo điểm hoạt động/kết quả phân tích AI giả.
  Điểm được tạo qua luồng phân tích thật; không cần chạy lại toàn bộ seed.

## Kiểm chứng local ngày 15/10/2026

Cả bốn migration trên đã apply. DB có 5 tiêu chí, 5 trọng số mặc định, tổng tối đa 100;
hai projection cũ đã được đánh dấu cần tính lại. Giữ nguyên 2 bài B2B và 15 bản ghi lịch sử AI.
EF xác nhận model Insights/B2B không còn thay đổi chưa có migration.

| Kiểm tra | Kết quả |
|---|---|
| Company unit | 93/93 |
| Community unit | 35/35 |
| B2B unit | 34/34 |
| Insights unit | 118/118 |
| Billing unit | 90/90 |
| Notification unit | 28/28 |
| AI thuần, HTTP/gRPC giả lập, contract | 75/75 |
| Web toàn suite | 341/341; test riêng Insights sau chỉnh cap: 31/31 |
| Web TypeScript / ESLint / production build | Pass; còn cảnh báo kích thước bundle |

Các solution .NET bị ảnh hưởng và Bootstrap build Release thành công.
Probe dùng connection chỉ đọc đã chạy truy vấn EF thật của Company, Community, B2B, IAM và Insights.
Một hội viên local có login=0, check-in=1, khảo sát/biểu quyết=2, bài B2B=1, kết nối=1;
cơ hội hợp lệ gồm 1 sự kiện và 3 khảo sát/biểu quyết. Bộ tính cho 35/80 = 43,75/100, MEDIUM.
Probe không ghi kết quả này vào DB và không gọi provider AI.

Chưa kiểm chứng toàn luồng trên trình duyệt hoặc gọi model thật sau thay đổi.
Suite integration AI dừng ở guard yêu cầu DB cô lập trước khi thao tác DB; không bật guard,
không tạo/reset DB, không chạy các suite .NET integration có DB. Mobile không có màn/API quản trị này.

Sau khi lấy code, restart Company, Community, B2B, Billing, Platform Tenant, Insights, Notification và AI.
Tại Web mở “Điểm hoạt động”, bấm “Tính lại” hoặc chờ automation. Kết quả cũ không được tiếp tục hiển thị
như điểm theo quy tắc mới. Chưa commit/push và chưa chạy lại toàn bộ seed.
