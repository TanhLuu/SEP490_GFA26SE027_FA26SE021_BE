"""Các ca đại diện cho ba mẫu Report 5; tái sử dụng test nghiệp vụ hiện có."""
CASES = []


def case(code, module, runner, source, selector, target, title, kind, condition, procedure, expected, *, level="Unit", repo="be"):
    CASES.append(dict(id=code, module=module, runner=runner, repo=repo, source=source,
        selector=selector, target=target, title=title, kind=kind, condition=condition,
        procedure=procedure, expected=expected, level=level,
        report="Unit Test.xls" if level == "Unit" else "Test Report.xlsx"))


def unit(code, service, area, cls, method, target, title, kind, condition, expected):
    source = f"services/{service}/tests/BizConnect.{area}.UnitTests/{cls}.cs"
    case(code, area, "dotnet", source, method, target, title, kind, condition,
         f"Gọi {target} với các dữ liệu và trạng thái đã nêu; đối chiếu kết quả và thay đổi dữ liệu.", expected)


# Một Fact là một ca đại diện. Một số Fact kiểm tra nhiều giá trị cùng quy tắc;
# số phép khẳng định không được cộng thêm thành số ca báo cáo.
unit("UT-01", "iam-service", "IAM", "SecurityPolicyTests", "Password_policy_accepts_valid_input_and_exact_length_boundaries",
     "PasswordPolicy.Validate", "Mật khẩu hợp lệ và giới hạn độ dài", "B",
     "Mật khẩu đủ thành phần; độ dài tại, dưới và trên giới hạn của chính sách.",
     "Chấp nhận giá trị hợp lệ; từ chối giá trị ngoài giới hạn với đúng mã lỗi.")
unit("UT-02", "iam-service", "IAM", "SecurityPolicyTests", "Invalid_password_composition_is_rejected",
     "PasswordPolicy.Validate", "Từ chối mật khẩu thiếu thành phần", "A",
     "Mật khẩu ngắn, thiếu chữ hoa/chữ thường/số/ký tự đặc biệt hoặc dùng ký tự không được phép.", "Mọi giá trị không hợp lệ bị từ chối.")
unit("UT-03", "iam-service", "IAM", "SecurityPolicyTests", "System_roles_accept_only_their_scope",
     "ScopeRules.SystemCompatible", "Vai trò đúng phạm vi", "A",
     "Ba vai trò hệ thống được ghép với các loại phạm vi nền tảng, hiệp hội và doanh nghiệp.", "Chỉ cặp vai trò và phạm vi hợp lệ được chấp nhận.")
unit("UT-04", "iam-service", "IAM", "SecurityPolicyTests", "Failed_login_lockout_expires_and_success_clears_failures",
     "LoginSecurityPolicy.Fail / IsLocked / Succeed", "Khóa đăng nhập và hết thời gian khóa", "B",
     "Đồng hồ cố định; số lần sai đạt ngưỡng rồi tới đúng thời điểm hết khóa.", "Khóa đúng ngưỡng; hết khóa đúng hạn; đăng nhập thành công xóa bộ đếm sai.")
unit("UT-05", "company-membership-service", "CompanyMembership", "MembershipPackageTests", "PurchaseIsIdempotentAndOnePendingInvoiceUsesOfferPrice",
     "MembershipPackageService.PurchaseAsync", "Mua gói không tạo trùng", "N",
     "Hội viên đủ quyền; gói hợp lệ; gọi lại cùng yêu cầu mua.", "Giữ một đơn chờ và một hóa đơn; giá lấy từ phiên bản gói.")
unit("UT-06", "company-membership-service", "CompanyMembership", "MembershipPackageTests", "DisabledOrForeignOfferCannotBePurchased",
     "MembershipPackageService.PurchaseAsync", "Từ chối gói ngừng bán hoặc khác hiệp hội", "A",
     "Gói không còn bán hoặc thuộc hiệp hội khác.", "Từ chối mua; không kích hoạt hội viên bằng gói không hợp lệ.")
unit("UT-07", "company-membership-service", "CompanyMembership", "MembershipPackageTests", "PaidTermSurvivesCatalogChangesAndDuplicateDeliveryDoesNotExtend",
     "BillingInvoiceStatusHandler.HandleVerifiedBillingAsync / MembershipPackageService.HistoryAsync", "Bảo toàn kỳ đã trả tiền", "N",
     "Kỳ đã thanh toán; danh mục gói đổi; thông báo thanh toán được gửi lại.", "Kỳ đã mua giữ nguyên; sự kiện lặp không gia hạn thêm lần nữa.")
unit("UT-08", "billing-payment-service", "BillingPayment", "PayOsProtocolTests", "ClientCreatesALinkVerifiesSignedDataAndReadsTheAuthoritativeState",
     "PayOsClient.CreateAsync / QueryAsync", "Chỉ tin phản hồi thanh toán đã xác minh", "A",
     "HTTP handler giả lập trả dữ liệu đã ký, sau đó sửa chữ ký.", "Đọc đúng link và trạng thái đã ký; phản hồi bị sửa bị từ chối.")
unit("UT-09", "billing-payment-service", "BillingPayment", "PayOsProtocolTests", "CredentialsOfAnotherMerchantAreRefused",
     "PayOsClient.CreateAsync", "Không dùng thông tin merchant khác", "A",
     "Credential trả về thuộc merchant khác với đích thanh toán.", "Từ chối tạo thanh toán bằng thông tin không đúng merchant.")
unit("UT-10", "billing-payment-service", "BillingPayment", "EventFeeInvoiceTests", "InvoicesTheRegistrationAtTheEventPriceOnceAndReturnsTheSnapshotOnRetry",
     "EventFeeInvoiceService.CreateAsync", "Hóa đơn sự kiện dùng giá chuẩn và chống trùng", "N",
     "Đăng ký sự kiện có phí; gửi lại yêu cầu lập hóa đơn.", "Chỉ lập một hóa đơn và trả lại snapshot giá của lần đầu.")
unit("UT-11", "b2b-networking-service", "B2BNetworking", "BusinessPostExpiryTests", "EndBoundaryClosesDisplayBeforeWorkerAndCannotBeExtendedAfterwards",
     "BusinessNeedPolicy.EffectiveStatus", "Bài hết hạn đúng thời điểm", "B",
     "Đồng hồ chạm đúng hạn bài trước khi worker chạy.", "Bài không còn hiển thị đang mở và không kéo dài lại bài đã kết thúc.")
unit("UT-12", "b2b-networking-service", "B2BNetworking", "TradeDetailsTests", "RejectsContradictoryPricesMissingUnitsAndInvalidPrecision",
     "BusinessNeedTradeDetails.Normalize", "Giá, số lượng và đơn vị hợp lệ", "A",
     "Giá/số lượng không hợp lệ, thiếu đơn vị, sai độ chính xác hoặc khoảng thời gian đảo ngược.", "Từ chối dữ liệu sai; vẫn cho phép thông tin giao dịch tùy chọn.")
unit("UT-13", "community-event-service", "CommunityEvent", "SurveyHardeningTests", "Invalid_answers_do_not_consume_participation",
     "SubmitSurveyResponseCommandHandler.Handle", "Trả lời sai không mất lượt khảo sát", "A",
     "Câu trả lời khảo sát vi phạm quy tắc của câu hỏi.", "Từ chối câu trả lời sai mà không ghi nhận đã tham gia.")
unit("UT-14", "community-event-service", "CommunityEvent", "VotingAndEventLifecycleTests", "QuorumRoundsUp_AndMajorityCannotOverrideMissingTurnout",
     "VotingResultCalculator.Calculate", "Tính ngưỡng biểu quyết", "B",
     "Ba doanh nghiệp đủ điều kiện, yêu cầu tối thiểu 50%; thử một rồi hai phiếu.", "Cần hai phiếu; đủ đa số nhưng thiếu lượt tham gia vẫn không công nhận.")
unit("UT-15", "community-event-service", "CommunityEvent", "VotingAndEventLifecycleTests", "RegistrationDeadlineIsExclusive_AndClosingDoesNotCompleteEvent",
     "EventRegistration.Create / Event.Transition", "Đăng ký tại hạn đóng sự kiện", "B",
     "Đăng ký tại đúng thời điểm đóng; đóng đăng ký khi sự kiện chưa hoàn tất.", "Không nhận đăng ký tại hạn đóng; đóng đăng ký không đồng nghĩa hoàn tất sự kiện.")
unit("UT-16", "notification-service", "Notification", "InAppNotificationServiceTests", "CreatedNotificationsArePublishedOnce_ReplaysAreNot",
     "InAppNotificationService.CreateAsync", "Thông báo không gửi trùng", "N",
     "Cùng sự kiện thông báo được xử lý lại.", "Chỉ thông báo mới được phát; bản gửi lặp không phát thêm.")
unit("UT-17", "notification-service", "Notification", "InAppNotificationServiceTests", "APublishFailureNeverLosesTheStoredNotification",
     "InAppNotificationService.CreateAsync", "Lỗi phát không làm mất thông báo", "A",
     "Thông báo đã lưu nhưng bên phát realtime ném lỗi.", "Thông báo đã lưu vẫn còn; không mất dữ liệu do lỗi phát.")
unit("UT-18", "insights-audit-service", "InsightsAudit", "PolicyEngagementAnalyzerTests", "UnknownWithoutNumericScoreIsPreserved",
     "PolicyEngagementAnalyzer.AnalyzeAsync", "Không suy diễn điểm khi thiếu dữ liệu", "A",
     "AI trả trạng thái chưa xác định và không có điểm số.", "Giữ trạng thái chưa xác định; không tự tạo điểm số.")
for code, source, selector, target, title, kind, condition, expected in [
    ("UT-19", "test_assistant_grounding.py", "test_conflicting_fees_are_not_resolved_by_rank", "assistant_grounding.factual_answer", "Không tự chọn mức phí khi tài liệu mâu thuẫn", "A", "Hai đoạn tài liệu có mức phí mâu thuẫn.", "Không chọn một mức phí chỉ vì đoạn đó có hạng tìm kiếm cao hơn."),
    ("UT-20", "test_assistant_followup_subject.py", "test_omitted_subject_can_use_name_introduced_in_grounded_answer", "assistant_turn.planning_command / PlanValidator.validate", "Hiểu câu hỏi nối tiếp có căn cứ", "N", "Lượt trước có tên chương trình trong cả câu trả lời và nguồn; câu mới chỉ hỏi chi tiết.", "Giữ đúng chủ thể đã có bằng chứng; không mất ngữ cảnh."),
]:
    case(code, "AI", "pytest", "services/ai-service/tests/" + source, selector, target, title, kind,
         condition, "Đưa câu hỏi và bằng chứng fixture vào hàm xử lý; không gọi model thật.", expected)


# Tích hợp BE: tái sử dụng test có sẵn, không cần Vitest hoặc Flutter.
for code, service, area, filename, selector, title, condition, procedure, expected, level in [
    ("IT-01", "iam-service", "IAM", "Administration/AccountStateContractTests.cs", "State_changes_are_never_anonymous",
     "API quản trị từ chối người chưa đăng nhập", "MVC TestServer và mediator ghi nhận; không có danh tính đăng nhập.",
     "Gửi các lệnh thay đổi trạng thái tài khoản qua HTTP.", "Trả 401; không chuyển lệnh trái quyền tới mediator.", "HTTP contract integration (controlled mediator)"),
    ("IT-02", "company-membership-service", "CompanyMembership", "CommunityLookupTests.cs", "PrivateLookup_ValidatesTenantStatusUnknownTargets_AndFrozenMembershipIdentity",
     "Tra cứu gói và tư cách hội viên đúng hiệp hội", "PostgreSQL trong container do fixture sở hữu; chữ ký service và IAM được kiểm soát.",
     "Kiểm tra gói đang bán, ngừng bán, khác hiệp hội và không tồn tại; thay đổi trạng thái hội viên rồi đọc lại.",
     "Nhận đúng đối tượng của hiệp hội; gói ngừng bán vẫn hợp lệ cho hội viên cũ; snapshot cũ giữ nguyên.", "API integration (isolated PostgreSQL)"),
    ("IT-03", "billing-payment-service", "BillingPayment", "AssociationReconciliationTests.cs", "Aa_reconciles_only_own_payos_invoices_and_resynchronization_never_calls_provider_for_another_owner",
     "AA chỉ đối soát hóa đơn thuộc hiệp hội mình", "PostgreSQL trong container fixture; bộ đồng bộ PayOS được kiểm soát, không gọi nhà cung cấp thật.",
     "AA xem và đồng bộ lại giao dịch của mình; thử hóa đơn hiệp hội khác và hóa đơn nền tảng.",
     "Đúng phạm vi và quyền; không gọi đồng bộ nhà cung cấp cho hóa đơn của bên khác.", "API integration (isolated PostgreSQL, controlled PayOS)"),
    ("IT-04", "community-event-service", "CommunityEvent", "ContentApiTests.cs", "AuthorAndTenantCannotBeSpoofedAndIdsDoNotLeakAcrossRoutes",
     "API bài viết không tin tác giả và hiệp hội từ client", "HTTP host test với dữ liệu SQLite bộ nhớ và danh tính được kiểm soát.",
     "Tạo bài với trường giả mạo; dùng danh tính hiệp hội khác đọc lại theo các route.",
     "BE gán tác giả, hiệp hội và trạng thái chuẩn; không lộ bài qua route khác hiệp hội.", "API integration (SQLite, controlled identity)"),
    ("IT-05", "b2b-networking-service", "B2BNetworking", "TradeCatalogTests.cs", "ServerGeneratesDistinctCodesAndRejectsClientAssignedCodes",
     "API tự sinh mã đơn vị", "WebApplicationFactory B2B; SQLite bộ nhớ; IAM được kiểm soát.",
     "SA tạo hai đơn vị; gửi thêm yêu cầu tự gán mã.", "Mã do server sinh và khác nhau; từ chối mã tự gán.", "API integration (SQLite, controlled IAM)"),
    ("IT-06", "b2b-networking-service", "B2BNetworking", "ConnectionBlockPrivacyTests.cs", "OnlyUnblockerCanInviteImmediatelyAndChatWaitsForNewAcceptance",
     "API bỏ chặn và kết nối lại đúng quyền", "Hai doanh nghiệp trong fixture API; có lịch sử chặn.",
     "Bên chặn bỏ chặn; hai bên thử mời lại; thử chat trước và sau chấp nhận.",
     "Chỉ bên bỏ chặn được mời ngay; chỉ chat sau khi kết nối mới được chấp nhận.", "API integration (SQLite, controlled IAM)"),
    ("IT-07", "platform-tenant-service", "PlatformTenant", "AuthenticationTests.cs", "ProtectedSystemEndpoint_RejectsUnauthenticatedRequest",
     "API nền tảng yêu cầu xác thực", "WebApplicationFactory với cấu hình test; request không có phiên hợp lệ.",
     "Gọi GET /api/system/info.", "Trả HTTP 401.", "API integration (test host)"),
    ("IT-08", "notification-service", "Notification", "TemplateApiContractTests.cs", "Real_controller_accepts_content_without_locale_and_still_rejects_missing_subject",
     "API mẫu thông báo kiểm tra nội dung bắt buộc", "MVC TestServer và mediator được kiểm soát; không gửi email thật và không đọc DB.",
     "Tạo phiên bản với tiêu đề/nội dung hợp lệ; gửi lại thiếu tiêu đề.",
     "Trả 201 cho dữ liệu hợp lệ, 400 khi thiếu tiêu đề; lệnh sai không được chuyển tiếp.", "HTTP contract integration (controlled mediator)"),
]:
    case(code, area, "dotnet", f"services/{service}/tests/BizConnect.{area}.IntegrationTests/{filename}",
         selector, f"{area} HTTP API", title, "N", condition, procedure, expected, level=level)


# Chỉ chạy người dùng xác nhận/môi trường thật: không tự đánh Passed từ test giả lập.
for code, module, title, condition, procedure, expected in [
    ("ST-01", "Backend end-to-end", "Luồng API đăng ký đến mua gói", "Tài khoản SA/AA có MFA, bộ gọi API và dữ liệu test; PayOS dev/sandbox được xác nhận.", "Đăng nhập SA/AA qua MFA; gọi API nộp hồ sơ, SA duyệt, xin gia nhập, AA duyệt, mua gói và xác nhận thanh toán; đọc lại trạng thái qua API.", "Chỉ có phiên quản trị sau khi đủ MFA; quyền và trạng thái BE chỉ đổi sau bằng chứng thanh toán hợp lệ; đọc lại cho cùng kết quả."),
    ("ST-02", "Tenant isolation", "Cô lập API và schema hai hiệp hội", "Hai hiệp hội test riêng, role DB không đặc quyền; fixture được phép.", "Thử truy cập chéo tenant qua route/query/body/Host; đối chiếu dữ liệu schema và RLS.", "Từ chối truy cập trái phép; không lộ hoặc sửa dữ liệu hiệp hội khác."),
    ("ST-03", "AI", "Đối chiếu câu trả lời từ model thật", "Tài liệu test có đáp án chuẩn; có câu hỏi thiếu thông tin và câu nối tiếp.", "Gọi API trợ lý AI đang chạy; lưu câu hỏi, đáp án nguồn, câu trả lời và thời gian; chấm từng câu.", "Đúng nguồn và điều kiện; thiếu thông tin phải nói rõ; không suy diễn dữ liệu cá nhân."),
    ("ST-04", "Performance", "Đo tải nghiệp vụ và AI riêng", "Gateway và fixture test đã xác nhận; k6; ghi rõ VU, dữ liệu và máy chạy.", "Chạy tests/load/business.js với cấu hình được duyệt; tách chỉ số AI và nghiệp vụ.", "Báo số mẫu, lỗi, trung bình và P95; đối chiếu yêu cầu thời gian API trung bình dưới 500 ms; không kết luận từ dữ liệu thiếu."),
    ("ST-05", "Backup", "Khôi phục riêng schema hiệp hội", "Archive đã kiểm tra; DB tạm trống được người dùng cho phép.", "Dump schema hiệp hội và restore vào DB tạm theo runbook; đối chiếu số dòng.", "Khôi phục đủ dữ liệu và ràng buộc; không ghi đè DB ứng dụng."),
    ("ST-06", "Messaging infrastructure", "Broker ngừng và hoạt động lại", "Broker/DB test riêng; sự kiện thông báo có tenant và mã chống trùng.", "Ngừng broker test, phát sự kiện, bật lại rồi gửi lặp sự kiện.", "Outbox giữ để gửi lại; chỉ một thông báo đúng hiệp hội; không mất sự kiện."),
    ("ST-07", "Redis", "Cache dùng chung và hết hiệu lực đúng phạm vi", "Redis test riêng; hai tenant; bật cache theo cấu hình test.", "Đọc lặp cùng dữ liệu; thay đổi nguồn; đọc lại và thử từ hiệp hội khác.", "Có cache hit khi hợp lệ; dữ liệu đổi làm mất hiệu lực; không dùng chéo tenant."),
    ("ST-08", "Deployment", "Chuyển phiên bản và quay lui", "Traefik local, hai gateway khỏe; tải test đang chạy.", "Chuyển dần sang gateway mới rồi quay lui; lưu kết quả HTTP và số request mỗi bản.", "Chỉ chuyển khi health đạt; rollback hoạt động; báo tỷ lệ lỗi thực tế."),
]:
    case(code, module, "manual", "", "", "Backend và hạ tầng thật", title, "N", condition, procedure, expected, level="System / non-functional")

assert len(CASES) == 36
