# Kiểm chứng chuyển AI sang lượt (23/10/2026)

## Kết quả hiện tại

| Phần | Kết quả |
|---|---|
| Company unit | 394 đạt, 0 lỗi |
| Platform | 159 đạt; 42 PostgreSQL bỏ qua vì chưa cấu hình môi trường test |
| B2B unit | 83 đạt, 0 lỗi |
| Insights unit | 144 đạt, 0 lỗi |
| AI toàn bộ | 594 đạt; **27 test báo lỗi tại guard yêu cầu DB PostgreSQL cô lập**, chưa chạy phần kiểm thử DB; 2 bỏ qua theo guard PostgreSQL/Redis có sẵn |
| AI trọng tâm hạn mức/cache/đồng thời | 86 đạt, 0 lỗi |
| AI hồi quy sau triển khai/dọn fixture | 162/162 đạt: chính sách, transport, streaming, grounding, LangChain, hạn mức và cache |
| API thật sau migration | 10/10 đạt; 10 service healthy; 4 schema và registry cùng head mới |
| Bootstrap local | Build Release đạt; bổ sung trust và địa chỉ B2B–AI |
| Web | 60/60; typecheck và build đạt; lint 0 lỗi, còn 2 cảnh báo hook ở BenefitDefinitionsPage/SupportPages có từ trước; build cảnh báo bundle lớn |
| Mobile | 50/50; flutter analyze không có vấn đề |
| Build .NET | Company, Platform, B2B, Insights API đạt; build vào OutDir riêng; còn cảnh báo EF1002 ở Tenancy dùng chung |
| Model/migration Platform | `has-pending-model-changes`: không còn thay đổi model chưa có migration |
| Protobuf | Sinh bằng script chuẩn; test kiểm tra tái tạo stub từ proto đạt trong AI suite |

Không coi 27 lỗi guard/42 test bỏ qua là kiểm thử PostgreSQL đạt. Không bật cờ DB cô lập, không chạy fixture reset schema, không tạo DB/container. Sau khi được duyệt đã áp đúng SQL và restart AI, Platform, Company, B2B, Insights trên cổng cũ. Log: `.artifacts/ai-usage-change/`.

## Trường hợp đã kiểm tra

- Hai mức lượt SaaS bắt buộc; số nguyên không âm; 0 tắt. Thiếu cấu hình không thành không giới hạn.
- Câu hỏi vượt độ dài từ chính sách bị chặn trước khi gửi/giữ lượt; error có độ dài tối đa. Web và Mobile dùng giới hạn API.
- Min(trần SaaS, phiên bản hội viên đã mua); SA giảm trần không sửa phiên bản đã mua; AA bị chặn khi vượt trần hoặc chọn vô hạn.
- Ranh giới tháng Việt Nam và hội viên vào giữa tháng; ledger UTC cũ và khoản bù phát sinh trễ vẫn tính theo lần hỏi gốc.
- Không tính thêm phân tích khi lỗi/hủy/cache; yêu cầu đang chạy chặn bằng AI_BUSY, không báo hết tháng khi chưa tiêu thành công.
- Kết quả phân tích không đổi được dùng lại qua TTL nóng; thay nguồn/model/chính sách không dùng cache cũ; gộp hai yêu cầu đồng thời.
- Chỉ AI giải thích tính lượt phân tích; Tính điểm quy tắc/ML không đổi.
- Tần suất gợi ý gắn tenant + doanh nghiệp. Cổng đồng thời dùng slot PostgreSQL chung giữa hai tiến trình, trả slot khi lỗi/hủy.
- Giá/kỳ hạn/quyền lợi gói dựng từ dữ liệu có cấu trúc; chỉ gói ACTIVE đúng hiệp hội, lượt AI sau trần SaaS, giữ đúng giá thập phân.
- Có revision DB mới chạy; không lấy chính sách từ mặc định Settings/môi trường. Lưu chính sách kiểm tra khả năng model.
- Ngữ cảnh bỏ lịch sử cũ trước đoạn tài liệu ít liên quan, giữ câu hỏi hiện tại.
- Graph migration AI chỉ có một head sau registry cleanup; snapshot schema mới không còn bảng/cột số liệu cũ.

## File chính theo repo

- **BE Company:** AiAssistant, MembershipBenefitService, MonthlyQuestionUsage, MembershipCatalogService; PlatformMembershipQuotaClient, AiAssistantClient/AccountReader/CompanyAiTransport; controller quyền lợi, đọc usage nội bộ và error; cấu hình tài liệu/múi giờ.
- **BE Platform:** ServiceCapabilityCatalog/ImplementedCatalog; AiEntitlementSource/Client/Contracts; AiAdministration; TenantLiveUsageReader; repository TenantOperations/Subscription; bỏ TenantUsageSnapshot và DbSet/configuration; migration mới.
- **BE AI:** usage_policy, usage_meter, matching_rate, tenant_lock, provider capacity, execution_service, prompt_window, engagement_cache/analysis, tài khoản/gói, DTO/gRPC; bỏ token_budget/token_reset/token_estimation và các model/route/handler/test tương ứng; main/association migrations và schema manifest.
- **BE B2B/Insights:** gửi chủ doanh nghiệp cho rate limit; xử lý AI_BUSY/AI_RATE_LIMITED/AI_ANALYSIS_LIMIT_REACHED và giữ Tính điểm riêng.
- **Web:** policy SA, thống kê lượt, editor gói SaaS/gói hội viên, usage AA, counter/lượt chat, lượt phân tích và lỗi theo mã; bỏ TokenResetControl.
- **Mobile:** repository allowance, Cubit, trang chat, networking messages; counter, lượt tháng và chặn gửi quá dài.
- **Hợp đồng/tài liệu:** chính sách AI cả 3 repo, quản trị AI, quyền lợi/tài liệu, OpenAPI usage, hướng dẫn runtime; seed local bỏ snapshot/số liệu cũ, khai báo hai quota và revision đầu tiên.

Đã cập nhật test còn phụ thuộc hợp đồng bị gỡ từ trước (provider credentials, Platform aggregation). Không khôi phục tính năng cũ chỉ để test chạy.

## Kiểm tra trên hệ thống đang chạy

Đã sao lưu và xác minh archive Platform/AI trước khi áp. Platform head `20261023130000`, AI public `c5a9d3e7f021`, bốn schema và registry `c6b0d4e8f122`, chính sách revision 8. Số dòng hội thoại/tin nhắn/phân tích/execution giữ nguyên qua migration; xóa đủ bảng/cột/snapshot được yêu cầu.

Mười kiểm tra qua HTTP thật, dùng thông tin xác thực service hiện có:

1. Chính sách revision 8, câu hỏi tối đa 2.000 ký tự.
2. Thống kê SA tổng hợp qua schema hiệp hội trả 200.
3. Company đọc trần chat 0 từ Platform qua hợp đồng owner có ký.
4. Company trả usage trực tiếp, đúng biên tháng Việt Nam.
5. AI trả hạn mức/còn lại phân tích bằng 0.
6. Company đọc độ dài tối đa từ AI.
7. Câu hỏi 2.001 ký tự trả 422 `AI_QUESTION_TOO_LONG`, kèm mức 2.000; không tạo execution cho request đó.
8. Phân tích mới trả 429 `AI_ANALYSIS_LIMIT_REACHED` khi mức bằng 0.
9. Matching trả 200 dù lượt phân tích bằng 0.
10. Matching 10 yêu cầu đầu trả 200; lần 11 cùng doanh nghiệp trong phút trả 429 `AI_RATE_LIMITED`.

Lần đo đầu phát hiện trust B2B thiếu trong cấu hình local; đã đăng ký đúng khóa công khai đang có và sửa Bootstrap, không xoay khóa/cấp quyền admin. Lần đo cuối **10/10 đạt**. Evidence: `deployment/live-api-checks.json`, `verified-runtime.json`, `user-selected-zero-limits.json`.

Người dùng chọn 0 cho hai hạn mức của Vip1 và Gói phát triển Hiệp hội - Mẫu. Đã khởi tạo đúng bốn trường mới theo chỉ định, giữ cấu hình khác. Không tự bật hạn mức dương để test. Không gọi kiểm thử HTTP nội bộ là đã bấm đủ bảy luồng UI.

## Kiểm tra còn chờ

- Chưa bấm đủ các luồng UI: SA tạo gói hai khối lượt, AA lưu vượt trần, tiêu hết hạn mức dương, chat trả danh sách gói/gói hiện tại. Đã có test tự động tương ứng, nhưng hai gói runtime đang được chỉ định tắt bằng 0 và không có browser kết nối ở lượt triển khai này. Không tự bật mức dương để thử.
- Các test PostgreSQL cần môi trường cô lập cho phép reset; ràng buộc hiện tại chưa cho thực hiện. `tests/report5/scope-v2.json` giữ nguyên vì là bản lịch sử, cần đối chiếu báo cáo sau khi chốt thay đổi.
