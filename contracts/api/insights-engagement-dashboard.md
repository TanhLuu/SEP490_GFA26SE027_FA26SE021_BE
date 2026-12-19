# Hỗ trợ hội viên bằng AI

## Làm mới dữ liệu hội viên (nhánh thử local)

- `POST /api/insights/tenants/{tenantId}/engagement/{companyId}/refresh` cập nhật số liệu và phân loại riêng hội viên,
  không sinh nhận xét LLM, không dùng lượt AI phân tích. Trả `{refreshed,evaluatedAt}`; trong 30 giây trả
  `refreshed=false`. Cần quyền chăm sóc hội viên và `ADVANCED_ANALYTICS` như các API engagement hiện có.
- Cần có lần đánh giá toàn hiệp hội trước; nếu chưa có trả `409 ENGAGEMENT_NOT_EVALUATED`.
  Làm mới từng hội viên không đổi thời điểm đánh giá toàn hiệp hội.
- `POST /api/insights/tenants/{tenantId}/engagement/refresh` là API làm mới toàn hiệp hội, tối thiểu 30 giây,
  có giới hạn đồng thời trong tiến trình; Web không gọi API này. `.../evaluations` vẫn giữ giới hạn 10 phút.
- `AI phân tích` thử làm mới hội viên trước khi xếp job và dùng lại facts vừa đọc. Nếu làm mới không được,
  luồng phân tích dùng cơ chế đọc facts và phân loại gần nhất hiện có.
- Không tính điểm danh tại sự kiện `CANCELLING` hoặc `CANCELLED` vào hoạt động tham gia.
- Biến triển khai tùy chọn `AI_FLAG_CHAT_MODEL_CODE` chọn model CHAT riêng cho nhận xét hội viên;
  bỏ trống dùng model chung. Trợ lý tư vấn, Matching và embedding giữ nguyên lựa chọn hiện có.

AA: `GET /insights-audit/api/insights/tenants/{tenantId}/engagement?page=1&size=20` qua Gateway.
Quyền `INSIGHTS_REPORT_READ`, đúng hiệp hội và gói có `ADVANCED_ANALYTICS`. Danh sách lấy roster hội viên từ Company, không phụ thuộc đã từng chạy công thức cũ.

Chăm sóc hội viên chỉ dành cho `ASSOCIATION_ADMIN` hoặc nhân sự `CUSTOM` đúng TENANT có quyền tương ứng. `SUPER_ADMIN` không được đọc danh sách, tạo AI analysis hoặc đọc trạng thái/kết quả job, kể cả khi có `INSIGHTS_REPORT_READ` hoặc yêu cầu nhắm đúng một TENANT; các API này trả `403 FORBIDDEN` cho SA. SA không có menu/route `/admin/insights/engagement`, chỉ quản trị AI tại các trang model/provider, chính sách và thống kê hiện có.

Trang có đúng hai cột nội dung:
- **Tình hình tham gia được ghi nhận**: tên/ngành nghề doanh nghiệp, các sự việc AI tổng hợp, kỳ số liệu và thời điểm phân tích.
- **Gợi ý hỗ trợ hội viên**: hành động AI đề xuất để ban quản trị xem xét; nút **AI phân tích**.

Không có điểm tổng/thành phần, thanh điểm, mức tương tác, nhãn/thống kê/bộ lọc nguy cơ hoặc khung chi tiết điểm. Không đổi sang công thức 4 × 25.
Response `{items,page,size,total,evaluatedAt}`; không có `summary`.
Dòng có `{companyId,membershipId,companyName,industries,analyzedAt,observations,analysisVersion,recommendation,canExplain,assessment,facts}`.
`assessment`: `{observations:[string],suggestedActions:[string]}`. Chỉ nhận hai trường này, không nhận score hoặc mức phân loại.
`recommendation.rationaleText` ghép từ `suggestedActions`. `engagementLevel=UNKNOWN` chỉ là tương thích envelope lưu trữ cũ, không là đánh giá model và không hiển thị.
`facts`: snapshot định danh, khoảng thời gian đo, tên/ngành nghề, hạn hội viên/trạng thái gia hạn, bài chào bán, hóa đơn được cấp quyền và bốn hoạt động `{code,count,opportunities,available}`.

Bốn nguồn hoạt động: EVENTS_ATTENDED, COMMUNITY_PARTICIPATIONS, B2B_POSTS_PUBLISHED, B2B_CONNECTIONS_MADE. Không đọc đăng nhập IAM, không gửi trọng số/ngưỡng.
Cửa sổ 30 ngày kết thúc ở đầu phút hoàn tất gần nhất; FE hiện giờ Việt Nam.
Không có cơ hội/quyền tham gia thì mô tả là không áp dụng/chưa đủ dữ liệu; không kết luận ý thức, quan tâm hoặc ý định gia hạn từ số lượt.
B2B đếm lần kết nối đầu tiên được chấp nhận trong kỳ, có context hiệp hội từ trước/lúc chấp nhận, distinct theo kết nối. Chặn/đóng sau đó không xóa lịch sử; kết nối lại không cộng thêm.
Nguồn lỗi không đổi thành số 0. Billing là ngữ cảnh tùy quyền tài chính, lỗi thì giữ null/chưa biết. Không dùng nội dung tin nhắn/lá phiếu.

Chỉ POST `/api/insights/tenants/{tenantId}/engagement/{companyId}/ai-analysis` với `{clientRequestId}` tạo job.
GET `/api/insights/tenants/{tenantId}/engagement/ai-analysis/jobs/{jobId}` chỉ đọc của đúng người gửi/tenant; kiểm lại quyền tài chính và quyền gói.
Khi xếp hàng, đóng băng raw facts và subjectVersion có phiên bản hợp đồng; expectedLevel=UNKNOWN. Worker gọi LLM qua quota/idempotency/cache hiện có. Prompt `support-v1` yêu cầu hai danh sách nhận xét/gợi ý, không chấm điểm, không dự đoán ý định, không bịa số liệu.
BE kiểm schema, số lượng/độ dài câu, tiếng Việt và số liệu phải có trong facts. Model lỗi → FAILED, không dùng điểm công thức hoặc câu cố định để báo thành công.
Kết quả và facts lưu cùng nhau trong job `assessment_json`, version `member-support-v2`. Trang chỉ đọc kết quả cùng phiên bản, membership và phạm vi tài chính. Kết quả chấm điểm cũ không hiển thị hoặc dùng lại cho trang mới; không tự chạy lại hàng loạt.
Mở trang, phân trang và Tải lại chỉ đọc dữ liệu. Chỉ AI phân tích tạo yêu cầu; idempotency chống trừ hai lần. Cache/replay hợp lệ không tạo lời gọi model hoặc tính lượt mới.

SA quản model/provider, quyền AI của gói và chính sách/hạn mức tại quản lý AI; không cấu hình trọng số chấm điểm.
Worker cộng điểm và API cấu hình công thức đã ngừng trên luồng này. Không còn báo cáo/xuất báo cáo ENGAGEMENT; mã đọc/ghi score và risk_level cùng bộ tính điểm/worker/thông báo/cấu hình runtime cũ đã gỡ. API trả REPORT_NOT_SUPPORTED cho báo cáo cũ; status/download của tệp ENGAGEMENT cũ trả 410.
Không cần migration mới cho thay đổi 24/10 bỏ chấm điểm: tái dùng cột JSON nullable đã được duyệt (Insights `20261024150000_MemberAiAssessment`, AI public `e8a4c2b6d110`, association `d1a5e9f3b711`). Không tạo bảng/xóa dữ liệu.
Gợi ý chỉ để người quản trị xem xét; AI không tự gửi lời mời, thay đổi membership/hóa đơn hoặc thu tiền.

## Xóa hai cột điểm cũ

Migration Insights `20261024170000_RetireMemberScore` trước đây đã bỏ hai cột điểm và constraint `ck_risk_level` của bảng projection cũ. SQL review: `services/insights-audit-service/scripts/retire-member-score-up.sql`; Down chỉ khôi phục cấu trúc, không phục hồi điểm đã xóa. Đã áp vào DB thật ngày 24/10/2026 sau khi người dùng duyệt SQL.

Thiết kế 10/11 bỏ bảng projection cũ và dựng trang từ danh sách hội viên hiện tại của Company-Membership. Tên và ngành nghề lấy từ kết quả phân tích; Web tự tra tên doanh nghiệp theo id. Chưa có kết quả phân tích thì tên trong DTO là null, ngành nghề là mảng rỗng; vẫn cho phân tích nếu membershipId khác Guid.Empty. Migration mới chỉ được tạo và xuất SQL xem trước, chưa áp lên DB dev; Down tạo lại bảng rỗng cùng constraint và RLS, không phục hồi dữ liệu cũ.

Migration `20261024180000_RemoveUnusedEngagementPolicies` loại ba bảng cấu hình policy/weight/signal và mapping/seed tương ứng. SQL Up đã được người dùng duyệt và áp vào DB thật ngày 24/10/2026; Down giữ để phục hồi cấu trúc rỗng. Các cột snapshot/ML ngoài phạm vi ba bảng giữ nguyên.

## Phân loại hội viên có khả năng không gia hạn (08/11/2026)

Bổ sung theo đơn đăng ký đề tài: "flag inactive member corporations at risk of non-renewal", mô hình Logistic Regression, cảnh báo về hệ thống. Phần nhận xét/gợi ý của LLM ở trên giữ nguyên; mô hình học máy chỉ phân loại, không viết nội dung.

**Mô hình (ai-service).**
- Đặc trưng `member-renewal-v4`, 12 số: log(1+số lượt) của 4 hoạt động trong 30 ngày (sự kiện, khảo sát/biểu quyết, bài giao thương, kết nối), mức thay đổi so với 30 ngày trước, số tháng còn lại tới hết kỳ (không có ngày hết hạn = 12), tỷ lệ tham gia sự kiện và khảo sát/biểu quyết trên số cơ hội, số kênh áp dụng, mức thay đổi dài hạn, có quyền đăng bài và có kênh kết nối hay không. Chỉ phục vụ model đúng phiên bản này; model cũ bị xóa khi migrate.
- Nhãn: 1 = không gia hạn khi hết kỳ.
- `scripts/train_engagement_model.py` chỉ huấn luyện hồi quy logistic trên các nhóm doanh nghiệp tách rời 70/15/15, chọn ngưỡng trên tập kiểm định, đo một lần trên tập kiểm tra (chi tiết ở `docs/MEMBER-RENEWAL-TRAINING.md`).
- Mô hình xuất JSON (hệ số, trung bình, độ lệch chuẩn, hệ số chặn), không pickle; suy luận khớp scikit-learn tới 1e-9.
- Bảng `ai_engagement_models` (public), mỗi lúc một bản `is_active`. Bản huấn luyện trên dữ liệu mô phỏng mang cờ `synthetic` và trang hiển thị cảnh báo.
- `POST /internal/ai/engagement/classify` chỉ cho insights-audit-service (kid Insights, scope `ai.engagement.classify`, đúng tenant). Vào: tối đa 500 hội viên `{subject_id, events_attended, community_participations, b2b_posts_published, b2b_connections_made (null = không áp dụng), previous_total, days_to_term_end}`. Ra: `NEEDS_ATTENTION | NORMAL | INSUFFICIENT_DATA`, xác suất, tối đa 3 lý do (đặc trưng có tác động mạnh nhất theo hồi quy logistic, cùng chiều quyết định; không lấy hoạt động không áp dụng), thông tin mô hình. Không có mô hình đang dùng → 503 `AI_ENGAGEMENT_MODEL_UNAVAILABLE`.

**Insights.**
- Bảng `engagement_evaluations` (mỗi hiệp hội một lần/ngày giờ Việt Nam, chạy lại trong ngày thay thế) và `member_engagement_flags` (một dòng/hội viên/ngày: phân loại, xác suất, số liệu kỳ này và kỳ trước, lý do tiếng Việt kèm số liệu thật, thời điểm cảnh báo). Có RLS `bizconnect_tenant_isolation`.
- Worker `EngagementFlags:Schedule` (mặc định tắt, Development bật, 24 giờ/lần) chạy `EvaluateEngagementFlagsCommand` cho các hiệp hội đã biết; cần gói `ADVANCED_ANALYTICS`.
- Hội viên đã gia hạn → NORMAL không qua mô hình; không có hoạt động nào áp dụng → INSUFFICIENT_DATA; nguồn của một hội viên lỗi → bỏ qua hội viên đó, giữ cờ cũ; bộ phân loại lỗi → không lưu gì.
- Cảnh báo in-app `MEMBER_ENGAGEMENT_HIGH_RISK` (objectType `MEMBER_ENGAGEMENT`) tới quản trị hiệp hội, chỉ khi hội viên **mới** chuyển sang cần quan tâm; một thông báo/hiệp hội/ngày.
- `GET .../engagement?classification=&sort=name|attention|term_end` trả thêm `flag` mỗi dòng, `summary` (cần quan tâm, sắp hết hạn 30 ngày, có hoạt động, so với tháng/30 ngày trước, lần đánh giá gần nhất) và `model`.
- `POST .../engagement/evaluations`: quản trị hiệp hội đánh giá lại ngay; cách lần trước ít nhất 10 phút (429 `ENGAGEMENT_EVALUATION_TOO_SOON`). SA bị từ chối như các API chăm sóc hội viên khác.

Mục "Không có điểm tổng/... nhãn/thống kê/bộ lọc nguy cơ" ở trên được thay bằng phân loại này: vẫn không có điểm 0–100 hay công thức trọng số tự đặt; nhãn đến từ mô hình đã huấn luyện, có giải thích và có cảnh báo khi mô hình chỉ học trên dữ liệu mô phỏng.

**Bổ sung cùng ngày.**
- Người nhận cảnh báo (IAM `tenant-administrators`): quản trị hiệp hội **và** tài khoản có vai trò tùy chỉnh của chính hiệp hội đang cấp `INSIGHTS_REPORT_READ` (gán còn hiệu lực, vai trò ACTIVE, tài khoản ACTIVE).
- "AI phân tích" gửi thêm `model_classification {result, reasons, evaluated_at}` lấy từ cờ mới nhất của đúng membership (không gửi xác suất). Prompt `support-v2`: LLM không tự phân loại; khi `NEEDS_ATTENTION` thì nêu nhóm và lý do chính, gợi ý ưu tiên đúng lý do. ai-service từ chối `model_classification` sai dạng (`AI_ENGAGEMENT_INVALID_INPUT`). Bộ kiểm tra số liệu giữ nguyên: số trong câu trả lời phải có trong dữ liệu (kể cả số trong lý do), không nêu phần trăm.

**Quản trị trên giao diện (Super Admin, 08/11/2026).** Trang *Quản trị AI → Mô hình phân loại hội viên* (`/admin/ai/engagement-models`).
- Mô hình: Platform `GET/POST /api/admin/platform/ai/engagement-models`, `.../train`, `.../{id}/activate`, `PUT .../{id}/threshold` → ai-service `/internal/ai/admin/engagement-models/*`. Huấn luyện trên dữ liệu mô phỏng hoặc CSV kết quả gia hạn (≤ 2 MB), tham số LR C, số cây/độ sâu/mẫu lá RF, seed, số doanh nghiệp mô phỏng; lưu tác giả, nguồn, tham số và đường cong độ chính xác/độ phủ theo ngưỡng (tập kiểm định). Ngưỡng có thể chỉnh tay (0,05–0,95) hoặc trở về ngưỡng máy đề xuất. Cột mới của `ai_engagement_models`: `trained_threshold, threshold_source, threshold_curve, source, parameters, created_by_account_id` (migration `d8a2c4e6f135`). scikit-learn thành phụ thuộc chạy của ai-service.
- Lịch: Insights `GET/PUT /api/admin/insights/engagement-schedule` (SA, kiểm phiên bản), bảng `engagement_schedule_settings` một dòng (mặc định bật, 24 giờ, 02:00 giờ Việt Nam). Worker đọc lịch mỗi 5 phút; `EngagementFlags:Worker:Enabled` chỉ là công tắc tiến trình.

**Mô hình chung, hiệp hội tự quyết dữ liệu và độ nhạy (08/11/2026).**
- Insights bảng `engagement_tenant_settings` (RLS): `share_for_training` (mặc định không), `threshold` riêng 0,05–0,95 hoặc null = theo mô hình chung. `GET/PUT /api/insights/tenants/{t}/engagement/settings`: đọc cho người chăm sóc hội viên, sửa chỉ `ASSOCIATION_ADMIN`, kiểm phiên bản (409 `ENGAGEMENT_SETTINGS_CONFLICT`).
- Khi phân loại, Insights gửi `threshold` riêng; ai-service trả `applied_threshold`. Trang hiệp hội hiện ngưỡng đang áp dụng.
- `GET /api/admin/insights/engagement-training-data` (SA): từ lịch sử phân loại 2 năm của các hiệp hội đồng ý, mỗi kỳ hội viên đã kết thúc ≥ 30 ngày cho một dòng: quan sát 15–45 ngày trước hạn (gần 30 nhất, chưa gia hạn) và kết quả (0 = có lần phân loại sau cho thấy đã gia hạn/kỳ mới; 1 = hiệp hội được đánh giá 8–30 ngày sau hạn mà không còn hội viên; không xác định thì bỏ). Mã doanh nghiệp băm SHA-256 một chiều, không có mã hiệp hội; tối đa 30.000 dòng.
- Trang SA chọn nguồn "Dữ liệu thật từ các hiệp hội đồng ý chia sẻ": tải dữ liệu trên, báo thiếu nếu chưa đủ ngưỡng tối thiểu, gửi huấn luyện với `source = OBSERVED` (ai-service migration `e1b3d5f7a926`).
