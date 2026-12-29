# Integration test theo luồng

Bộ này chạy các integration test của đăng nhập (Auth) và sáu luồng chính MF01–MF06. Mỗi test nằm trong service của nó và mang nhãn luồng: `[Trait("Flow", "MF02")]` ở .NET, marker `mf05`/`mf06` ở AI service. Test không thuộc luồng nào (biểu quyết, tin tức, thông báo, hỗ trợ, xuất nhật ký, cấu hình AI…) không có nhãn và chỉ chạy khi chạy cả project.

## Chạy

Cần .NET 8 SDK và Docker (Linux containers); MF05, MF06 cần thêm `.venv` của ai-service (xem [README của AI](../../services/ai-service/tests/integration/README.md)). Mỗi project tự tạo PostgreSQL riêng, không dùng database dev.

```powershell
tests/flows/run.ps1              # cả bộ
tests/flows/run.ps1 -Flow MF04   # một luồng
```

Trong một project: `dotnet test <project> -c Release --filter "Flow=MF02"`, hoặc `pytest tests/integration -m mf05`. Workflow *Backend Unit and Integration Tests* trên GitHub dùng cùng nhãn.

## Chức năng và test

| Chức năng | Test |
|---|---|
| **Auth** | |
| Đăng ký, xác minh email | AccountAccessTests: RegisteredBusiness, FiveWrongVerificationCodes |
| Đăng nhập, đăng xuất | AuthenticationTests; AuthorizationQueryTests: Subject_IsActiveOnly |
| Xác thực hai bước | TwoStepVerificationTests |
| Lấy lại mật khẩu | AccountAccessTests: ForgottenPassword |
| Đổi mật khẩu, quản lý phiên | AccountAccessTests: ChangedPassword, EndingAnotherSession |
| **MF01** | |
| Tạo hiệp hội | AssociationOnboardingTests; SupportAndOnboardingTests: DuplicateSubdomain, ReservedSubdomain; AssociationSearchTests: AdminSearch |
| Nộp và duyệt hồ sơ pháp lý | AssociationOnboardingTests: ApprovedLegalDocuments, DocumentsSentBack; LegalQueueTests; LegalRejectionTests |
| Mua gói nền tảng | SupportAndOnboardingTests: InitialPlan, UnpaidTenant, VerifiedPayment |
| Đăng ký và duyệt tài khoản nhận tiền | PayoutAccountReviewTests |
| Tạo gói hội viên | MembershipPackageCatalogTests |
| Tạo vai trò và nhân viên | StaffOnboardingTests; RoleGovernanceTests |
| **MF02** | |
| Nộp và duyệt hồ sơ doanh nghiệp | CompanyRegistrationTests; VerificationRejectionTests |
| Xin gia nhập, duyệt đơn | MembershipJourneyTests; ApplicationWithdrawTests; StaffAuthorizationTests |
| Mua gói hội viên | PackagePurchaseRuleTests; PaymentIntentTests; PayOsWebhookTests; PayOsClientContractTests; InvoiceRlsTests |
| Gia hạn, đổi gói | MembershipJourneyTests: RenewedPlan, ChangedPlan; BrokerDeliveryTests: ConsumedMembershipEmail |
| Tạm ngưng, khôi phục, rời hội | MembershipJourneyTests: SuspendedMember; PackagePurchaseRuleTests: LeavingAndRejoining |
| **MF03** | |
| Đăng tin mua, bán | PartnerJourneyTests: Post; NetworkingFlowsTests; B2BPackageAccessTests |
| Gợi ý đối tác | NetworkingFlowsTests: AiFailure, ReciprocalMatch |
| Gửi và trả lời kết nối | PartnerJourneyTests: ReceivedRequest; NetworkingFlowsTests: ConnectionRetry, ConcurrentRequests, Acceptance |
| Nhắn tin, gửi file | PartnerJourneyTests: ConnectedCompanies; NetworkingFlowsTests: MessageOver10000Characters, MoreThanFiveFiles |
| Hẹn gặp, xác nhận đã gặp | PartnerJourneyTests: Meeting; NetworkingFlowsTests: ConcurrentMeetingRetries, PendingInvite |
| **MF04** | |
| Tạo, công bố sự kiện | EventJourneyTests: Members_SeeAndJoin; ParticipantEventListTests |
| Đăng ký, danh sách chờ | EventJourneyTests: CancelledSeat; CommunityFlowsTests: FullEvent |
| Đóng phí sự kiện | EventJourneyTests: PaidSeat; CommunityFlowsTests: PaidEvent |
| Check-in QR, thủ công | CommunityFlowsTests: VenueCheckIn; EventJourneyTests: ManualCheckIn |
| Hủy sự kiện, ghi nhận hoàn phí | EventJourneyTests: FeeOfACancelledEvent; CommunityFlowsTests: PaidCancellation |
| **MF05** | |
| Quản lý tài liệu AI | test_association_knowledge_flow; test_document_files; test_document_retrieval |
| Hỏi trợ lý, xem nguồn | test_assistant_*; test_service_flows |
| Cuộc trò chuyện mới | test_association_knowledge_flow |
| **MF06** | |
| Lịch phân loại | EngagementScheduleTests |
| Xem, chạy lại phân loại, lý do | EngagementEvaluationTests; EngagementRosterTests; EngagementSignalStoreTests; test_service_flows |
| Gợi ý chăm sóc từ AI | CareSuggestionTests; test_member_care_flow |

## Thêm test

Đặt test trong service có hành vi đó, gắn nhãn luồng rồi thêm tên vào bảng trên. Luồng đi qua service mới thì thêm service đó vào `$flows` trong `run.ps1`.
