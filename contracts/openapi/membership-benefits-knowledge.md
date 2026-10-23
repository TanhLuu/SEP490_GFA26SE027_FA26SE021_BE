# Quyền lợi gói hội viên và tài liệu trợ lý AI

Mọi URL người dùng đi qua Gateway với prefix /company-membership.
Tên, đơn vị và hướng dẫn bốn hạn mức lấy từ API; số hạn mức lấy từ phiên bản gói.

## Hạn mức gói hội viên — hợp đồng 23/10/2026

Không còn trang/API danh mục quyền lợi SA. Bốn hạn mức là thuộc tính của phiên bản gói, không phải danh mục CRUD.

| Field | Ý nghĩa |
|---|---|
| `maxOpenBusinessNeeds` | Bài B2B được mở cùng lúc; đóng/hết hạn trả suất |
| `connectionRequestsPerMonth` | Yêu cầu kết nối mới trong tháng |
| `meetingRequestsPerMonth` | Yêu cầu lịch hẹn mới trong tháng |
| `aiQuestionsPerMonth` | Câu hỏi AI trả lời thành công trong tháng |

API tạo/sửa gói nhận bốn field nullable Int64 trên cùng cấp với `name,code,description,price,billingCycle`. Số nguyên không âm; 0 tắt; null B2B không giới hạn; null AI theo trần SaaS hiện hành. AI luôn bị chặn bởi trần SaaS, kể cả khi hạn mức gói hội viên cao hơn. Không thay đổi các hạn mức SaaS 0 người dùng đã chọn.
Payload cũ có `benefitLimits` bị từ chối 400, không âm thầm đổi thành không giới hạn. Mỗi lần sửa phát hành phiên bản mới; kỳ đã mua vẫn dùng phiên bản cũ. Tháng sử dụng theo giờ Việt Nam, độc lập chu kỳ thu phí tháng/năm.

- Người dùng xác thực: GET `/api/membership-allowance-fields` → `[{fieldName,name,description,unit,hint}]`. Web/Mobile lấy nhãn/hướng dẫn ở đây.
- AA: GET `/api/association/tenants/{tenantId}/ai-question-limit` → `{maxQuestionsPerMemberMonth}`; dùng chặn form vượt trần.
- AA đúng hiệp hội: GET `/api/association/tenants/{tenantId}/companies/{companyId}/membership-allowances`.
- Business owner: GET `/api/companies/{companyId}/tenants/{tenantId}/membership-allowances`.
- Usage → `{tenantId,companyId,membershipId,subscriptionId,allowances:[{fieldName,name,unit,limit,used,remaining,periodEnd}],maxQuestionChars}`. `limit=0` không cho dùng; `periodEnd=null` là hạn mức cùng lúc. Không có hội viên ACTIVE/kỳ PAID hiện hành → 403 `MEMBERSHIP_NOT_ACTIVE`. AI dùng hạn mức nhỏ hơn giữa phiên bản đã mua và SaaS.

S2S giữ JWT/audience/key và scope `membership.benefits.write` hiện có; tenant/company/sub phải khớp. Tên scope là hợp đồng bảo mật nội bộ, không phải danh mục đã bỏ.
POST `/api/internal/membership-allowances/consume|release` nhận `{tenantId,companyId,benefitCode,quantity,idempotencyKey,sourceService,sourceReference,consumptionId?}`.
POST `/api/internal/membership-allowances/existing-concurrent` nhận `{tenantId,companyId,benefitCode,sourceService,sourceReferences}`.
GET `/api/internal/membership-allowances/companies/{companyId}/tenants/{tenantId}` cho caller nội bộ đọc mức dùng.
Giữ bốn mã thao tác cũ để bảo toàn lịch sử/idempotency: `AI_ASSISTANT_QUESTION`, `B2B_CONNECTION_REQUEST`, `B2B_MEETING_REQUEST`, `B2B_ACTIVE_BUSINESS_NEED`. Chỉ service sở hữu thao tác được trừ/trả lượt. Đây không phải danh mục người dùng chỉnh sửa.
Consume → `{allowed,limit,used,remaining,periodEnd,code,duplicate,consumptionId}`. Các mã `MEMBERSHIP_BENEFIT_LIMIT_REACHED`, `MEMBERSHIP_BENEFIT_NOT_INCLUDED`, `MEMBERSHIP_BENEFIT_UNAVAILABLE` giữ tương thích xử lý lỗi hiện có.

Giữ một sổ nội bộ `MembershipAllowanceUsage`: khóa tenant/company, giao dịch tuần tự, idempotency ràng buộc payload; retry không trừ lần hai; release lỗi/không có bằng chứng trả đúng lượt và không trả nhầm lần thành công cũ. B2B lỗi release được outbox thử lại. Không đếm từ số kết nối đang tồn tại vì thao tác gửi lại/lưu trữ/xóa không tương đương lượt tháng. Không reset lịch sử khi đổi tên bảng.
Không nhận yêu cầu khi Company không xác minh được hạn mức. DRAFT không giữ suất B2B; pause/close/hết hạn/bỏ scope giải phóng sau commit. Snapshot tài nguyên cũ không tái tạo tài nguyên đã đóng.

DB bỏ hai bảng cấu hình tổng quát; thêm bốn cột phiên bản gói; đổi tên sổ sử dụng và bỏ `remaining_snapshot` sau đối chiếu. Mọi schema hiệp hội được nâng cấp trước khi bỏ danh mục public; schema mới khởi tạo trực tiếp từ mô hình hiện tại, có RLS và lịch sử migration. SQL chưa có hiệu lực cho đến khi người dùng duyệt và áp dụng.

## Tài liệu và chính sách trợ lý AI

Prefix Gateway `/company-membership/api`.

| Role/scope | API | Payload/kết quả |
|---|---|---|
| AA TENANT | GET `/association/knowledge-documents?tenantId=` | metadata: documentId/title/status/sourceVersion/version; không trả file gốc |
| AA TENANT | GET `/association/knowledge-documents/limits?tenantId=` | maxFileBytes/maxDocumentsPerTenant/allowedFileTypes/maxPages từ config |
| AA TENANT | POST `/association/knowledge-documents?tenantId=` | multipart `title,file` |
| AA TENANT | POST `/association/knowledge-documents/{documentId}/versions?tenantId=` | multipart `title,file,version`; tăng sourceVersion |
| AA TENANT | POST `/association/knowledge-documents/{documentId}/activate?tenantId=` | `{version}` |
| AA TENANT | DELETE `/association/knowledge-documents/{documentId}?tenantId=` | `{version}`; tắt riêng tài liệu |
| AA TENANT | POST `/association/knowledge-documents/{documentId}/purge?tenantId=` | `{version}`; 204. Xóa vĩnh viễn: tệp gốc, mọi phiên bản, đoạn và vector ở AI; giải phóng một chỗ trong giới hạn. AI lỗi → 503 `KNOWLEDGE_DOCUMENT_DELETE_INCOMPLETE`, tài liệu giữ INACTIVE với failureCode này, chỉ được thử xóa lại (kích hoạt/thay thế trả 409 `KNOWLEDGE_DOCUMENT_DELETING`). Tin nhắn chat đã có được giữ. |
| AA TENANT | GET/PUT/DELETE `/association/ai-policy?tenantId=` | cùng policy; DELETE `{version}` dùng lại mặc định hệ thống |
| BO COMPANY | GET `/companies/{company}/tenants/{tenant}/ai/policy` | owner + membership ACTIVE; policy hiệu lực |

Answer giữ route `/companies/{company}/tenants/{tenant}/ai/conversations/{conversation}/messages`
Chỉ Business owner có Company ACTIVE và membership ACTIVE được chat. Không còn 3 API chat `/tenants/{tenant}/ai/conversations...` của AA. AA quản lý tài liệu/thông báo, không dùng màn chat tư vấn. Response thêm:
`citations:[{sourceType,externalSourceId,externalDocumentId,title,excerpt,score,sourceVersion}],disclaimer,noEvidence`.
`executionId` chỉ nullable khi `noEvidence=true`, status SUCCEEDED, retrievedChunkCount=0, citations rỗng.
Khi không có bằng chứng: không gọi model chat, không tính câu hỏi; tìm kiếm embedding không tính lượt, chỉ chịu giới hạn tải model.
Citations lấy từ chunk đã chọn; lưu cùng message để replay. UI hiển thị văn bản, không render HTML của model.

AI nội bộ thêm `POST /internal/ai/context/documents/activation`:
`{tenant_id,source_type,external_source_id,external_document_id,source_version,is_active}`.
Company dùng khóa riêng. Tenant ký trong JWT phải trùng payload; tài liệu hiệp hội chỉ do Company ghi và source_id phải bằng tenant.
Tắt một tài liệu không tắt các tài liệu khác của hiệp hội.

AI nội bộ thêm `POST /internal/ai/context/documents/purge`:
`{tenant_id,source_type,external_source_id,external_document_id}` → `{removed_versions}`.
Chỉ nhận source type tài liệu hiệp hội; xóa mọi phiên bản của một tài liệu cùng đoạn và vector trong một giao dịch; idempotent; xóa cache câu trả lời. Không đụng tài liệu khác. Để lại một bản ghi bia mộ (không nội dung, không đoạn, INACTIVE, phiên bản `2^62`): lần tải lên cũ tới sau khi xóa bị từ chối `CONTEXT_VERSION_CONFLICT`, không thể ghi tài liệu trở lại. Xóa và ghi cùng khóa dòng nguồn nên không chen nhau.

S2S consume trả thêm `duplicate,consumptionId` (metadata phục vụ bù chính xác). Release nhận thêm consumptionId tùy chọn.
BO/AA không gọi S2S hoặc truyền các giá trị này từ giao diện.

### Phạm vi quản lý tài liệu và thông báo AI (15/10/2026)

Chỉ SYSTEM ASSOCIATION_ADMIN trong đúng tenant quản lý tài liệu/thông báo của hiệp hội. SA không có trang hoặc API CRUD danh mục tài liệu/policy toàn hệ thống. Các loại tài liệu và policy PLATFORM đã có vẫn là dữ liệu tham chiếu/mặc định, không xóa schema hay lịch sử. BO tiếp tục đọc policy hiệu lực để hiển thị trong chat; không được sửa.

Web AA tại `/association/ai-documents`: tải lên/thay thế bằng popup; ACTIVE → Ngừng sử dụng → INACTIVE → Kích hoạt lại → ACTIVE. Số tài liệu lưu ở mọi trạng thái không vượt giới hạn từ API. Thay file tăng sourceVersion, bật/tắt không tăng sourceVersion.

Nếu đồng bộ bật/tắt sang AI lỗi, Company giữ trạng thái đã xác nhận trước đó, ghi failureCode an toàn. Tải lại metadata/version và thử lại; không chuyển tài liệu đã xử lý thành FAILED chỉ vì lỗi bật/tắt. Lỗi upload vẫn là FAILED và cần thay file hợp lệ. Không thay DB/schema/migration trong cập nhật này.

### Tải tệp gốc của tài liệu hiệp hội — 19/10/2026

- GET `/association/knowledge-documents/{documentId}/download?tenantId=` qua Gateway `/company-membership/api`: chỉ ASSOCIATION_ADMIN đúng TENANT. Tài liệu không thuộc tenant trả 404; Business, SA và nhân sự không có quyền quản lý trả 403.
- Trả nguyên byte tệp đã tải lên của phiên bản hiện tại, Content-Disposition attachment với tên gốc, MIME TXT/DOCX tương ứng; loại khác dùng application/octet-stream. Không chuyển DOCX sang TXT và không thay mã hóa nội dung TXT. X-Content-Type-Options nosniff, Cache-Control no-store.
- Metadata thêm hasOriginalFile boolean. Danh sách chỉ truy vấn metadata và kiểm tra tồn tại nội dung, không đọc/trả blob hoặc base64.
- Upload và thay thế lưu nội dung gốc cùng tên/phiên bản trong transaction trước khi xử lý AI; vẫn giữ tệp để AA tải lại nếu AI xử lý thất bại. Bật/tắt không xóa tệp gốc. Đọc stream có giới hạn dung lượng từ config và kiểm tra độ dài thực tế khớp.
- Tài liệu cũ không có file gốc: hasOriginalFile=false, download trả 409 KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE. Web hướng dẫn dùng Thay thế để tải lại file; không tạo tệp giả từ nội dung đã trích xuất.
- Migration PreserveAssociationKnowledgeOriginalFiles chỉ thêm cột bytea nullable original_file_content vào AssociationKnowledgeDocument; không thêm bảng hoặc xóa/sửa dữ liệu cũ.

### Chat hỏi đáp riêng theo hiệp hội — 20/10/2026

- Luồng Business hỏi đáp chỉ tìm nguồn tài liệu hiệp hội được cấu hình ở AssociationDocumentSourceType, giới hạn document ID là tài liệu ACTIVE thuộc đúng tenant. Không truy vấn hồ sơ doanh nghiệp hoặc hồ sơ giới thiệu hiệp hội trong luồng này. SourceTypes mặc định chỉ có ASSOCIATION_DOCUMENT; client Company vẫn ép về đúng nguồn tài liệu ngay cả khi cấu hình cũ có thêm loại nguồn. Tìm đối tác B2B không thay đổi.
- Company kiểm tra lại citations: đúng loại nguồn, tenant, document đang ACTIVE thuộc tenant; từ chối phản hồi vi phạm bằng AI_ASSISTANT_INVALID_RESPONSE. Metadata tài liệu dùng projection, không tải bytea tệp gốc.
- Web /business/ai-assistant có dropdown Đang hỏi về dùng chung BusinessAssociationProvider với sidebar. Đổi ở một nơi cập nhật nơi còn lại; đổi tenant hủy request phía trình duyệt, bỏ phản hồi cũ và khởi tạo hội thoại mới, không chuyển lịch sử/câu hỏi sang tenant mới. Hủy request không đồng nghĩa chắc chắn chưa tiêu thụ hạn mức; BE quyết định theo kết quả xử lý.
- GET membership-allowances kiểm tra gói/aiQuestionsPerMonth/remaining trước khi mở ô gửi; BE vẫn kiểm tra quyền, hội viên/gói và hạn mức trên từng câu hỏi. Có nút kiểm tra lại quyền khi gia hạn hoặc thay đổi gói.
- Các chunk cùng tài liệu và phiên bản được gom thành một mục Tham khảo, mặc định đóng. Chọn đoạn trích gần dữ kiện câu trả lời, tối đa 450 ký tự và dấu lược bỏ; không hiển thị JSON hoặc ID nội bộ. Thông báo tham khảo chỉ hiện một lần, ưu tiên policy kèm phản hồi mới nhất.
- Cache AI hiện có đã chứa tenant, source_types và association_document_ids trong khóa; thu hẹp nguồn không tái dùng kết quả cache theo tập nguồn cũ. Không đổi model hoặc tạo migration.


### Chất lượng câu trả lời và giao diện chat — 20/10/2026
- Prompt `assistant.grounded/v4` yêu cầu văn bản tiếng Việt, trả lời đúng trọng tâm; lịch sử dùng để hiểu câu hỏi tiếp nối, không thay thế bằng chứng từ tài liệu hiện tại. Phiên bản mới tách cache khỏi câu trả lời cũ.
- AI kiểm tra đầu ra trước khi ghi SUCCEEDED, lưu lịch sử và phát nội dung: chặn câu trả lời lẫn chữ Hán, dấu phân cách nội bộ hoặc văn bản không đạt kiểm tra tiếng Việt. Không cắt bỏ phần lỗi rồi công bố phần còn lại như một câu trả lời hợp lệ.
- Endpoint SSE được giữ nguyên; chat chỉ phát văn bản sau khi xác thực toàn bộ câu trả lời. Trong lúc chờ, Web hiện trạng thái đang soạn, không hiển thị delta thô từ model.
- Company giữ mã `AI_ASSISTANT_INVALID_RESPONSE` cho lỗi đầu ra xác định qua cả HTTP và SSE. Web giữ câu hỏi và cho phép lần thử mới với request ID mới cho lỗi này; lỗi mạng không xác định vẫn dùng request ID cũ để bảo toàn idempotency.
- Enter gửi, Shift+Enter xuống dòng, Enter trong lúc nhập IME không gửi. Câu hỏi gợi ý chỉ điền bản nháp.
- Bộ nhớ hiện có thuộc tenant/service/account/conversation, mặc định tối đa 20 tin gần nhất và 12.000 ký tự (chịu cấu hình và ngân sách ngữ cảnh). Web giữ conversation ID trong state, chưa có API/UI khôi phục cuộc trò chuyện khi tải lại trang. Đổi hiệp hội hoặc mở cuộc trò chuyện mới vẫn bắt đầu lại, không dùng dữ liệu chéo hiệp hội.
- Không thay đổi schema hoặc model AI.


### Mở rộng thư viện và trả lời gọn — 20/10/2026

- Giới hạn cấu hình mới: 1 tài liệu được lưu mỗi hiệp hội (mọi trạng thái), 10 MiB/tệp, 25 trang quy đổi/tệp cho TXT UTF-8, Word DOC và DOCX. Một trang quy đổi = 3.000 ký tự đã trích xuất; số trang Word khai báo lớn hơn được ưu tiên. Không nhận PDF, ảnh, RTF hoặc DOCM trong nguồn kiến thức hiệp hội.
- GET knowledge-limits thêm `charactersPerPage`. Web lấy số lượng/định dạng/dung lượng/trang từ API. Thay thế không chiếm chỗ mới, kích hoạt lại tài liệu cũ được phép khi đã đủ hạn mức; ngừng sử dụng không giải phóng chỗ lưu.
- AA chọn nhiều tệp trên Web, đặt tên từng tài liệu, tải tuần tự qua endpoint multipart hiện có. Hiện tiến độ từng tệp; dừng khi lỗi và giữ tệp đã thành công. Khi mất kết nối hoặc dừng, phải kiểm tra danh sách trước khi thử lại để tránh tài liệu trùng. Việc xử lý/lập chỉ mục vẫn thực hiện trong yêu cầu tải lên, chưa có hàng đợi nền bền vững.
- DOC dùng `word-extractor@1.0.4` qua tiến trình Node có timeout 15 giây và heap 128 MB; olefile kiểm tra OLE trước khi đọc. Không cần Office. Không chạy macro; từ chối tệp mã hóa, macro/đối tượng nhúng và tệp đổi đuôi giả. Môi trường local cần Node + `npm ci --omit=dev --ignore-scripts` trong `services/ai-service/app/documents/doc_reader`; Dockerfile cài sẵn Node và dependency. Download DOC trả application/msword, giữ nguyên tệp gốc.
- Web và Mobile không hiển thị trích dẫn, đoạn trích hoặc mã nguồn. Backend vẫn giữ metadata nguồn nội bộ để kiểm tra đúng tài liệu/hiệp hội, chống cache cũ và bảo toàn replay; không xóa các trường hợp đồng đang dùng cho kiểm soát này.
- Prompt assistant.grounded/v5 trả lời ngắn bằng tiếng Việt, không chèn số tham khảo. Trần đầu ra chat/tóm tắt, ngữ cảnh tài liệu và lịch sử chỉ lấy từ revision chính sách SA trong DB; không có fallback môi trường. Lịch sử chỉ giúp hiểu câu hỏi tiếp nối, không phải nguồn chứng minh sự thật.
- Nguồn tài liệu hiệp hội dùng kết hợp tìm từ khóa OR và vector với Reciprocal Rank Fusion, loại đoạn trùng hoàn toàn. Vector được lập khi nạp tài liệu, không lập lại cả đoạn trong lúc hỏi. Tài liệu cũ thiếu vector vẫn tìm bằng từ khóa; muốn lập lại vector cần thay/nạp lại tài liệu. Các nguồn hồ sơ và tính năng khác giữ cơ chế cũ.
- Cache câu trả lời mở đầu và vector câu hỏi được giữ theo tenant/model/tập tài liệu. Manifest gom hash chunk theo tài liệu nên thư viện nhiều hơn 4.096 chunk vẫn dùng cache; sửa nội dung hoặc đổi model làm mất hiệu lực khóa cũ.
- Câu hỏi dữ kiện đơn giản chỉ trả trực tiếp câu nguồn khi phạm vi một tài liệu rõ ràng và chỉ có một câu khớp; không tính toán hoặc suy ra dữ kiện mới. Thông tin được nguồn nói rõ là chưa cung cấp không biến thành kết luận phủ định. Kiểm tra đầu ra bổ sung đối chiếu số liệu với bằng chứng; không bảo đảm phát hiện mọi sai lệch về ý nghĩa.
- Không đổi model qwen2.5:3b, không thay schema hoặc cần migration cho cập nhật này. Giới hạn tài liệu/trang là giới hạn nhận tải lên, không phải cam kết độ trễ hay độ chính xác tuyệt đối. Cần đánh giá tải đồng thời thực tế trước khi đưa ra SLA.

- Tóm tắt tổng quan khi chỉ có một tài liệu trong phạm vi có đường trả lời trích xuất: chọn tối đa 5 câu hoàn chỉnh từ phần bằng chứng đã tìm, tối đa 1.600 ký tự, không gọi model. Luôn ghi rõ đây là phần tài liệu tìm được; câu hỏi tóm tắt có chủ đề riêng hoặc nhiều tài liệu vẫn dùng luồng có kiểm tra đầu ra. Đây là tóm tắt bằng câu gốc, không phải cam kết bao quát hết tài liệu dài.


### Hội thoại tự nhiên và công cụ tài khoản — 21/10/2026

- Hợp đồng public Create/Answer/Stream/Deactivate giữ nguyên. Web/Mobile không nhận hoặc gửi owner ticket, nhãn routing hay dữ liệu công cụ. Trạng thái chờ giữ "Đang trả lời".
- Company chỉ cấp `owner_tool: {company_id, ticket}` sau xác thực OwnerAsync, company và membership đang hoạt động. JSON này chỉ có trong lời gọi nội bộ Company→AI. Ticket RS256 sống 120 giây, audience `company-assistant-account-read`, type `bizconnect-account-read+jwt`, scope `assistant.account.read`, binding tenant/actor/company. Không phải IAM access token.
- Công cụ `POST /api/internal/assistant/account-context` chỉ nhận scheme AssistantAccountTool qua `X-Assistant-Account-Grant`; JWT người dùng không có quyền thay thế ticket. Không có ID/query/body để mở rộng phạm vi. Response không cache và gồm tenant_id, external_actor_id, company_id, observed_at, membership_status=ACTIVE, membership_ends_at, package_name, package_ends_at (hạn gói đã thanh toán đang có hiệu lực; null khi chưa xác minh, không lấy hạn tư cách hội viên thay thế), membership_fee_status (DRAFT/ISSUED/PAID/VOID/null). Trạng thái là hóa đơn hội phí gần nhất đã đối chiếu Billing, null nghĩa chưa xác minh.
- AI chỉ gọi công cụ khi cần, tại origin cố định `AI_ASSISTANT_ACCOUNT_BASE_URL`; không redirect, không URL người dùng. Dữ liệu tài khoản không vào cache chung hoặc prompt sinh câu trả lời. Các giá trị có kiểu được trình bày trực tiếp, không để model tự đổi trạng thái.
- Kế hoạch model dùng JSON phân biệt xã giao/giới thiệu phạm vi, tra cứu và tư vấn từ tài liệu, tài khoản, làm rõ và ngoài phạm vi. Không có nhánh tư vấn chung, hướng dẫn tạo/quản trị hiệp hội hoặc bản nháp không có nguồn. Giữ ngữ cảnh trong cuộc trò chuyện được cấp quyền; không dùng câu trả lời cũ làm bằng chứng. Một lần sửa đầu ra tối đa cho cả lượt; tính đủ token và bảo toàn idempotency. Chi tiết: `docs/AI-CONVERSATION-PIPELINE.md`.

Cập nhật 23/10: API quyền lợi thêm maxQuestionChars, limit/remaining câu hỏi theo tháng Việt Nam, áp min(trần SaaS/gói hội viên). Xem [hợp đồng theo lượt](../api/ai-usage-policy.md).
