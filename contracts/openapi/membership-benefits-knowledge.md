# Quyền lợi gói hội viên và tài liệu trợ lý AI

Mọi URL người dùng đi qua Gateway với prefix /company-membership.
Danh mục, tên quyền lợi, đơn vị, mặc định và hạn mức lấy từ API; client không tự tạo danh sách quyền lợi.

## Quyền lợi

- SA: GET /api/admin/membership-benefit-definitions (kèm restrictingPackages, restrictingAssociations, recordedUses).
- SA: PUT /api/admin/membership-benefit-definitions/{code} {version,name,description,unit,displayOrder}.
  Mã, measureKind, resetPeriod, enforcedBy, defaultWhenUnset đi cùng code kiểm hạn mức (seed + migration), không nhận qua API; không có API tạo mới.
- SA: POST /api/admin/membership-benefit-definitions/{code}/deactivate | /activate {version}. INACTIVE = ngừng bán:
  AA không thêm/đổi cấu hình quyền lợi trong gói (409 PACKAGE_BENEFIT_NOT_OFFERED); gói và kỳ đã mua giữ nguyên cấu hình.
- Người dùng đã xác thực: GET /api/membership-benefit-definitions.
- AA: GET /api/association/tenants/{tenantId}/companies/{companyId}/membership-benefits.
- BO: GET /api/companies/{companyId}/tenants/{tenantId}/membership-benefits.

Definition: code,name,description,unit,measureKind,resetPeriod,defaultWhenUnset,enforcedBy,status,displayOrder,version.
Không đổi code; khi đã có phiên bản gói hoặc usage, không đổi cách đếm, chu kỳ reset hoặc service thực thi.

API tạo/sửa gói hiện tại nhận thêm benefitLimits:[{benefitCode,included,limitValue}].
limitValue:null là không giới hạn; số nguyên không âm. Bỏ toàn bộ benefitLimits khi sửa giữ cấu hình của phiên bản trước.
GET gói và lịch sử kỳ trả benefitLimits của đúng phiên bản.
Mỗi lần lưu gói tạo phiên bản mới; kỳ đã mua giữ phiên bản cũ. Ngừng bán gói không hủy kỳ đã thanh toán.

Usage trả {tenantId,companyId,membershipId,subscriptionId,benefits:[{code,name,description,unit,measureKind,resetPeriod,included,limit,used,remaining,periodEnd}]}.
Không có hội viên ACTIVE và kỳ PAID còn hiệu lực: 403 MEMBERSHIP_NOT_ACTIVE.
MONTH tính theo múi giờ cấu hình; TERM theo kỳ đã mua; CONCURRENT không reset khi gia hạn.

S2S dùng JWT riêng, audience Company, scope membership.benefits.write, ký đúng key và gắn tenant_id, company_id.
POST /api/internal/membership-benefits/consume hoặc release nhận
{tenantId,companyId,benefitCode,quantity,idempotencyKey,sourceService,sourceReference}.
Consume trả {allowed,limit,used,remaining,periodEnd}; từ chối 403 MEMBERSHIP_BENEFIT_LIMIT_REACHED hoặc MEMBERSHIP_BENEFIT_NOT_INCLUDED.
Idempotency ràng buộc cả scope/payload. Bù lỗi được ghi âm, không xóa ledger; retry sau bù tạo reservation mới.
POST /api/internal/membership-benefits/existing-concurrent nhận cùng scope và sourceReferences.
Đây là snapshot do service sở hữu cung cấp để ghi nhận tài nguyên có trước rollout, kể cả khi vượt hạn mức mới.
Không xóa reservation đang bay; nguồn đã giải phóng không bị snapshot cũ tái tạo.

Điểm thực thi: yêu cầu kết nối mới; kích hoạt nhu cầu B2B và thêm scope khi đang ACTIVE; yêu cầu lịch hẹn; câu hỏi AI của BO.
Nhu cầu DRAFT chưa giữ hạn mức. PAUSE/CLOSE/bỏ scope giải phóng sau commit; lỗi chuyển sang outbox retry.
Lịch hẹn nhận thêm tenantId tùy chọn; nếu kết nối chỉ có một scope hiệp hội thì BE suy ra, nếu có nhiều scope phải chọn rõ.
Lỗi phụ thuộc Company: 503 MEMBERSHIP_BENEFIT_UNAVAILABLE, không cho qua.


## Tài liệu và chính sách trợ lý AI

Prefix Gateway `/company-membership/api`.

| Role/scope | API | Payload/kết quả |
|---|---|---|
| AA TENANT | GET `/association/knowledge-document-categories?tenantId=` | danh mục động |
| AA TENANT | GET `/association/knowledge-documents?tenantId=` | metadata: documentId/title/category/status/sourceVersion/version; không trả file gốc |
| AA TENANT | GET `/association/knowledge-documents/limits?tenantId=` | maxFileBytes/maxDocumentsPerTenant/allowedFileTypes/maxPages từ config |
| AA TENANT | POST `/association/knowledge-documents?tenantId=` | multipart `title,category,file` |
| AA TENANT | POST `/association/knowledge-documents/{documentId}/versions?tenantId=` | multipart `title,category,file,version`; tăng sourceVersion |
| AA TENANT | POST `/association/knowledge-documents/{documentId}/activate?tenantId=` | `{version}` |
| AA TENANT | DELETE `/association/knowledge-documents/{documentId}?tenantId=` | `{version}`; tắt riêng tài liệu |
| AA TENANT | GET/PUT/DELETE `/association/ai-policy?tenantId=` | cùng policy; DELETE `{version}` dùng lại mặc định hệ thống |
| BO COMPANY | GET `/companies/{company}/tenants/{tenant}/ai/policy` | owner + membership ACTIVE; policy hiệu lực |

Answer giữ route `/companies/{company}/tenants/{tenant}/ai/conversations/{conversation}/messages`
Chỉ Business owner có Company ACTIVE và membership ACTIVE được chat. Không còn 3 API chat `/tenants/{tenant}/ai/conversations...` của AA. AA quản lý tài liệu/thông báo, không dùng màn chat tư vấn. Response thêm:
`citations:[{sourceType,externalSourceId,externalDocumentId,title,excerpt,score,sourceVersion,category}],disclaimer,noEvidence`.
`executionId` chỉ nullable khi `noEvidence=true`, status SUCCEEDED, retrievedChunkCount=0, citations rỗng.
Khi không có bằng chứng: không gọi model chat, không tính câu hỏi; tìm kiếm embedding vẫn tuân thủ ngân sách token nền tảng.
Citations lấy từ chunk đã chọn; lưu cùng message để replay. UI hiển thị văn bản, không render HTML của model.

AI nội bộ thêm `POST /internal/ai/context/documents/activation`:
`{tenant_id,source_type,external_source_id,external_document_id,source_version,is_active}`.
Company dùng khóa riêng. Tenant ký trong JWT phải trùng payload; tài liệu hiệp hội chỉ do Company ghi và source_id phải bằng tenant.
Tắt một tài liệu không tắt các tài liệu khác của hiệp hội.

S2S consume trả thêm `duplicate,consumptionId` (metadata phục vụ bù chính xác). Release nhận thêm consumptionId tùy chọn.
BO/AA không gọi S2S hoặc truyền các giá trị này từ giao diện.

### Phạm vi quản lý tài liệu và thông báo AI (15/10/2026)

Chỉ SYSTEM ASSOCIATION_ADMIN trong đúng tenant quản lý tài liệu/thông báo của hiệp hội. SA không có trang hoặc API CRUD danh mục tài liệu/policy toàn hệ thống. Các loại tài liệu và policy PLATFORM đã có vẫn là dữ liệu tham chiếu/mặc định, không xóa schema hay lịch sử. BO tiếp tục đọc policy hiệu lực để hiển thị trong chat; không được sửa.

Web AA tại `/association/ai-documents`: tải lên/thay thế bằng popup; ACTIVE → Ngừng sử dụng → INACTIVE → Kích hoạt lại → ACTIVE. Số tài liệu ACTIVE/PROCESSING không vượt giới hạn từ API. Thay file tăng sourceVersion, bật/tắt không tăng sourceVersion.

Nếu đồng bộ bật/tắt sang AI lỗi, Company giữ trạng thái đã xác nhận trước đó, ghi failureCode an toàn. Tải lại metadata/version và thử lại; không chuyển tài liệu đã xử lý thành FAILED chỉ vì lỗi bật/tắt. Lỗi upload vẫn là FAILED và cần thay file hợp lệ. Không thay DB/schema/migration trong cập nhật này.
