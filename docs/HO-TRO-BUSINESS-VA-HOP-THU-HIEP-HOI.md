# Hỗ trợ Business → BizConnect hoặc hiệp hội

## Cách sử dụng

- Web Business: bấm tên người dùng → **Hỗ trợ**. Đã bỏ mục Hỗ trợ khỏi thanh điều hướng chính.
- Mặc định nơi nhận là **BizConnect — Quản trị nền tảng**. Có thể đổi sang hiệp hội liên quan trong danh sách server trả về. Form hiển thị rõ nơi sẽ nhận; danh sách và chi tiết cũng hiển thị nơi nhận.
- Hiệp hội liên quan dựa trên hồ sơ gia nhập và lịch sử hội viên của chính công ty, gồm cả hiệp hội đã rời; lọc tenant còn ACTIVE/SUSPENDED. Backend xác minh lại trước khi tạo, không dựa vào tenant hoặc tên client gửi.
- AA: **Hỗ trợ → Yêu cầu từ doanh nghiệp**. Có thể tiếp nhận, phản hồi, yêu cầu bổ sung và ghi kết quả xử lý. Mục **Gửi BizConnect** tiếp tục dành cho yêu cầu của chính AA.
- Business xác nhận hoặc báo còn vấn đề trong 7 ngày sau kết quả; nhắc ngày 5 và tự đóng ngày 7 như trước.
- Mobile Business có cùng lựa chọn nơi nhận; truy cập Hỗ trợ trong phần **Tài khoản**, thay cho thẻ Hỗ trợ ở trang chủ.

## Quyền và thông báo

- Business chỉ đọc/ghi yêu cầu của công ty được IAM xác nhận. AA chỉ xử lý hộp thư đúng hiệp hội của mình. API SA hỗ trợ nền tảng không đọc hoặc xử lý yêu cầu gửi riêng AA.
- Mỗi yêu cầu có một nơi nhận cố định. Không thêm quyền tài khoản hoặc thay đổi dữ liệu tổ chức khi gửi hỗ trợ.
- Thông báo tới AA dùng objectType `ASSOCIATION_SUPPORT_REQUEST`, dẫn tới `/association/support/inbox/{id}`. Phản hồi tới Business dùng `SUPPORT_REQUEST`, dẫn tới yêu cầu của công ty. Không đưa hội thoại hoặc khóa vào thông báo.
- Company lookup dùng HTTPS root server cấu hình tại `PlatformIntegration:CompanyBaseUrl`; không redirect/cookie, không log header hoặc cache thông tin xác thực. Mọi trang danh sách có giới hạn phân trang.

## DB và runtime

- Đã áp `20261018041859_RouteBusinessSupportToAssociations` vào DB local `platform_tenant_db`, dưới role sở hữu bảng, bằng script idempotent.
- Thêm cột nullable `recipient_tenant_id`, khóa ngoại, chỉ mục và ràng buộc chỉ yêu cầu Business được có nơi nhận hiệp hội. Yêu cầu cũ không đổi nơi nhận.
- Sửa lỗi cũ: ràng buộc `support_messages.author_role` thiếu `BUSINESS` dù code đã ghi giá trị này. Ràng buộc mới nhận AA/SA/BUSINESS/SYSTEM.
- Trước/sau migration vẫn **2 yêu cầu, 0 tin nhắn**. Có backup đã kiểm tra tại `.artifacts/support-routing/support-before-routing.dump`. Không tạo/xóa database hoặc container.
- Down migration có chốt chặn nếu đã có yêu cầu gửi hiệp hội hoặc tin nhắn Business, tránh rollback làm đổi nơi nhận hay mất nghĩa lịch sử.
- Đã cấu hình địa chỉ Company local qua user-secrets; Bootstrap cũng lưu cấu hình tương ứng cho lần thiết lập sau.
- Đã khởi động lại Platform; Swagger có API recipients và support-inbox, readiness HTTP 200.

## Kiểm chứng

- BE: 23/23 test liên quan đạt; gồm một kịch bản dùng schema tạm riêng trong DB test đã có `platform_tenant_db_test`, kiểm tra query phân quyền, tên nơi nhận, quy trình xử lý và nội dung outbox. Schema test được dọn sau khi chạy. Không tạo database.
- EF: `has-pending-model-changes` báo không có chênh lệch.
- Web: 106/106 test trong supportWorkflow, companyMembership và displayNames; TypeScript, lint các file thay đổi, build đạt. Build còn cảnh báo chunk lớn đã có.
- Mobile: toàn bộ 211/211 test đạt; analyze không có lỗi; repository test kiểm tra nơi nhận được gửi trên đúng kênh company.
- Chưa thử gửi yêu cầu bằng tài khoản người dùng thật trên trình duyệt/điện thoại, và chưa thử push FCM thật cho nhánh AA mới. Kiểm thử outbox không đồng nghĩa thông báo đã đến thiết bị thật.
- Không chạy lại toàn bộ test Web hoặc toàn bộ các service BE ở đợt này.

Lệnh chính:

```text
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/BizConnect.PlatformTenant.IntegrationTests.csproj --configuration Release --artifacts-path .artifacts/support-routing/build --filter "FullyQualifiedName~AssociationSupportRoutingTests|FullyQualifiedName~CompanySupportTests|FullyQualifiedName~CompanySupportRelationsTests|FullyQualifiedName~SupportWorkflowDomainTests"
dotnet ef migrations has-pending-model-changes --project <Platform Infrastructure> --startup-project <Platform Infrastructure> --configuration MigrationSupport
node node_modules/typescript/bin/tsc -b --noEmit
node node_modules/vitest/vitest.mjs run tests/features/supportWorkflow.test.tsx tests/features/companyMembership.test.tsx tests/features/displayNames.test.tsx
node node_modules/vite/bin/vite.js build
flutter analyze lib test
flutter test --reporter expanded
```

## File thay đổi

BE Platform: domain SupportRequest; SupportContracts, CompanySupportService, SupportService và AssociationSupportService mới; DTO danh sách; SupportRepository, SupportConversationRepository, PlatformListQueries và AssociationSupportInbox mới; cấu hình EF, snapshot/migration; CompanySupportRequestsController, AssociationSupportInboxController mới, CompanySupportRelations mới và DI/Program; SupportWorkflowWorker, appsettings; ba file test hỗ trợ. Bootstrap bổ sung địa chỉ Company. Contract `business-support-routing.md` có tại cả ba repo.

Web: BusinessShell, BusinessAccountMenu; SupportWorkspace, SupportConversation, platformApi, contracts/labels; BusinessSupportPages, SupportPages/routes và điều hướng thông báo; supportWorkflow/companyMembership tests.

Mobile: SupportRepository, support_pages; account_page, business_shell; support_repository_test.

Không commit/push. Các thay đổi khác đang có trong workspace được giữ nguyên.
