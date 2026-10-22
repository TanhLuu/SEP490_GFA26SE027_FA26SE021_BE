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


def web(code, module, filename, selector, title, condition, procedure, expected):
    case(code, module, "vitest", "tests/" + filename, selector, "Web component + API adapter", title, "N",
         condition, procedure, expected, level="Component integration", repo="web")


web("IT-01", "IAM", "features/auth/loginSession.test.tsx", "completes the MFA challenge and routes a SUPER_ADMIN to the platform surface",
    "Đăng nhập SA qua MFA", "IAM giả lập yêu cầu MFA.", "Nhập đăng nhập, hoàn thành mã MFA hợp lệ.", "Đi tới giao diện SA sau khi xác thực đủ.")
web("IT-02", "IAM", "features/auth/loginSession.test.tsx", "shows the IAM credential error and stays on the login page",
    "Đăng nhập sai", "IAM giả lập trả lỗi thông tin đăng nhập.", "Gửi biểu mẫu đăng nhập.", "Hiện lỗi và giữ trang đăng nhập.")
web("IT-03", "CompanyMembership", "features/companyMembership.test.tsx", "verified applicant creates a draft without BUSINESS_OWNER authority",
    "Tạo hồ sơ doanh nghiệp", "Tài khoản đã xác minh, chưa có vai trò chủ doanh nghiệp.", "Điền hồ sơ và lưu nháp.", "Lưu hồ sơ theo quyền nộp hồ sơ; không tự cấp quyền doanh nghiệp.")
web("IT-04", "CompanyMembership", "features/companyMembership.test.tsx", "AA approval waits for owner package selection without accepting a price or due date",
    "AA duyệt gia nhập", "Có đơn gia nhập chờ AA duyệt.", "AA duyệt bằng phiên bản hiện tại.", "Chờ doanh nghiệp chọn gói; không nhập giá và hạn thanh toán tùy ý.")
web("IT-05", "CompanyMembership", "features/companyMembership.test.tsx", "creates a purchase with only immutable version and idempotency key, then offers payment",
    "Mua gói hội viên", "Có phiên bản gói được API cung cấp.", "Chọn gói và xác nhận mua.", "Gửi phiên bản gói và mã chống trùng; có thao tác thanh toán từ kết quả API.")
web("IT-06", "PlatformTenant", "features/platformOverview.test.tsx", "hiện số liệu và biểu đồ từ API, cùng quota hiệp hội được chọn",
    "Dashboard SA dùng dữ liệu API", "API giả lập có số liệu nền tảng và quota.", "Mở dashboard SA và xem hiệp hội được chọn.", "Số liệu, biểu đồ và quota lấy từ API.")
web("IT-07", "CommunityEvent", "features/newsCompletion.test.tsx", "renders supported formatting while keeping HTML, script links and external images inert",
    "Đọc bài viết an toàn", "Bài viết có định dạng hỗ trợ và nội dung không an toàn.", "Hiển thị nội dung bài viết.", "Giữ định dạng hợp lệ; không chạy HTML/script hoặc tải ảnh ngoài không được phép.")
web("IT-08", "CommunityEvent", "features/eventFee.test.tsx", "revalidates the same checkout when reopened and reports success after a check",
    "Tiếp tục thanh toán sự kiện", "Có phiên thanh toán và phản hồi kiểm tra trạng thái giả lập.", "Mở lại thanh toán, kiểm tra kết quả.", "Dùng lại checkout; chỉ báo thành công sau kiểm tra trạng thái.")
web("IT-09", "CommunityEvent", "features/community.test.tsx", "validates required survey answers and submits typed answers",
    "Trả lời khảo sát", "Khảo sát có câu bắt buộc và các loại câu hỏi.", "Thử thiếu câu bắt buộc; bổ sung rồi gửi.", "Chặn thiếu dữ liệu; gửi câu trả lời đúng kiểu.")
web("IT-10", "CommunityEvent", "features/community.test.tsx", "casts one vote with the chosen option only and shows the voted state",
    "Tham gia biểu quyết", "Doanh nghiệp đủ điều kiện, chưa bỏ phiếu.", "Chọn phương án và gửi phiếu.", "Gửi đúng phương án và hiện trạng thái đã bỏ phiếu.")
web("IT-11", "B2BNetworking", "features/b2bNetworking.test.tsx", "lets only the recipient accept a pending connection, sending the current version",
    "Chấp nhận kết nối", "Doanh nghiệp đang nhận lời mời.", "Mở lời mời và chấp nhận.", "Gửi phiên bản hiện tại; chỉ bên nhận có thao tác chấp nhận.")
web("IT-12", "B2BNetworking", "features/b2bNetworking.test.tsx", "sends on Enter, keeps Shift+Enter and composition, and retains a failed draft",
    "Soạn và gửi chat", "Có cuộc trò chuyện gửi được; có lần API gửi lỗi.", "Thử Enter, Shift+Enter, bộ gõ và gửi lỗi.", "Gửi đúng thao tác; xuống dòng/IME không gửi nhầm; lỗi giữ bản nháp.")
web("IT-13", "B2BNetworking", "features/b2bNetworking.test.tsx", "shows the stored suggestions of an active need, marks new ones seen and refreshes on demand",
    "Xem gợi ý đối tác", "Bài B2B đang hoạt động và có gợi ý được lưu.", "Mở gợi ý và yêu cầu làm mới.", "Đọc đúng gợi ý của bài; cập nhật đã xem và làm mới theo thao tác.")
web("IT-14", "AI", "features/aiAssistant.test.tsx", "aborts the old request and ignores its late deltas and answer after switching associations",
    "Đổi hiệp hội khi AI đang trả lời", "Hai hiệp hội; câu trả lời cũ chưa hoàn tất.", "Gửi câu hỏi rồi đổi hiệp hội trước khi nhận xong.", "Hủy yêu cầu cũ và không đưa nội dung cũ sang hiệp hội mới.")
web("IT-15", "AI", "features/associationKnowledge.test.tsx", "deletes a document permanently only after confirmation and frees its place",
    "Xóa tài liệu AI có xác nhận", "AA có tài liệu đã tải lên trong API giả lập.", "Mở xóa, xác nhận và đợi kết quả API.", "Chỉ xóa sau xác nhận; cập nhật lại chỗ tải tài liệu khi thành công.")
web("IT-16", "Notification", "features/notificationInbox.test.tsx", "lists the inbox, marks one read and reloads, and marks all read",
    "Đọc thông báo", "Hộp thư có thông báo chưa đọc.", "Đọc một thông báo, tải lại rồi đánh dấu tất cả đã đọc.", "Danh sách và trạng thái đọc cập nhật theo API.")
for code, filename, selector, title, condition, procedure, expected in [
    ("IT-17", "features/auth/auth_bloc_test.dart", "restores a stored session on start, then signs out through the gateway", "Mobile khôi phục phiên và đăng xuất", "Session gateway giả lập có phiên Business.", "Khởi động AuthBloc rồi đăng xuất.", "Khôi phục đúng vai trò Business; gọi đăng xuất và kết thúc phiên."),
    ("IT-18", "features/networking/networking_test.dart", "mobile inbox opens conversations directly and fits a narrow screen", "Mobile mở hộp thư trên màn hình nhỏ", "Fixture Business có cuộc trò chuyện.", "Mở hộp thư và cuộc trò chuyện trong kích thước màn hình nhỏ.", "Mở đúng chat; không tràn bố cục theo phép kiểm tra widget."),
    ("IT-19", "features/membership/package_purchase_test.dart", "ambiguous purchase failure retries with the same idempotency key", "Mobile thử lại giao dịch không tạo trùng", "Lần mua đầu lỗi chưa rõ kết quả.", "Gửi lại thao tác mua gói.", "Giữ cùng mã chống trùng khi thử lại."),
    ("IT-20", "features/ai_assistant_test.dart", "assistant follows selected association and clears its previous draft", "Mobile đổi hiệp hội trong chat AI", "Có hiệp hội đang chọn và bản nháp câu hỏi.", "Đổi hiệp hội trong màn chat.", "Theo đúng hiệp hội mới và bỏ bản nháp cũ."),
]:
    case(code, "Mobile Business", "flutter", "test/" + filename, selector, "Flutter BLoC/widget + adapter",
         title, "N", condition, procedure, expected, level="Component integration", repo="mobile")
for code, cls, selector, title, condition, procedure, expected in [
    ("IT-21", "TradeCatalogTests", "ServerGeneratesDistinctCodesAndRejectsClientAssignedCodes", "API tự sinh mã đơn vị", "WebApplicationFactory B2B; SQLite bộ nhớ; IAM được kiểm soát.", "SA tạo hai đơn vị; gửi thêm lần yêu cầu tự gán mã.", "Mã do server sinh và khác nhau; từ chối mã tự gán."),
    ("IT-22", "ConnectionBlockPrivacyTests", "OnlyUnblockerCanInviteImmediatelyAndChatWaitsForNewAcceptance", "API bỏ chặn và kết nối lại đúng quyền", "Hai doanh nghiệp trong fixture API; có lịch sử chặn.", "Bên chặn bỏ chặn; hai bên thử mời lại; thử chat trước/sau chấp nhận.", "Chỉ bên bỏ chặn được mời ngay; chỉ chat sau khi kết nối mới được chấp nhận."),
]:
    case(code, "B2BNetworking", "dotnet", f"services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/{cls}.cs",
         selector, "B2B HTTP API", title, "N", condition, procedure, expected, level="API integration (SQLite, controlled IAM)")

# Chỉ chạy người dùng xác nhận/môi trường thật: không tự đánh Passed từ test giả lập.
for code, module, title, condition, procedure, expected in [
    ("ST-01", "End-to-end", "Luồng đăng ký đến mua gói trên hệ thống thật", "Tài khoản và dữ liệu test; Web AA/SA, mobile Business; PayOS dev/sandbox được xác nhận.", "Nộp hồ sơ, SA duyệt, xin gia nhập, AA duyệt, Business mua gói và thanh toán; mở lại ứng dụng.", "Quyền/trạng thái chỉ đổi sau bằng chứng BE hợp lệ; Web và mobile đọc cùng kết quả."),
    ("ST-02", "Tenant isolation", "Cô lập API và schema hai hiệp hội", "Hai hiệp hội test riêng, role DB không đặc quyền; fixture được phép.", "Thử truy cập chéo tenant qua route/query/body/Host; đối chiếu dữ liệu schema và RLS.", "Từ chối truy cập trái phép; không lộ hoặc sửa dữ liệu hiệp hội khác."),
    ("ST-03", "AI", "Đối chiếu câu trả lời từ model thật", "Tài liệu test có đáp án chuẩn; có câu hỏi thiếu thông tin và câu nối tiếp.", "Hỏi trên ứng dụng thật; lưu câu hỏi, đáp án nguồn, câu trả lời và thời gian; chấm từng câu.", "Đúng nguồn và điều kiện; thiếu thông tin phải nói rõ; không suy diễn dữ liệu cá nhân."),
    ("ST-04", "Performance", "Đo tải nghiệp vụ và AI riêng", "Gateway và fixture test đã xác nhận; k6; ghi rõ VU, dữ liệu và máy chạy.", "Chạy tests/load/business.js với cấu hình được duyệt; tách chỉ số AI và nghiệp vụ.", "Báo số mẫu, lỗi và P95; so nghiệp vụ với 500 ms; không kết luận từ dữ liệu thiếu."),
    ("ST-05", "Backup", "Khôi phục riêng schema hiệp hội", "Archive đã kiểm tra; DB tạm trống được người dùng cho phép.", "Dump schema hiệp hội và restore vào DB tạm theo runbook; đối chiếu số dòng.", "Khôi phục đủ dữ liệu và ràng buộc; không ghi đè DB ứng dụng."),
    ("ST-06", "Messaging infrastructure", "Broker ngừng và hoạt động lại", "Broker/DB test riêng; sự kiện thông báo có tenant và mã chống trùng.", "Ngừng broker test, phát sự kiện, bật lại rồi gửi lặp sự kiện.", "Outbox giữ để gửi lại; chỉ một thông báo đúng hiệp hội; không mất sự kiện."),
    ("ST-07", "Redis", "Cache dùng chung và hết hiệu lực đúng phạm vi", "Redis test riêng; hai tenant; bật cache theo cấu hình test.", "Đọc lặp cùng dữ liệu; thay đổi nguồn; đọc lại và thử từ hiệp hội khác.", "Có cache hit khi hợp lệ; dữ liệu đổi làm mất hiệu lực; không dùng chéo tenant."),
    ("ST-08", "Deployment", "Chuyển phiên bản và quay lui", "Traefik local, hai gateway khỏe; tải test đang chạy.", "Chuyển dần sang gateway mới rồi quay lui; lưu kết quả HTTP và số request mỗi bản.", "Chỉ chuyển khi health đạt; rollback hoạt động; báo tỷ lệ lỗi thực tế."),
]:
    case(code, module, "manual", "", "", "Ứng dụng và hạ tầng thật", title, "N", condition, procedure, expected, level="System / non-functional")

assert len(CASES) == 50
