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
| AA TENANT | GET/PUT `/association/ai-policy?tenantId=` | đọc/lưu policy; muốn dùng mặc định thì lưu nội dung mặc định |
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

### Chatbot chỉ đọc tài liệu — hợp đồng 18/11/2026

Luồng hiểu yêu cầu cập nhật 19/11/2026: AI xác định phạm vi từ tin nhắn hiện tại và
yêu cầu trước của người dùng trước khi dùng catalog/đoạn trích để chọn nguồn. Khi
chưa rõ chủ đề hoặc tác vụ, chatbot hỏi làm rõ và có thể liệt kê tiêu đề tài liệu
được phép; không tra cứu nội dung để tự tạo chủ đề. Các lời gọi nội bộ xác định
phạm vi, tác vụ và truy vấn vẫn thuộc cùng một yêu cầu public, không trừ thêm lượt
hỏi. Phân tích lỗi hoặc replay chỉ có metadata dẫn đến hỏi làm rõ, không tự tìm
bằng tin nhắn mơ hồ. Tác vụ và nguồn được kiểm tra riêng; tham chiếu tên tài liệu
trong truy vấn được gắn lại đúng catalog hiện hành. Nguồn hết quyền/phiên bản vẫn
phải qua kiểm tra thông thường. DTO public và endpoint giữ nguyên.

`answerStyle` của chính sách SA được áp dụng vào prompt tổng hợp cuối, JSON schema và
validator: `CONCISE` ưu tiên trả lời trực tiếp (tối đa 2 đoạn), `STANDARD` đủ ý (tối đa
4 đoạn), `DETAILED` giải thích các ý/điều kiện có căn cứ (tối đa 6 đoạn). Đây là giới
hạn tối đa, không phải số đoạn bắt buộc; câu hỏi một dữ kiện vẫn có thể trả lời một câu.
Giới hạn token của máy chủ/model và quyền đọc vẫn giữ nguyên. Thay đổi áp dụng cho
câu hỏi mới; không viết lại lịch sử. Khóa cache phân biệt chính sách/cách trả lời và
phiên bản xử lý, nên câu hỏi mới không dùng câu trả lời lưu từ trước bản sửa cách trả lời.

- API public Create/Answer/Stream/Deactivate và DTO response giữ nguyên; Mobile chỉ BUSINESS_OWNER. AA quản lý tài liệu/policy trên Web. Client không gửi ticket hoặc dữ liệu công cụ.
- Company→AI chỉ gửi source type tài liệu hiệp hội cùng association_document_ids ACTIVE của đúng tenant. Cả API hội thoại và stateless từ chối nguồn khác hoặc thiếu allowlist. Danh sách rỗng không cấp quyền tìm toàn bộ kho.
- Chỉ nội dung tài liệu được dùng để trả lời: tra cứu, giải thích, tóm tắt, so sánh, câu hỏi tiếp nối bằng Việt/Anh. Không đọc hồ sơ hiệp hội, tài khoản, gói thực tế, thời hạn, hóa đơn hoặc dữ liệu dịch vụ. Nội dung chính sách gói trong văn bản vẫn thuộc phạm vi. Câu hỏi cần dữ liệu tài khoản được hướng dẫn kiểm tra màn nghiệp vụ, không trả trạng thái giả.
- Đã bỏ owner_tool, ticket và POST /api/internal/assistant/account-context. Hợp đồng nội bộ từ chối field cũ; khi triển khai phải nâng Company (ngừng gửi tool) trước AI mới. Không bỏ xác thực, quyền đọc, entitlement/quota hoặc các API B2B/phân tích riêng.
- Mặc định 5 tài liệu lưu/tenant, tính mọi trạng thái; 50 trang quy đổi/tệp; 10 MB/tệp; TXT/DOC/DOCX; 200.000 ký tự trích xuất. Trang quy đổi dùng 3.000 ký tự/trang, không là số trang citation. GET limits là nguồn cấu hình cho UI; thay file không chiếm thêm chỗ, xóa vĩnh viễn mới giải phóng chỗ.
- LangChain dùng cho splitter và chat self-hosted; truy hồi hybrid vẫn do ứng dụng lọc tenant/quyền/version. Embedding/JSON schema dùng native transport. Tăng dung lượng kho không tăng context lên toàn bộ tài liệu.
- Phiên bản prompt/memory/cache mới tách đáp án nghiệp vụ cũ; không xóa dữ liệu hoặc lịch sử chat. Tài liệu cũ giữ chunk và version, file mới/thay thế chia bằng LangChain. Chia lại tài liệu cũ bằng Thay thế từ file gốc để có sourceVersion mới.
- citations giữ identity/version/excerpt thật. Mobile nhóm theo sourceType/externalSourceId/externalDocumentId/sourceVersion và hiển thị mọi đoạn trích riêng biệt, không chỉ đoạn đầu; không tự dựng trang, download URL hoặc gán citation cho từng câu. Citation là các đoạn nguồn cấp cho đáp án, cần đối chiếu để xác nhận.
- SSE chỉ phát đáp án đã kiểm tra; retry giữ idempotency theo hợp đồng hiện có. Đổi hiệp hội bắt đầu cuộc trò chuyện mới. Không có API list/detail lịch sử hoặc tải file dành cho hội viên; không lưu lịch sử plaintext trên Mobile.
- Hạn mức, noEvidence, release và maxQuestionChars tiếp tục theo [hợp đồng theo lượt](../api/ai-usage-policy.md).


## Đọc nhiều tài liệu — 18/11/2026

Chat vẫn chỉ dùng tài liệu ACTIVE được cấp quyền của hiệp hội đang chọn. Server lập kế hoạch
cho một hoặc nhiều tài liệu, đọc các đoạn nguyên văn theo lô, sau đó tổng hợp. Tin nhắn cũ
chỉ giúp hiểu câu hỏi tiếp nối; không trở thành bằng chứng. Quyền/phiên bản nguồn được kiểm
tra lại trước khi lưu câu trả lời. Không có migration hoặc tự đổi dữ liệu tài liệu hiện tại.

- `citations[].supports?: string[]`: các đoạn trả lời nguyên vẹn được nguồn này hỗ trợ;
  mỗi phần tử khớp một đoạn `content.split("\n\n")`. `excerpt` là đoạn nguyên văn đã kiểm chứng.
  Nhiều nguồn có thể hỗ trợ cùng một đoạn. Mảng rỗng/thiếu ở câu trả lời cũ vẫn hiển thị nguồn chung.
- `readCoverage?: {documentsSelected,documentsRead,chunksRead,chunksAvailable,readCalls,partial}`:
  số tài liệu trong phạm vi, số tài liệu/đoạn đã đọc và số lượt đọc; `chunksAvailable` có thể null.
  Với tra cứu, đây là số đoạn ứng viên tìm được, không phải tổng số đoạn trong toàn bộ kho.
  `partial=true` bắt buộc thể hiện chưa bao quát toàn bộ nguồn. Cache hoặc câu trả lời không đọc nguồn có thể null.
- SSE thêm `progress {stage,completed,total}` trước `done/error`:
  stage là `SEARCHING|READING|SYNTHESIZING`; số đếm là lô đọc, không phải phần trăm chính xác.
  Không hiển thị nháp/model reasoning. Client cũ có thể bỏ qua progress. `done` vẫn là kết quả chính thức.
  Mobile hiển thị trạng thái tìm nội dung/đối chiếu nguồn/tổng hợp thay vì bộ đếm lô dễ nhầm với số tài liệu.
  Tra cứu `ANSWER` có thể bỏ bước chọn trích đoạn nếu toàn bộ ứng viên vừa prompt tổng hợp;
  khi đó `readCalls=0`, vẫn kiểm tra quyền/phiên bản và xác thực nguồn như luồng nhiều lô.
  Không bắt buộc mỗi câu hỏi có sự kiện `READING`. Mặc định mỗi lô đọc có hạn 30 giây
  (`AI_DOCUMENT_READ_TIMEOUT_SECONDS`); quá hạn hủy lượt đang chạy và trả `AI_PROVIDER_TIMEOUT`.
- Tối đa 32 citations theo hợp đồng transport; mặc định workflow dùng 16, độc lập `top_k` ban đầu.
  Mặc định đọc tối đa 40 đoạn/8 lô, thời gian toàn luồng 180 giây. Context mỗi lô tối đa
  12000 ký tự và còn bị chặn bởi cửa sổ model sau khi dành chỗ cho chỉ dẫn/câu hỏi/đầu ra.
  Không gửi cả tài liệu 200000 ký tự trong một prompt. Không đảm bảo một câu trả lời đọc hết cả kho.
- Một yêu cầu người dùng vẫn giữ một reservation hạn mức. Lượt đọc/tổng hợp con không trừ thêm câu hỏi.
  Retry giữ `clientRequestId`; hủy ngắt lời gọi xuống AI. Timeout/lỗi/noEvidence trả lượt theo quy tắc hiện hành.
- Company timeout 210 giây, client Web/Mobile 240 giây; không tự gửi lại POST khi mất mạng.

DOCX mới giữ hàng bảng cùng nhau và nhắc lại nhãn cột trong từng hàng. Tài liệu đã index
không bị viết lại ngầm; tải phiên bản mới để áp dụng cách trích xuất mới cho file cũ.


## Chọn tài liệu trong chat — 18/11/2026

GET `/company-membership/api/companies/{companyId}/tenants/{tenantId}/ai/documents`
trả mảng `{documentId,title,sourceVersion}`; chỉ owner của company ACTIVE, membership ACTIVE
đúng hiệp hội. Chỉ trả tài liệu ACTIVE; không trả file gốc, excerpt, thông tin người tải lên.

Answer/stream nhận thêm `documentIds?: Guid[] | null`. Thiếu/null là tất cả tài liệu hiện được
phép đọc. Danh sách explicit phải có 1–5 ID khác nhau, không rỗng/Guid.Empty. Mọi ID phải ACTIVE
và thuộc hiệp hội; sai trả 409 `AI_DOCUMENT_SELECTION_UNAVAILABLE`, payload rỗng/sai trả 400
`AI_DOCUMENT_SELECTION_REQUIRED`. Kiểm tra trước giữ hạn mức, rồi kiểm tra lại trong client AI.
Không tự bỏ ID không hợp lệ hoặc mở rộng sang tất cả. Citation ngoài lựa chọn bị từ chối.
AI nội bộ nhận `document_selection_ids` đã chuẩn hóa để ràng buộc idempotency theo lựa chọn;
allowlist quyền đọc vẫn do Company cấp, AI chỉ được thu hẹp. Cùng khóa khác lựa chọn bị conflict.

Mobile/Web mặc định Tất cả; checkbox từng file và Chọn tất cả/Bỏ chọn tất cả chỉ sửa bản nháp,
Áp dụng cần ít nhất một file. Đổi lựa chọn có hiệu lực thì kết thúc cuộc trò chuyện cũ và bắt đầu
mới khi gửi tiếp. Không đổi khi đang gửi/reset hoặc còn lượt gửi chưa rõ kết quả. Không tự nới
lựa chọn explicit khi tài liệu bị tắt/xóa; yêu cầu tải lại danh sách và chọn lại.

Giới hạn lưu mới: **5 tài liệu/hiệp hội**, tính mọi trạng thái. Giữ nguyên dữ liệu đã có kể cả vượt
5; chặn upload thêm, thay phiên bản không chiếm thêm chỗ, purge mới giải phóng chỗ. Tất cả
vẫn bao gồm những file cũ được phép đọc, không tự xóa hoặc cắt ngầm tài liệu đã lưu.
