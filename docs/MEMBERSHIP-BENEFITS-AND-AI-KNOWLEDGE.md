# Hạn mức gói hội viên và tài liệu trợ lý AI

Phạm vi chatbot hiện hành (18/11/2026): chỉ đọc tài liệu; xem [pipeline](AI-CONVERSATION-PIPELINE.md). Các kết quả kiểm thử cũ bên dưới là nhật ký lịch sử, không mô tả phiên bản hiện tại.

> Tài liệu lịch sử triển khai 14/10. Phần danh mục quyền lợi bên dưới đã được thay bằng bốn hạn mức trên phiên bản gói; hợp đồng hiện tại: [membership-benefits-knowledge.md](../contracts/openapi/membership-benefits-knowledge.md). Không dùng mô tả danh mục/route/DB cũ để triển khai mới.

Báo cáo triển khai ban đầu. Xem kết quả tiếp nối và kiểm chứng ngày 14/10/2026 tại [SA-COMPANIES-AND-MOBILE-BUSINESS.md](SA-COMPANIES-AND-MOBILE-BUSINESS.md). Lượt tiếp nối không ghi DB, không apply migration, không commit/push.

## 1. Hạn mức theo gói hội viên

Company là nguồn sự thật. Đây là hạn mức của doanh nghiệp mua gói hội viên, khác với gói nền tảng mà hiệp hội mua từ SA; gói nền tảng chỉ quyết định hiệp hội có Trợ lý AI hay không, còn số lượt theo gói hội viên.

- SA quản lý phần hiển thị của danh mục quyền lợi dùng chung (tên, mô tả, đơn vị, thứ tự) và ngừng bán/mở bán lại. Mã, cách đếm, kỳ đặt lại, service thực thi và mặc định khi gói chưa khai báo đi cùng code kiểm hạn mức, chỉ thêm/đổi qua seed + migration.
- AA chọn quyền lợi và hạn mức ngay trong form tạo/sửa gói hội viên.
- Lưu gói tạo version mới. Kỳ đã mua trỏ vào version cũ và giữ hạn mức cũ đến hết kỳ; ngừng bán không hủy kỳ đã trả tiền.
- BO xem quyền lợi và mức dùng tại gói/kỳ hội viên trên Web/Mobile. AA xem mức dùng trong chi tiết hội viên.
- Hạn mức rỗng = không giới hạn; loại bỏ quyền lợi = không được sử dụng. Gói cũ chưa có snapshot đọc mặc định từ definition trong DB.
- Ledger cộng/trừ có idempotency, scope tenant/company và khóa transaction PostgreSQL. Request song song không vượt giới hạn; từ chối giữ nguyên kết quả khi replay.
- MONTH theo múi giờ cấu hình, TERM theo kỳ PAID, CONCURRENT không tự reset khi gia hạn. UI giữ câu hỏi khi lỗi; lỗi mạng giữ idempotency, quota denial dứt khoát cho phép thử request mới sau gia hạn hoặc đổi tháng.

Bốn điểm kiểm soát thật:

| Code | Khi tính |
|---|---|
| B2B_CONNECTION_REQUEST | Tạo yêu cầu kết nối mới; dùng lại kết nối không tính thêm |
| B2B_ACTIVE_BUSINESS_NEED | Kích hoạt nhu cầu hoặc thêm hiệp hội khi nhu cầu ACTIVE; DRAFT không tính; pause/close/bỏ scope giải phóng |
| B2B_MEETING_REQUEST | Tạo lịch hẹn trong hiệp hội được chọn |
| AI_ASSISTANT_QUESTION | BO gửi câu hỏi; AA chỉ quản lý tài liệu/thông báo |

B2B bù quota khi hành động thất bại; nếu Company tạm không nhận release thì lưu outbox và thử lại. Worker ghi nhận các nhu cầu ACTIVE có trước rollout, không tái tạo tài nguyên đã đóng từ snapshot cũ. Company không phản hồi thì fail-closed 503. AI không có bằng chứng hoặc thất bại được bù; replay lỗi không được giải phóng một câu trả lời thành công cũ.

Tên, đơn vị, cấu hình đếm, mặc định và hạn mức không được suy ra từ các code. Reference JSON có bốn definition ban đầu, không đặt hạn mức bán hàng trong logic. Thêm một definition chưa có điểm kiểm soát tương ứng không tự tạo chức năng mới.

## 2. Tài liệu và trả lời AI

Company sở hữu metadata vì Company đang xác thực owner/membership và là caller của assistant. AI giữ nội dung trích xuất, chunks và vector; không giữ file gốc.

- Chỉ AA quản lý tài liệu và thông báo AI của hiệp hội mình. Tài liệu chỉ gồm tên và file (không phân loại). Thông báo mặc định là dữ liệu tham chiếu hệ thống; không có trang/API quản lý ở SA.
- AA tải TXT/DOC/DOCX theo giới hạn API: 5 tài liệu lưu cho mỗi hiệp hội, tối đa 25 trang quy đổi/tệp; thay thế tăng sourceVersion; bật/tắt từng tài liệu. Không tắt cả nguồn của hiệp hội khi tắt một file.
- AA có thể đặt thông báo riêng cho hiệp hội hoặc quay về mặc định hệ thống.
- Company stream multipart sang AI bằng khóa máy riêng. Tenant trong JWT phải khớp body; source của tài liệu phải thuộc tenant đó.
- Retrieval chỉ lấy tài liệu ACTIVE được Company cho phép, trong đúng tenant. Các caller cũ không mặc nhiên lấy tài liệu upload nếu thiếu allowlist.
- Nếu gói có model EMBEDDING phù hợp: tạo vector và dùng pgvector cosine. Vector gắn với model và fingerprint endpoint/model, không trộn không gian embedding khi failover hoặc đổi endpoint.
- Gói chỉ có CHAT giữ tìm kiếm lexical, không gọi một embedding model ngoài gói.
- Citations lấy từ đúng chunks đã chọn, có title/excerpt/score/sourceVersion; không lấy tên nguồn do model tự bịa. Prompt v3 đánh dấu [1], [2]; số nguồn không hợp lệ bị từ chối.
- Citations lưu cùng message để replay câu trả lời giữ bằng chứng cũ. Company chỉ map metadata của đúng tenant.
- Không có bằng chứng: trả thông báo từ DB, không gọi model chat/không trừ câu hỏi. Tìm kiếm embedding không tính lượt hỏi hoặc phân tích, nhưng vẫn chịu giới hạn tải model.
- Web/Mobile hiển thị thông báo đầu trang và dưới câu trả lời; bấm nguồn để đọc đoạn trích. Nội dung render dưới dạng text, không HTML.

## 3. Màn hình

| Role | Đường dẫn/vị trí |
|---|---|
| SA Web | `/admin/membership-benefits`: danh mục quyền lợi gói hội viên |
| AA Web | `/association/membership-packages`: quyền lợi/hạn mức trong form gói |
| AA Web | Chi tiết hội viên: mức đã dùng/giới hạn |
| AA Web | `/association/ai-documents`: upload, thay thế, bật/tắt tài liệu và thông báo riêng |
| BO Web | Gói hội viên và `/business/ai-assistant`: usage, citations, disclaimer |
| BO Mobile | Panel gói hội viên và trợ lý AI: usage, citations mở bottom sheet, disclaimer |

AA dùng tenant đã xác minh bởi IAM; BO dùng Company owner và membership ACTIVE. API SA kiểm tra quyền PLATFORM. Mobile không thêm màn quản trị SA/AA.

Contract đầy đủ: `contracts/openapi/membership-benefits-knowledge.md`, đã đồng bộ sang hai repo FE.

## 4. Migration — đã đối chiếu lại ngày 14/10/2026

| Database | Migration/revision hiện tại |
|---|---|
| company_membership_db | `20261014052544_MembershipBenefitsAndAssociationKnowledge` |
| ai_db | `c9a6e184d320` |

Hai migration này đã có trong lịch sử DB local khi đọc lại. **Lượt tiếp nối không chạy migration hay cấp quyền DB.** Trạng thái "chưa apply" của báo cáo ban đầu đã cũ.

Company thêm 6 bảng: MembershipBenefitDefinition, MembershipPackageVersionBenefit, MembershipBenefitUsage, KnowledgeDocumentCategory, AssociationKnowledgeDocument, AssociationAiPolicy; kèm FK, index và dữ liệu tham chiếu.

Sau đó migration `RemoveKnowledgeDocumentCategory` bỏ bảng KnowledgeDocumentCategory và cột `category` của AssociationKnowledgeDocument: loại tài liệu không được gửi sang AI và không ảnh hưởng câu trả lời.

Migration `RemoveAssociationAiPolicy` bỏ bảng AssociationAiPolicy: câu lưu ý và lời đáp khi không tìm thấy thông tin của trợ lý nay cố định trong code (`AssistantNotices`), hiệp hội không tự sửa nữa.

AI thêm ai_context_embeddings và citations JSONB trên ai_conversation_messages. Revision engagement trước đó vẫn nằm trong chuỗi migration.

Máy teammate cần áp dụng migration còn thiếu theo lịch sử DB của máy đó, không suy ra từ trạng thái máy local này. Restart service để nạp source/config mới.

## 5. Cấu hình mới

| Section/key | Ý nghĩa |
|---|---|
| Company MembershipBenefits:TimeZone | Múi giờ tính tháng: Asia/Ho_Chi_Minh |
| Company AssociationKnowledge:MaxFileBytes | Dung lượng file; mặc định 10485760 (10 MB) |
| Company AssociationKnowledge:MaxDocumentsPerTenant | Số tài liệu lưu mỗi hiệp hội (mọi trạng thái); hiện đặt 5 |
| Company AssociationKnowledge:AllowedFileTypes | Danh sách từ config; mặc định .txt,.docx,.doc |
| AI AI_ASSOCIATION_DOCUMENT_MAX_PAGES / AI_DOCUMENT_CHARS_PER_PAGE | Trang tối đa mỗi tệp (25) và số ký tự tính là một trang (3000). Chỉ AI giữ hai số này; Company hỏi AI để hiện lên web |
| Company AssociationKnowledge:RequestOverheadBytes | Budget multipart ngoài file |
| Company AssociationKnowledge:ProcessingLeaseSeconds | Thời gian giữ thao tác xử lý trước khi cho tải lại |
| Company AssociationKnowledge:AiTimeoutSeconds | Timeout stream/index AI |
| Company AiAssistant:SourceTypes | Danh sách nguồn được lấy; phải chứa AssociationDocumentSourceType |
| Company AiAssistant:AssociationDocumentSourceType | Code nguồn tài liệu; khớp AI setting |
| Company AiAssistant:TopK | Số chunks tối đa yêu cầu |
| Company MembershipBenefitAuthentication:* | Trust máy B2B, bootstrap dùng khóa có sẵn |
| B2B MembershipBenefits:BaseUrl / AllowedAuthority / AllowLocalHttp | Đích Company, kiểm tra authority/HTTPS |
| B2B MembershipBenefits:ReleaseWorkerEnabled / ReleasePollSeconds / ReleaseBatchSize | Retry release |
| B2B MembershipBenefits:BaselineWorkerEnabled / BaselinePollSeconds / BaselineBatchSize / BaselineReferenceBatchSize | Đối chiếu nhu cầu ACTIVE trước rollout, gửi theo batch |
| AI AI_COMPANY_CONTEXT_KEY_ID | Kid Company riêng trong bộ trusted keys |
| AI AI_CONTEXT_WRITER_SERVICE_SUBJECTS | Allowlist caller ghi context |
| AI AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE | Khớp source type cấu hình Company |
| AI AI_RAG_CITATION_EXCERPT_CHARS | Độ dài đoạn trích |
| AI AI_RAG_CANDIDATE_POOL_SIZE | Số chunks index bổ sung mỗi lượt, tối đa 31 |
| AI AI_RAG_SEMANTIC_MIN_SCORE | Ngưỡng cosine của retrieval |

Company MaxFileBytes phải phù hợp với AI_DOCUMENT_UPLOAD_MAX_BYTES. URL và khóa vẫn nằm trong cấu hình/user-secrets; không đưa vào UI hay source. Bootstrap giữ cấu hình timezone/source type đã có; không tạo khóa khác mỗi lần startup.

## 6. Kiểm tra thực tế

| Phần | Kết quả |
|---|---|
| Company solution Release | 0 errors, 0 warnings |
| Company unit | 59/59 |
| B2B solution Release | 0 errors, 0 warnings |
| B2B unit | 8/8 |
| Bootstrap Release | 0 errors, 0 warnings; chỉ build, không chạy |
| AI unit không DB/provider thật | 114/114; các test scope/citations nằm trong suite này |
| Python compile/AST | PASS |
| EF pending model + SQL generation | PASS, chưa apply |
| Web typecheck + lint | PASS |
| Web production build | PASS, cảnh báo chunk lớn hơn 500 kB |
| Web focused quota/RAG | 8/8 |
| Web full suite trước test retry cuối | 296/302 pass, 6 fail ở màn thanh toán ngoài thay đổi này; test retry mới đã pass riêng |
| Mobile analyze | No issues |
| Mobile full unit/widget | 131/131 |
| Mobile APK debug | PASS qua Gradle với Kotlin incremental tắt riêng cho lệnh; Flutter wrapper mặc định gặp lỗi cache khác ổ C/E |

Sáu test Web còn fail thuộc billingCompletion (3), paymentAdministration (1), invoice history (1), tenantPaymentChannels (1). Lỗi đang là selector/wording/flow màn thanh toán, không phải API quota/tài liệu. Không sửa hoặc ghi đè phần thanh toán người khác đang làm.

Chưa kiểm chứng: integration suite tạo DB/container, migration trên DB thật, E2E upload qua Gateway, pgvector trên PostgreSQL sau apply, quota xuyên các service đang chạy và trả lời từ model thật. Không trình bày các unit test giả lập là bằng chứng runtime thành công.

## 7. File source liên quan

Company:
- Domain/Entities: MembershipBenefits.cs, AssociationKnowledge.cs; MembershipPackage.cs, MembershipPackageVersion.cs.
- Application/Business: MembershipBenefitContracts.cs, MembershipBenefitService.cs, AssociationKnowledge.cs, AiAssistant.cs; MembershipContracts.cs, MembershipCatalogService.cs, MembershipPackageService.cs.
- Application/DependencyInjection.cs.
- Infrastructure/Business: AiAssistantClient.cs, CompanyAiTransport.cs, AiKnowledgeClient.cs.
- Infrastructure/DependencyInjection.cs; Persistence/CompanyMembershipDbContext.cs; Configurations/MembershipBenefitsKnowledgeConfiguration.cs; SeedData/membership-benefits-knowledge.json; Infrastructure.csproj.
- API: Program.cs, appsettings.json, Security/MembershipBenefitAuthentication.cs, Controllers/MembershipBenefitsController.cs, Controllers/AssociationKnowledgeController.cs.
- Migration/Designer/ModelSnapshot mới; unit MembershipBenefitTests.cs, AssociationKnowledgeTests.cs, AiAssistantQuotaTests.cs, AiAssistantTransportTests.cs.

B2B:
- Application/MembershipBenefits/MemberBenefitGate.cs; điểm mutation và repository port trong BusinessNeeds/Networking/Meetings.
- Infrastructure/Integration: MemberBenefitClient.cs, MemberBenefitReleaseWorker.cs, MemberBenefitBaselineWorker.cs; DI, repository BusinessNeeds/Meetings, outbox filter; API meeting input, appsettings.json.
- Unit MemberBenefitGateTests.cs.

AI:
- core/config.py; api/dependencies/service_auth.py; api/routes/integration.py; documents/upload.py; .env.example.
- models/context.py, conversation.py, __init__.py; schemas/context.py, advisory.py, execution.py, integration.py.
- services/context_ingestion.py, context_embeddings.py, embeddings.py, hybrid_context_retriever.py, postgres_context_retriever.py, grounded_execution.py, grounded_assistant.py, execution_grounding.py, execution_service.py, conversations.py, output_validation.py; prompts/registry.py.
- Migration c9a6e184d320; unit test_association_knowledge_unit.py, test_completion_contracts.py, test_package_model_policy.py; API fixture service_tokens.py, test_api_surface.py.

Web:
- features/membership: benefitContracts.ts, MembershipBenefitForm.tsx, MembershipBenefitUsage.tsx, BenefitDefinitionsPage.tsx; CatalogPage, MemberDetailPage, MembershipPackagePanel.
- features/aiAssistant: knowledgeContracts.ts, KnowledgeDocumentsPage.tsx, AiAssistantPage.tsx (trang KnowledgeConfigurationPage của SA đã gỡ ngày 15/10/2026).
- Networking meeting contract/CreateMeetingPanel và error copy; routes.tsx; nav SA/AA.
- Tests membershipBenefitsKnowledge.test.tsx, aiAssistant.test.tsx.

Mobile:
- Membership repository, MembershipBenefitsCubit, membership_benefit_widgets.dart, membership_package_panel.dart, workflow_messages.dart.
- Assistant repository/cubit/page và AssistantMessageCard; networking meeting repository/cubit/form, networking_messages.dart.
- Widget test association_knowledge_test.dart.

Chung: deploy/local-dev/Bootstrap/Program.cs và contract markdown ở cả 3 repo. Các helper/test log/SQL preview nằm trong .artifacts, không phải source production.

Rà soát: UI không có danh sách tên quyền lợi/đơn vị/hạn mức bán hàng cứng; render API. Company assistant không còn source_types/top_k cố định trong transport. Disclaimer/no-evidence message ở reference data + DB, không ở prompt/UI. Mã enforcement, trạng thái/protocol enum, technical safety bounds và bản dịch label vẫn là cấu trúc kỹ thuật trong code.


Lệnh APK đã pass trên máy này (biến môi trường chỉ trong shell build):

```powershell
$env:ANDROID_HOME = 'E:\WorkDev\Android\Sdk'
$env:ANDROID_SDK_ROOT = $env:ANDROID_HOME
$env:JAVA_HOME = 'E:\WorkDev\Android\AndroidStudio\jbr'
Push-Location ..\SEP490_GFA26SE027_FA26SE021_FE_MOBILE\android
try {
  .\gradlew.bat assembleDebug --no-daemon --max-workers=2 '-Pkotlin.incremental=false' '-Pkotlin.compiler.execution.strategy=in-process' '-Ptarget-platform=android-arm,android-arm64,android-x64' '-Ptarget=lib/main.dart'
} finally { Pop-Location }
```

Máy khác dùng đường dẫn SDK/JDK của máy đó. Artifact: `FE_MOBILE/build/app/outputs/flutter-apk/app-debug.apk`. Gradle còn cảnh báo deprecated features/native access từ tooling; không coi build này là không có cảnh báo.

## Cập nhật 15/10/2026: AA quản lý, popup rõ ràng và có thể bật lại

- Gỡ menu, route, component và API CRUD danh mục/policy của SA. Không chuyển quyền thay đổi danh mục dùng chung cho AA; danh mục này tiếp tục là dữ liệu tham chiếu hệ thống.
- AA dùng `/association/ai-documents`: tải/thay file và chỉnh thông báo bằng popup có focus, giữ nội dung khi lỗi, có nút tải lại để thử tiếp.
- ACTIVE → Ngừng sử dụng → INACTIVE → Kích hoạt lại → ACTIVE. Kích hoạt lại dùng đúng tenant/version, không tăng sourceVersion và không vượt số tài liệu đang dùng cho phép.
- Lỗi đồng bộ bật/tắt giữ trạng thái đã xác nhận, không biến tài liệu đã xử lý thành FAILED rồi mất đường bật lại. Lỗi upload vẫn cần thay file hợp lệ.
- Business vẫn đọc policy/citations cho chat theo quyền owner/membership; không quản lý tài liệu. SA vẫn quản lý provider/model và gói như trước.
- Không đổi schema, không thêm/apply migration, không ghi dữ liệu local, không commit/push.

Nguyên nhân UI cũ: form Sửa danh mục SA được chèn cuối trang, không có popup; loại tài liệu INACTIVE không có nút bật lại. Trang này đã được loại khỏi SA. Đồng thời sửa phòng ngừa lỗi FAILED khi toggle tài liệu AA và có test retry.

Kiểm tra cập nhật AA ngày 15/10/2026:
- Company unit test: 75/75 PASS; solution Release build 0 warnings, 0 errors. Integration suite chỉ build, không chạy.
- Web: typecheck và ESLint PASS; full Vitest 322/322 PASS; production build PASS, có cảnh báo chunk lớn hơn 500kB.
- DB chỉ đọc: 2 loại tài liệu ACTIVE, 1 INACTIVE, chưa có tài liệu hiệp hội được tải lên. Không tự đổi trạng thái dữ liệu cũ; thao tác bị phản ánh thuộc danh mục SA cũ đã gỡ.
- Chưa kiểm E2E bằng phiên AA đang đăng nhập. Restart Company Membership để nạp thay đổi BE, tải lại Web và đăng nhập AA để dùng trang Tài liệu trợ lý AI.

## Chat tư vấn chỉ dành Business (15/10/2026)

Gỡ menu/route chat `/association/ai-assistant`, component AA và 3 API chat tenant-only của Company. Chat Business giữ nguyên route, kiểm tra owner + Company ACTIVE + membership ACTIVE và hạn mức. AA vẫn dùng `/association/ai-documents` để quản lý nguồn trả lời và thông báo. Không đổi schema hay dữ liệu.
