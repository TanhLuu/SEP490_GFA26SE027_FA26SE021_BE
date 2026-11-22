# AI giải thích kết quả: xử lý nền và thời gian phản hồi

Cập nhật ngày 15/10/2026. Áp dụng cho nút **AI giải thích kết quả** tại trang Điểm hoạt động của Hiệp hội trên Web.

## Luồng mới

1. Web gửi yêu cầu. Insights lưu tác vụ vào PostgreSQL rồi trả `202` cùng `jobId`.
2. Worker kiểm tra gói có `ADVANCED_ANALYTICS`, lấy số liệu đã xác minh rồi gọi AI.
3. Web đọc trạng thái mỗi 2 giây. Người dùng vẫn sử dụng được trang trong lúc chờ.
4. Khi hoàn tất, Web tự hiển thị nội dung. Nếu lỗi, hiển thị lý do phù hợp và cho thử lại.

Gửi lại khi mất mạng dùng cùng mã yêu cầu. Tải lại trang theo dõi cùng tác vụ; không tự tạo phân tích mới.
Chỉ lưu mã yêu cầu/tác vụ trong sessionStorage, không lưu nội dung AI.
Tác vụ được giới hạn theo người yêu cầu và hiệp hội, tối đa 3 tác vụ đang chờ/chạy mỗi người trong một hiệp hội.
Worker có lease, heartbeat và phục hồi khi process dừng. Lần phục hồi giữ nguyên số liệu và khóa idempotency,
không tự gửi lại một lệnh provider đã có kết quả không rõ ràng bằng khóa mới.
Kết quả hoàn tất kiểm tra lại quyền lợi gói trước khi trả về.

## API

Prefix: `/api/insights/tenants/{tenantId}/engagement`.

| API | Tác dụng |
|---|---|
| `POST /{companyId}/ai-analysis` với `{clientRequestId}` | Tạo hoặc lấy lại cùng tác vụ; `202` khi đang xử lý, `200` khi đã kết thúc |
| `GET /ai-analysis/jobs/{jobId}` | Xem `QUEUED`, `RUNNING`, `SUCCEEDED` hoặc `FAILED` |

GET chỉ cho người đã yêu cầu trong cùng tenant và có quyền `INSIGHTS_REPORT_READ`.
Đây là thay đổi contract của POST hiện có: client phải đọc trạng thái để lấy nội dung.
Mobile hiện không có màn quản trị AA này nên không bổ sung màn hình Mobile.

## Cache và giới hạn sinh nội dung

- Cache mặc định 300 giây, được kiểm tra trước truy xuất embedding hoặc gọi model.
- Khóa cache bao gồm tenant, doanh nghiệp, số liệu, phiên bản prompt, nguồn dữ liệu còn hoạt động/chưa hết hạn,
  cấu hình provider/model và chính sách AI của gói. Thay đổi một phần sẽ không dùng cache cũ cho yêu cầu mới.
- Mỗi lần đọc cache vẫn xác minh quyền AI còn hiệu lực. Một mã yêu cầu cũ chỉ trả kết quả lịch sử của chính yêu cầu đó;
  dùng lại mã với số liệu khác bị từ chối.
- Lần dùng cache không gọi provider, không tính thêm lượt phân tích. Bản ghi execution có provider/model trống, resolution_kind=CACHE.
  Cache dùng lại giữ nguyên thời điểm hết hạn gốc, không kéo dài thời gian sống theo mỗi lượt đọc.
- Giải thích gồm 2–4 câu tiếng Việt; trần đầu ra lấy từ revision chính sách SA và khả năng model.

| Cấu hình | Mặc định |
|---|---:|
| AI: `AI_ENGAGEMENT_CACHE_SECONDS` (`0` để tắt cache dùng chung). Khóa gồm phiên bản số liệu hội viên, tài liệu, model và prompt, nên kết quả được dùng lại tới khi một trong các thứ đó đổi; tối đa 30 ngày | 2592000 |
| AI: `AI_ENGAGEMENT_MAX_OUTPUT_TOKENS` | 512 |
| Insights: `AiNarrative:TimeoutSeconds` | 180 giây |
| Insights: `AiNarrative:WorkerEnabled` | true |

Timeout provider của AI vẫn được cấu hình riêng. Tăng thời gian cho worker không làm model nhanh hơn.

## Database đã kiểm chứng

- Insights: `20261015034405_DurableEngagementNarrativeJobs` thêm bảng `EngagementNarrativeJob` và 3 index.
  Bảng giữ trạng thái, lease, dữ liệu tổng hợp tối thiểu và kết quả giải thích; không giữ token truy cập, chat riêng hoặc API key.
- AI: `d76c2e9f4108` thêm `request_fingerprint`, `cache_fingerprint`, `cache_expires_at`, CHECK và index
  vào `ai_engagement_analyses`. Các bản ghi cũ giữ NULL cho trường mới và tiếp tục được giữ lại.
- DB local đã ở hai phiên bản trên. Còn nguyên 2 projection Insights và 15 bản ghi phân tích AI cũ.
  Alembic xác nhận không còn model change cần migration; EF Insights cũng khớp migration.
- Đã dọn đúng 20 tác vụ kỹ thuật dùng để đo; kiểm tra cache trên AI được rollback toàn bộ.

## Kết quả đo local

Đo qua HTTP với controller, MediatR và PostgreSQL thật. Dùng xác thực AA giả lập trong host kỹ thuật chỉ mở loopback;
**không gồm IAM, Gateway, kiểm tra gói khi đọc kết quả hoàn tất hoặc thời gian model sinh nội dung**.

| Thao tác | Số lần | Trung bình | P95 |
|---|---:|---:|---:|
| Tạo tác vụ mới, gồm lần khởi động nguội | 20 | 77,49 ms | 14,58 ms |
| Tạo tác vụ sau khi đã khởi động | 19 | 11,16 ms | 14,58 ms |
| Gửi lại cùng yêu cầu | 100 | 6,03 ms | 7,34 ms |
| Đọc trạng thái chờ | 100 | 3,01 ms | 3,87 ms |

Lần gọi đầu sau khởi động mất **1.337,90 ms**, vượt 500 ms. Không coi kết quả trên là cam kết SLA cho mọi request.
Kiểm tra cache trực tiếp với PostgreSQL thật, không qua HTTP: 20 lượt dùng cache trung bình **28,96 ms**;
50 lượt gửi lại cùng yêu cầu trung bình **5,46 ms**. Không gọi provider hoặc sử dụng token, mọi dữ liệu thử đều rollback.
Kiểm tra claim/lease/recovery/fencing trên DB thật đạt 10/10 kiểm tra và rollback.

Mục tiêu dưới 500 ms áp dụng cho **API tiếp nhận/đọc trạng thái**, không phải một câu trả lời mới từ model.
Chưa đo toàn luồng với IAM/Gateway và provider thật; không khẳng định AI sinh xong nội dung dưới 500 ms.

## Kiểm tra và chạy lại

Web: TypeScript, ESLint, build và 351/351 test pass. Insights: build Release sạch, 138/138 unit test pass.
AI: 128/128 test cache, contract HTTP/gRPC và bộ tính điểm pass (gồm 66 test cache); không chạy suite tạo/reset database.
Web build còn cảnh báo chunk chính khoảng 560 KB; Alembic check có cảnh báo nhận diện kiểu pgvector nhưng không phát hiện thay đổi schema.

Restart **Insights & Audit** và **AI Service**, tải lại Web để dùng code mới. Các service xác thực, dữ liệu nguồn,
Platform Tenant và Gateway cần đang chạy như bình thường để worker xử lý và xác minh quyền.
Không commit/push, không chạy lại seed và không tạo/reset database.

Số liệu kỹ thuật chi tiết: `.artifacts/ai-latency-review/results.json`, `ai-cache-results.json`.
