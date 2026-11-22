# Thanh toán: phần Platform, Notification, Community và Web

## Đã thực hiện
- Kỳ nền tảng chưa trả tiền có hạn 14 ngày từ lúc yêu cầu. Worker chỉ hủy sau khi Billing xác nhận đóng giao dịch và hóa đơn VOID.
- Tác vụ kiểm tra lại trạng thái dưới khóa tenant. Tiền đã về, kết quả chưa rõ hoặc Billing gián đoạn: giữ kỳ chờ, ghi log và thử lại; không tự hủy khoản đã thu.
- AA tự hủy gói đầu qua hồ sơ được cấp, bắt buộc lý do và đúng mã kỳ đang xem. Sau khi hủy được chọn lại gói; giữ nguyên kỳ, hóa đơn và lịch sử cũ.
- Thông báo trước hạn 7 ngày và 1 ngày qua outbox. Không nhắc khi đã có kỳ kế tiếp trả tiền; kiểm tra lại trước khi gửi. Event ID cố định theo kỳ và mốc nhắc để chống trùng.
- SA tạo/sửa giá gói ngoài số nguyên 1.000–50.000.000 đồng: HTTP 400, PLAN_PRICE_OUT_OF_RANGE.
- Web dùng chung nơi lưu mã yêu cầu, xử lý giao dịch kết thúc, lỗi và giới hạn giá. Không lưu URL PayOS, token hoặc credential.
- Web gửi returnPath, dẫn về đúng khu vực thanh toán; vẫn xác minh Billing, không tin status trên URL.
- Business xác nhận hủy khoản chờ trước khi rời hiệp hội. AA có thao tác hủy khoản mua chờ với lý do.
- Giữ chặn hủy sự kiện đã thu phí, diễn đạt rõ và gợi ý đóng đăng ký.
- Đã bỏ cấu hình form gói hội viên cũ không còn caller, gom phần lưu giao dịch và thông báo lỗi trùng nhau.

## API mới thuộc Platform
POST /platform-tenant/api/association-registrations/{registrationId}/initial-billing/cancel

Body: {subscriptionId, reason}. Chỉ tài khoản được cấp hiệp hội được gọi. Trả 204 khi hủy thành công hoặc khi thử lại đúng kỳ đã hủy. Không hủy kỳ khác nếu người dùng đã chọn gói mới.

Initial payment cũng nhận returnPath và chuyển nguyên giá trị sang Billing. Các reader gói đầu loại kỳ CANCELLED khỏi lựa chọn hiện tại, không xóa lịch sử.

## Kiểm tra
- Platform: 31/31 test chính sách/domain không cần DB. Project integration đã được compile, không chạy các case tạo DB/schema.
- Notification: 67/67 unit test.
- Community: 101/101 unit test.
- Web tập trung thanh toán: 131 đạt, 0 lỗi; các case cũ ngoài thanh toán được loại khỏi lượt tập trung.
- Web toàn bộ: 546 đạt, 44 lỗi / 590 test. 44 tên test lỗi trùng hoàn toàn báo cáo baseline trước đợt sửa.
- TypeScript và ESLint các file sửa đạt. ESLint toàn repo còn 2 lỗi và 2 cảnh báo cũ ở NotificationBell, TenantsPage, BenefitDefinitionsPage, SupportPages.
- Kết quả JSON/log ở FE_WEB/.artifacts/payment-*. Chưa gọi PayOS thật hoặc kiểm thử xuyên service.

## DB và vận hành
Không thêm bảng/cột, không cần migration, không áp SQL hay sửa dữ liệu DB.
SubscriptionTransition:Enabled mặc định bật; cấu hình môi trường có thể ghi đè.
Nhắc gia hạn dùng cấu hình NotificationSupport và credential Platform → Notification sẵn có.
Restart các service sau khi hợp nhất với thay đổi của Claude. Chưa restart trong đợt này.

## Phần cần Claude hoàn tất/đối chiếu
- Billing: H1/H2, hỏi lại PayOS trước khi trả link, áp hạn invoice cho mọi checkout.
- Company: H3/H4/H5, tự hủy kỳ mua hội viên 7 ngày, ghi lịch sử VOID, hoãn kích hoạt khi AA tạm ngừng hội viên.
- Mobile: khôi phục link và xử lý trạng thái kết thúc.
- MemberPackageTerm hiện chưa trả subscriptionId. Web lấy sourceId từ hóa đơn Billing khi cần hủy. Nên bổ sung subscriptionId vào DTO để AA cũng hủy được kỳ chưa tạo xong hóa đơn; không dùng ID tự suy đoán.
- Khi returnPath cũ không có, phí sự kiện về danh sách sự kiện vì sourceId là mã đăng ký, không phải eventId. Giao dịch mới gửi đường dẫn chi tiết tại thời điểm khởi tạo.

Không sửa Billing, Company, IAM hoặc Mobile. Không thêm hoàn tiền, không commit/push.

## File thay đổi thuộc phạm vi này
BE:
- services/community-event-service/src/BizConnect.CommunityEvent.API/Foundation.cs
- services/community-event-service/src/BizConnect.CommunityEvent.Application/Events/EventAccess.cs
- services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/BillingEventFeeClientTests.cs
- services/notification-service/src/BizConnect.Notification.Application/InApp/InAppNotifications.cs
- services/notification-service/tests/BizConnect.Notification.UnitTests/InAppNotificationServiceTests.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.API/Controllers/InitialSubscriptionPaymentsController.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.API/ErrorHandling/ApiExceptionHandler.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.API/appsettings.json
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Abstractions/IInitialSubscriptionPayment.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Common/ApplicationExceptions.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Features/InitialSubscriptionPayments/Commands/Cancel/CancelCommand.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Features/InitialSubscriptionPayments/Commands/Pay/PayCommand.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Features/InitialSubscriptionPayments/Commands/Pay/PayCommandHandler.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Integration/SubscriptionPaymentDeadline.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Integration/SubscriptionRenewalNotice.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/PlatformCatalog/ImplementedCatalog.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/PlatformCatalog/PlatformCatalogService.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Tenants/TenantOnboardingService.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Domain/Entities/AssociationRegistration.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Identity/AdminTenantSetup.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Identity/InitialSubscriptionPayment.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Identity/InvoiceOutboxDispatcher.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Identity/SubscriptionInvoiceCancellation.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Identity/SupportWorkflowWorker.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Persistence/Repositories/SubscriptionRepository.cs
- services/platform-tenant-service/src/BizConnect.PlatformTenant.Infrastructure/Persistence/Repositories/TenantActivationRepository.cs
- services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SubscriptionRenewalPolicyTests.cs

Web:
- src/core/errors/errorMessages.ts
- src/features/associationOnboarding/pages/RegistrationPaymentPage.tsx
- src/features/community/model/communityErrors.ts
- src/features/event/api/eventFeeApi.ts
- src/features/event/components/EventFee.tsx
- src/features/event/pages/EventAdminPages.tsx
- src/features/event/pages/EventMemberPages.tsx
- src/features/membership/components/MembershipPackageEditorDialog.tsx
- src/features/membership/model/membershipContracts.ts
- src/features/membership/model/promotionContracts.ts
- src/features/membership/model/useWorkflowResource.ts
- src/features/membership/pages/MemberDetailPage.tsx
- src/features/membership/pages/PromotionsPage.tsx
- src/features/notification/model/notifications.ts
- src/features/payment/model/paymentAttempt.ts
- src/features/payment/model/paymentConfigurationError.ts
- src/features/payment/model/paymentExperience.ts
- src/features/payment/pages/PaymentPage.tsx
- src/features/payment/pages/PaymentReturnPage.tsx
- src/features/platform/api/billingApi.ts
- src/features/platform/api/platformApi.ts
- src/features/platform/components/PlanEditorDialog.tsx
- src/features/platform/model/billingContracts.ts
- src/features/platform/model/paymentAttempts.ts
- src/features/platform/model/platformErrors.ts
- src/features/subscription/components/TermPayment.tsx
- src/features/subscription/pages/SubscriptionDetailPage.tsx
- src/features/subscription/pages/SubscriptionPage.tsx
- tests/features/associationPlatform.test.tsx
- tests/features/companyMembership.test.tsx
- tests/features/packagePromotions.test.tsx
- tests/features/paymentRecovery.test.tsx
