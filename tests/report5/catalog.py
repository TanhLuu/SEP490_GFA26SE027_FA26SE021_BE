"""66 ca Report 5. Sinh từ bảng plans/report5-66-test-cases.md; sửa cả hai nơi khi đổi ca."""
CASES = []


def case(code, group, feature, title, condition, steps, expected, owner, tests=(), note=""):
    CASES.append(dict(id=code, group=group, feature=feature, title=title, condition=condition, steps=steps,
                      expected=expected, owner=owner, note=note,
                      tests=[dict(source=s, selector=m) for s, m in tests]))


# ── Tính năng ─────────────────────────────────────────────────────────────
case('TC-F020-01', 'Tính năng', 'F-020 / WF-01', 'Đăng ký doanh nghiệp và được SA duyệt',
     'Tài khoản B đã xác minh email, chưa có DN; tài khoản SA',
     '1. B tạo hồ sơ (MST hợp lệ, giấy tờ) 2. Nộp 3. SA yêu cầu bổ sung 4. B bổ sung, nộp lại 5. SA duyệt',
     '201 khi tạo; hồ sơ DRAFT, Company PENDING_VERIFICATION; sau duyệt hồ sơ APPROVED, Company ACTIVE; lịch sử đủ các bước; chưa tạo hội viên', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'RegistrationDecisionAtomicityAndCompanyProfilePrivacy')])
case('TC-F020-02', 'Tính năng', 'F-020', 'Từ chối dữ liệu đăng ký không hợp lệ',
     'Tài khoản B mới',
     '1. Gửi hồ sơ thiếu/sai trường, quá độ dài 2. Gửi MST đã tồn tại (có khoảng trắng hai đầu)',
     '400; không lưu Company; MST trùng bị từ chối', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'InvalidFieldsNeverPersistACompany'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'TaxIdentityCannotBeReusedWithOuterWhitespace')])
case('TC-F020-03', 'Tính năng', 'F-020', 'Chặn người khác sửa hồ sơ và tạo DN thứ hai',
     'Hồ sơ của tài khoản A; tài khoản B khác',
     '1. B sửa hồ sơ của A 2. A tạo thêm một DN 3. Chuyển hồ sơ sang APPROVED khi chưa sửa',
     '403 với B; A không tạo được DN thứ hai; chuyển trạng thái sai trả INVALID_REGISTRATION_TRANSITION', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'CorrectionDoesNotBypassOwnershipRequiredEvidenceReasonOrReview'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'AnAccountCannotCreateAnotherCompanyInAnyDossierState')])
case('TC-F026-01', 'Tính năng', 'F-026 / WF-01', 'Gửi đơn gia nhập và AA duyệt',
     'Company ACTIVE, hồ sơ đã được SA duyệt; hiệp hội có gói hội viên; tài khoản AA',
     '1. B tạo đơn gia nhập (dùng hồ sơ đã duyệt) 2. Nộp 3. AA duyệt',
     'Đơn không cần nộp lại hồ sơ; sau duyệt tạo Membership PENDING_FEE, chưa mua gói; duyệt trùng bị từ chối', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'SaApprovedDossierAllowsJoiningWithoutAnotherDossier'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'RequiredFeeEligibilityPolicyAndConcurrentDecisions')])
case('TC-F026-02', 'Tính năng', 'F-026', 'Không cho tạo đơn trùng',
     'DN đã có đơn đang mở hoặc đã là hội viên',
     '1. Tạo đơn thứ hai cùng hiệp hội 2. Tạo đơn ở hiệp hội khác',
     'Đơn trùng bị từ chối; hiệp hội khác vẫn tạo được', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'OpenJoinRequestPreventsAnotherDraftButAnotherAssociationIsIndependent'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'ExistingMembershipPreventsNewApplication')])
case('TC-F026-03', 'Tính năng', 'F-026', 'Chặn DN chưa duyệt và AA hiệp hội khác',
     'Company ACTIVE nhưng chưa có hồ sơ được SA duyệt; AA của tenant khác',
     '1. DN gửi đơn 2. AA tenant khác đọc/duyệt đơn',
     'DN chưa duyệt bị từ chối; AA tenant khác nhận 403/404; không có thay đổi dữ liệu', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'ActiveCompanyWithoutSaApprovedRegistrationCannotJoin'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'MembershipJoiningSaDossierAndTenantIsolation')])
case('TC-F029-01', 'Tính năng', 'F-029 / WF-01', 'Mua và gia hạn gói hội viên',
     'Membership PENDING_FEE; gói và ưu đãi đang mở',
     '1. B chọn gói 2. Gửi lại yêu cầu mua 3. Sau khi thanh toán, mua gia hạn',
     'Chỉ có 1 hóa đơn chờ, đúng giá ưu đãi; gia hạn có hóa đơn riêng, kỳ mới bắt đầu sau kỳ hiện tại', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'PurchaseIsIdempotentAndOnePendingInvoiceUsesOfferPrice'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'RenewalHasSeparateInvoiceAndStartsAfterExistingTerm')])
case('TC-F029-02', 'Tính năng', 'F-029', 'Từ chối ưu đãi và số tiền không hợp lệ',
     'Ưu đãi đã tắt hoặc thuộc hiệp hội khác; gói có số tiền PayOS không hỗ trợ',
     '1. Mua với ưu đãi đó 2. Mua gói có số tiền không hỗ trợ',
     'Bị từ chối; không lưu giao dịch mua đang chờ', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'DisabledOrForeignOfferCannotBePurchased'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'UnsupportedPayOsAmountDoesNotPersistAPendingPurchase')])
case('TC-F029-03', 'Tính năng', 'F-029', 'Không kích hoạt khi chưa trả hoặc sai hóa đơn',
     'Giao dịch mua đang chờ; hóa đơn khác/chưa PAID; AA tenant khác',
     '1. Gửi sự kiện hóa đơn chưa PAID hoặc hóa đơn lạ 2. AA tenant khác hủy giao dịch mua',
     'Membership không kích hoạt; AA chỉ hủy được giao dịch của hội viên mình', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'NonPaidOrWrongInvoiceCannotActivate'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'AssociationCancelsOnlyItsOwnMembersPendingPurchase')])
case('TC-F034-01', 'Tính năng', 'F-034 / WF-02', 'Tạo, sửa và ẩn sản phẩm/dịch vụ',
     'B là hội viên ACTIVE; có đơn vị đo',
     '1. Tạo mục (giá, đơn vị) 2. Sửa 3. Ẩn',
     'Nội dung được chuẩn hóa, giá hợp lệ; mục ẩn vẫn thuộc chủ cũ', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/CompanyCatalogTests.cs', 'Catalog_normalizes_content_checks_money_and_preserves_owner_when_hidden')])
case('TC-F034-02', 'Tính năng', 'F-034', 'Kiểm tra đơn vị đo và cập nhật đồng thời',
     'Đơn vị đo không tồn tại/đã tắt; hai lần sửa cùng phiên bản',
     '1. Lưu mục với đơn vị sai 2. Hai yêu cầu sửa đồng thời',
     'Đơn vị sai bị từ chối; bản cũ không ghi đè (409)', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/CompanyCatalogTests.cs', 'Store_checks_unit_references_and_concurrent_updates_without_losing_changes'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/CompanyCatalogTests.cs', 'Ownership_cannot_be_overridden_and_stale_updates_do_not_save')])
case('TC-F034-03', 'Tính năng', 'F-034', 'Chặn DN khác và hiệp hội khác',
     'Hai DN, hai hiệp hội',
     '1. DN khác sửa mục 2. Người ngoài hiệp hội xem mục ẩn',
     '403/404; mục ẩn không lộ ra', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/CompanyCatalogTests.cs', 'Catalog_http_ownership_hidden_visibility_and_tenant_membership_are_enforced')])
case('TC-F035-01', 'Tính năng', 'F-035 / WF-02', 'Vòng đời bài BUY/SELL',
     'B hội viên ACTIVE',
     '1. Tạo nháp 2. Công bố 3. Tạm ẩn 4. Đóng',
     'DRAFT→ACTIVE→PAUSED→CLOSED; giữ mốc công bố đầu; không chọn hạn thì hết hạn sau 30 ngày', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/BusinessNeedTests.cs', 'LifecyclePreservesFirstPublicationAndChecksVersion'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/BusinessPostExpiryTests.cs', 'DefaultStartsAtPublicationAndEditingOrResumingDoesNotExtendIt')])
case('TC-F035-02', 'Tính năng', 'F-035', 'Từ chối phạm vi rỗng và trường đã bỏ',
     'B hội viên ACTIVE',
     '1. Gửi bài không chọn hiệp hội 2. Gửi trường hiển thị cũ',
     '400; không lưu bài', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/BusinessNeedTests.cs', 'EmptyScopesAndRetiredVisibilityFieldsAreRejected'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/TradeCatalogTests.cs', 'MinimalPostAcceptsOptionalPriceAndDeliveryButRejectsRetiredInput')])
case('TC-F035-03', 'Tính năng', 'F-035', 'Chỉ chủ DN được thao tác bài',
     'Bài của DN A; tài khoản AA, DN B',
     '1. DN B sửa/công bố bài 2. AA thao tác thay DN',
     '403; bài không đổi', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/BusinessPostTests.cs', 'OnlyTheBusinessOwnerMayPublishAndChangeItsPost'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/BusinessPostP2PTests.cs', 'AdministratorsCannotActAsTheCompanyOwnerEvenWithFormerPermissions')])
case('TC-F040-01', 'Tính năng', 'F-040 / WF-02', 'Gửi và chấp nhận lời mời kết nối',
     'Hai DN cùng hiệp hội',
     '1. DN A gửi lời mời 2. DN B chấp nhận',
     'Connection PENDING→CONNECTED; hai bên thấy kết nối', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/NetworkingTests.cs', 'Introduction_AndConnection_FullFlow')])
case('TC-F040-02', 'Tính năng', 'F-040', 'Không trùng cặp kết nối; rút và gửi lại',
     'Đã có lời mời đang chờ',
     '1. Gửi lời mời trùng (đồng thời) 2. Người gửi rút rồi gửi lại',
     'Chỉ 1 kết nối/cặp; chỉ người gửi được rút', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/PostgreSql/PostgresPersistenceTests.cs', 'Postgres_ConnectionUniqueness_IsSafe'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/AssociationNetworkingLifecycleTests.cs', 'OnlyRequesterCanWithdrawAndResendingPreservesIdentityAndWaits')])
case('TC-F040-03', 'Tính năng', 'F-040', 'Chặn/bỏ chặn giữ riêng tư',
     'Kết nối CONNECTED',
     '1. A chặn B 2. B thử thao tác để dò 3. B bỏ chặn',
     'B không biết bị chặn; chỉ A được bỏ chặn', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/ConnectionBlockPrivacyTests.cs', 'OtherPartyCannotProbeBlockViaMutationsAndUnblockDoesNotRevealPrivateTimeline'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/AssociationNetworkingLifecycleTests.cs', 'OnlyBlockerCanUnblockAndPendingInvitationIsClosed')])
case('TC-F049-01', 'Tính năng', 'F-049 / WF-03', 'Vòng đời sự kiện',
     'Tài khoản AA',
     '1. Tạo nháp 2. Công bố 3. Mở đăng ký 4. Đóng 5. Hoàn tất',
     'DRAFT→PUBLISHED→OPEN→CLOSED→COMPLETED; COMPLETED/CANCELLED là trạng thái cuối', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/EventTests.cs', 'LifecycleIsExplicitAndCompletedOrCancelledAreTerminal')])
case('TC-F049-02', 'Tính năng', 'F-049', 'Từ chối cấu hình sự kiện sai',
     'Sự kiện nháp',
     '1. Công bố sự kiện có thời gian đã qua 2. Công bố khi thiếu địa điểm 3. Mô tả > 10.000 ký tự',
     'EVENT_TIME_INVALID, EVENT_LOCATION_REQUIRED; vẫn DRAFT', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/InputHardeningTests.cs', 'InvalidPublicationNeverChangesState'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/InputHardeningTests.cs', 'OversizedTextAndDuplicateChoicesAreRejected')])
case('TC-F049-03', 'Tính năng', 'F-049', 'Giới hạn số sự kiện theo gói',
     'Hiệp hội có hạn mức sự kiện/tháng',
     '1. Tạo sự kiện đến hết hạn mức 2. Tạo thêm 3. Kiểm tra hiệp hội khác, tháng sau',
     'Bị từ chối khi vượt; hạn mức tách theo hiệp hội, reset tháng mới', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/EventQuotaTests.cs', 'DraftAndCancelledEventsConsumeMonthlyQuota_IsolatedByTenant_AndNextMonthResets')])
case('TC-F050-01', 'Tính năng', 'F-050 / WF-03', 'Đăng ký sự kiện có phí',
     'Sự kiện OPEN, có phí, có sức chứa',
     '1. B đăng ký 2. Nhiều B đăng ký chỗ cuối cùng lúc',
     'PENDING_PAYMENT giữ 1 chỗ, phát hành 1 hóa đơn; không vượt sức chứa', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs', 'PaidPendingPaymentHoldsOneSeatAndCreatesOneOutbox'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/ImmediateEventFeeInvoiceTests.cs', 'PaidRegistrationReturnsInvoiceImmediatelyAfterAdmissionCommits')])
case('TC-F050-02', 'Tính năng', 'F-050', 'Hạn đăng ký và đăng ký trùng',
     'Sự kiện OPEN',
     '1. Đăng ký đúng thời điểm hết hạn 2. Một tài khoản đăng ký hai lần',
     'Đúng mốc hạn bị từ chối; lần hai trả 409, không lộ chi tiết', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VotingAndEventLifecycleTests.cs', 'RegistrationDeadlineIsExclusive_AndClosingDoesNotCompleteEvent'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs', 'DuplicateAccountRegistrationReturnsSanitizedConflict')])
case('TC-F050-03', 'Tính năng', 'F-050', 'Sự kiện chỉ hội viên; hủy và đôn chỗ',
     'Sự kiện chỉ dành cho hội viên; danh sách chờ',
     '1. Người không phải hội viên đăng ký 2. Người đã xác nhận hủy',
     'Người ngoài bị từ chối; người chờ đầu tiên được đôn đúng 1 lần', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/EventFlowTests.cs', 'MembersOnlyRequiresAuthoritativeMembershipAndUnsupportedVisibilityIsRejected'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs', 'ConcurrentCancellationPromotesWaitlistOnce_AndReregistrationPreservesHistory')])
case('TC-F051-01', 'Tính năng', 'F-051 / WF-03', 'Điểm danh bằng QR',
     'Đăng ký CONFIRMED; đang trong khung giờ sự kiện',
     '1. B quét mã QR tại chỗ 2. Quét lại (kể cả đồng thời)',
     'Ghi 1 lượt điểm danh; quét lại trả cùng biên nhận', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCheckInTests.cs', 'ScanRecordsOnlyTheCallersRegistrationAndRepeatedScanIsIdempotent'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs', 'ConcurrentQrCreatesOneAttendanceAndStableDuplicateReceipt')])
case('TC-F051-02', 'Tính năng', 'F-051', 'Từ chối mã sai, giả hoặc ngoài giờ',
     'Mã QR sai định dạng, sửa chữ ký, của sự kiện khác; ngoài giờ',
     '1. Quét từng loại mã',
     '400/từ chối; không ghi điểm danh', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCodeTests.cs', 'MalformedCodeIsABadRequest'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCodeTests.cs', 'ForeignEventTenantKeyOrTamperedSignatureIsRejected'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCheckInTests.cs', 'CurrentCodeDoesNotBypassTheEventTimeWindow')])
case('TC-F051-03', 'Tính năng', 'F-051', 'Chỉ đăng ký hợp lệ được điểm danh',
     'Đăng ký PENDING_PAYMENT; DN bị đình chỉ',
     '1. Quét với từng trường hợp',
     'Bị từ chối', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCheckInTests.cs', 'OnlyConfirmedRegistrationsCanCheckIn'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VenueCheckInTests.cs', 'SuspendedCompanyOrInactiveMemberCannotCheckIn')])
case('TC-F047-01', 'Tính năng', 'F-047 / WF-04', 'Tham gia khảo sát ẩn danh',
     'Khảo sát đang mở; DN hội viên',
     '1. DN gửi câu trả lời 2. Gửi lại',
     'Ghi nhận 1 lượt/DN; câu trả lời không gắn với DN', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/SurveyFlowTests.cs', 'AnonymousResponsesDeduplicatePerCompanyWithoutLinkingAnswers')])
case('TC-F047-02', 'Tính năng', 'F-047', 'Kiểm tra câu trả lời',
     'Câu hỏi thang điểm',
     '1. Gửi điểm ngoài thang 2. Gửi câu trả lời sai',
     'Bị từ chối; không tính là đã tham gia', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/SurveyHardeningTests.cs', 'Rating_rejects_values_outside_integer_scale'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/SurveyHardeningTests.cs', 'Invalid_answers_do_not_consume_participation')])
case('TC-F047-03', 'Tính năng', 'F-047', 'Chặn người ngoài đối tượng',
     'DN không còn là hội viên; đối tượng thuộc hiệp hội khác',
     '1. DN trả lời 2. AA chọn đối tượng lạ',
     'Bị từ chối', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/SurveyHardeningTests.cs', 'Previous_participation_does_not_bypass_current_membership_checks'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/AuthoritativeLookupTests.cs', 'Survey_RejectsForeignUnknownAndUnavailableTargets')])
case('TC-F048-01', 'Tính năng', 'F-048 / WF-04', 'Mở phiên biểu quyết và bỏ phiếu',
     'Tài khoản AA; DN hội viên',
     '1. Tạo phiên 2. Mở (chốt danh sách cử tri) 3. DN bỏ phiếu',
     'Danh sách chốt 1 lần, không đổi theo dữ liệu sau; phiếu được nhận', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs', 'SnapshotSurvivesUpstreamChangesAndMappingFailsClosedWithoutReevaluation')])
case('TC-F048-02', 'Tính năng', 'F-048', 'Kiểm tra cấu hình và điều kiện công nhận',
     'Phiên có lựa chọn trùng; phiên không có ai bỏ phiếu',
     '1. Tạo phiên với lựa chọn trùng 2. Sửa cấu hình sau khi mở 3. Đóng phiên 0 phiếu',
     'VOTING_OPTIONS_DUPLICATE; cấu hình bị khóa; kết quả không được công nhận', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/InputHardeningTests.cs', 'OversizedTextAndDuplicateChoicesAreRejected'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/VotingAndEventLifecycleTests.cs', 'EmptySnapshotAndZeroVotesAreNeverRecognized_AndOpenedConfigurationIsFrozen')])
case('TC-F048-03', 'Tính năng', 'F-048', 'Một phiếu mỗi hội viên; chặn tenant sai',
     'Một hội viên; tenant khác',
     '1. Gửi 2 phiếu đồng thời 2. Bỏ phiếu khi tính năng tắt/tenant sai',
     'Chỉ 1 phiếu được ghi; tenant sai bị từ chối', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/PostgresVerificationTests.cs', 'SameMembershipConcurrentVotesCommitOneBallotAndFailureRollsBackParticipation'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/AuthoritativeLookupTests.cs', 'Voting_RejectsDisabledWrongTenantAndUnavailablePlatform')])
case('TC-F018-01', 'Tính năng', 'F-018 / WF-04', 'Gửi yêu cầu hỗ trợ theo 3 luồng',
     'Tài khoản B, AA, SA',
     '1. B gửi tới AA và tới SA, AA gửi tới SA, có kèm ảnh 2. B trả lời',
     'Yêu cầu tạo đúng người nhận; ảnh riêng tư', 'Member 4',
     tests=[('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SupportImageCreationTests.cs', 'Creation_attaches_images_to_initial_message_for_all_three_channels_and_keeps_them_private'),
            ('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/CompanySupportTests.cs', 'Owner_creates_and_replies_as_the_business_without_any_association_scope')])
case('TC-F018-02', 'Tính năng', 'F-018', 'Từ chối ảnh và người nhận không hợp lệ',
     'Ảnh sai định dạng; hiệp hội không liên quan đến DN',
     '1. Gửi yêu cầu với ảnh lỗi 2. Gửi tới hiệp hội không có quan hệ',
     'Không tạo yêu cầu, không để lại tệp mồ côi; người nhận lạ bị từ chối', 'Member 4',
     tests=[('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SupportImageCreationTests.cs', 'Invalid_images_are_rejected_without_creating_requests_or_orphan_attachments'),
            ('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/CompanySupportTests.cs', 'Recipient_must_be_returned_by_the_server_relation_lookup')])
case('TC-F018-03', 'Tính năng', 'F-018', 'Chỉ chủ DN và đúng người nhận thấy hội thoại',
     'Người không phải chủ DN; AA hiệp hội khác',
     '1. Người lạ dùng kênh của DN 2. Vai trò khác đọc hội thoại',
     '403; hội thoại riêng của từng luồng', 'Member 4',
     tests=[('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/CompanySupportTests.cs', 'Only_the_confirmed_owner_of_that_company_may_use_the_channel'),
            ('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SupportRoutingApiTests.cs', 'Three_roles_use_recipient_only_and_private_conversations_remain_isolated')])
case('TC-F053-01', 'Tính năng', 'F-053 / WF-05', 'AA cấu hình tài khoản PayOS của hiệp hội',
     'Tài khoản AA; bộ khóa PayOS test',
     '1. Lưu merchant 2. Đổi merchant',
     'Dùng merchant riêng; đổi thì tạo cấu hình mới, giữ cấu hình cũ; webhook đăng ký sau khi lưu', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/MerchantConfigurationTests.cs', 'AssociationPayOs_UsesOwnMerchant_ChangesCreateInactiveConfigAndPreserveOldConfig'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/MerchantConfigurationTests.cs', 'SavedMerchants_RegisterTheWebhookAfterCommit_AndResaveRetriesAfterFailure')])
case('TC-F053-02', 'Tính năng', 'F-053', 'Thiếu khóa, merchant sai, phiên bản cũ',
     'Bộ khóa thiếu; phiên bản cũ',
     '1. Lưu với từng trường hợp',
     '400/409; không lưu', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/MerchantConfigurationTests.cs', 'NewMerchant_RequiresAllKeys_RejectsInvalidMerchantAndStaleVersion')])
case('TC-F053-03', 'Tính năng', 'F-053', 'Chặn tenant khác và dùng nhầm khóa nền tảng',
     'AA tenant khác; hiệp hội chưa chọn merchant',
     '1. AA khác đọc cấu hình 2. Thanh toán hóa đơn hiệp hội chưa có merchant',
     'Từ chối trước khi đọc khóa; không dùng khóa nền tảng', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/MerchantConfigurationTests.cs', 'ForeignTenant_DeniedBeforeReadingCredentials'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayOsLaunchTests.cs', 'TenantWithoutSelectedMerchantDoesNotUsePlatformCredentials')])
case('TC-F054-01', 'Tính năng', 'F-054 / WF-05', 'Tra cứu hóa đơn và lịch sử thu',
     'DN có hóa đơn đã trả và chưa trả',
     '1. DN xem lịch sử hóa đơn 2. AA xem màn hình hóa đơn',
     'Đủ hóa đơn chưa trả; tổng tiền tách riêng; giữ mọi lượt thanh toán', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayerInvoiceHistoryTests.cs', 'CompanyHistoryForcesVerifiedPayerAndDoesNotRequireCurrentMembership'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/FinanceWorkspaceTests.cs', 'InvoiceWorkspaceIncludesUnpaidRowsKeepsTotalsSeparateAndPreservesEveryPaymentRecord')])
case('TC-F054-02', 'Tính năng', 'F-054', 'Kiểm tra đầu vào và quá hạn',
     'Định danh DN sai; hóa đơn quá hạn',
     '1. Tra cứu với định danh sai 2. Đọc hóa đơn quá hạn',
     'Từ chối trước khi đọc kho; quá hạn không sinh trạng thái nợ', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayerInvoiceHistoryTests.cs', 'InvalidBusinessIdentityDoesNotReachStore'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/InvoiceRulesTests.cs', 'PastDueTimestamp_DoesNotCreateDebtStatusOrAllowManualSettlement')])
case('TC-F054-03', 'Tính năng', 'F-054', 'Chặn xem hóa đơn và biên nhận của người khác',
     'DN khác; người dùng không có quyền',
     '1. Yêu cầu hóa đơn của DN khác 2. Đọc lượt thanh toán và biên nhận',
     '403; không đọc dữ liệu', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayerInvoiceHistoryTests.cs', 'CompanyCannotRequestAnotherPayerOrTenantPayer'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PaymentAttemptsTests.cs', 'InvoiceReadersSeeEveryAttempt_OthersAreRefusedBeforeAnyRead'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I8_ReceiptReadAndUserBoundary')])
case('TC-F055-01', 'Tính năng', 'F-055 / WF-05', 'Thanh toán PayOS thành công',
     'Hóa đơn ISSUED; merchant đang hoạt động',
     '1. Mở checkout 2. Nhận webhook có chữ ký đúng',
     'Tạo đúng 1 checkout; hóa đơn PAID, ghi 1 giao dịch; webhook lặp lại không ghi thêm', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I5_PaymentLaunchAndQuery'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I6_VerifiedFullSettlement')])
case('TC-F055-02', 'Tính năng', 'F-055', 'Checkout lặp lại và hết hạn',
     'Hóa đơn đang có checkout mở',
     '1. Yêu cầu checkout lần nữa 2. Để hóa đơn hết hạn',
     'Dùng lại checkout cũ; checkout hết hạn cùng hóa đơn', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayOsLaunchTests.cs', 'DifferentRequestForSameInvoiceReusesOpenCheckoutAndItsIdentity'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayOsLaunchTests.cs', 'EveryCheckoutExpiresWithItsInvoiceAndReturnsToTheRequestedPage')])
case('TC-F055-03', 'Tính năng', 'F-055', 'Chặn thanh toán không hợp lệ',
     'DN bị đình chỉ; hóa đơn của tenant khác hoặc đã đóng',
     '1. Mở checkout với từng trường hợp',
     'Bị từ chối, không gọi PayOS', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayOsLaunchTests.cs', 'SuspendedCompanyCannotStartAPaymentButAnEarlierRequestIsStillReturned'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I5_PaymentLaunchAndQuery')])

# ── E2E ───────────────────────────────────────────────────────────────────
case('TC-WF01-E2E', 'E2E', 'WF-01', 'Từ đăng ký DN đến trở thành hội viên',
     'Toàn bộ service local; tài khoản B mới, SA, AA; hiệp hội có gói',
     '1. B đăng ký DN 2. SA duyệt 3. B gửi đơn gia nhập 4. AA duyệt 5. B mua gói, thanh toán',
     'Company ACTIVE; Membership PENDING_FEE → ACTIVE; B nhận thông báo', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'RegistrationDecisionAtomicityAndCompanyProfilePrivacy'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'MembershipJoiningSaDossierAndTenantIsolation'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'PaidInboxAtomicityCorrelationIdempotencyAndRecovery')],
     note='Manual (web local). Tự động từng phần: RiskWorkflowTests.RegistrationDecisionAtomicityAndCompanyProfilePrivacy, RiskWorkflowTests.MembershipJoiningSaDossierAndTenantIsolation, RiskWorkflowTests.PaidInboxAtomicityCorrelationIdempotencyAndRecovery')
case('TC-WF02-E2E', 'E2E', 'WF-02', 'Đăng bài, ghép đối tác, kết nối, nhắn tin',
     'Hai DN hội viên cùng hiệp hội; AI service chạy',
     '1. DN A đăng bài BUY 2. Xem gợi ý đối tác 3. Gửi kết nối, DN B chấp nhận 4. Nhắn tin 5. Xem danh mục SP của B',
     'Bài ACTIVE; có gợi ý; Connection CONNECTED; tin nhắn đến realtime; xem được danh mục', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/MatchingTests.cs', 'AiMatchingBoundary_AuthorizationPrivacyRevalidationAndFailClosed'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/NetworkingTests.cs', 'Introduction_AndConnection_FullFlow'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests/MessagingTests.cs', 'Messaging_FullFlow_PrivateChatReplyReceiptUnreadAndRealtime')],
     note='Manual (web/mobile local). Tự động từng phần: MatchingTests.AiMatchingBoundary_AuthorizationPrivacyRevalidationAndFailClosed, NetworkingTests.Introduction_AndConnection_FullFlow, MessagingTests.Messaging_FullFlow_PrivateChatReplyReceiptUnreadAndRealtime')
case('TC-WF03-E2E', 'E2E', 'WF-03', 'Tổ chức sự kiện đến điểm danh',
     'AA, DN hội viên',
     '1. AA tạo, công bố, mở đăng ký 2. DN đăng ký (có phí thì thanh toán) 3. DN quét QR tại sự kiện',
     'Đăng ký CONFIRMED; có 1 lượt điểm danh', 'Member 3',
     note='Manual (web + mobile local)')
case('TC-WF04-E2E', 'E2E', 'WF-04', 'Biểu quyết kín từ mở đến công bố',
     'AA, ít nhất 2 DN hội viên',
     '1. AA mở phiên (chốt cử tri) 2. DN bỏ phiếu 3. AA đóng phiên 4. Công bố kết quả',
     'OPEN→CLOSED; công bố ghi PublishedAt; không xem được ai bỏ phiếu gì', 'Member 4',
     note='Manual (web local)')
case('TC-WF05-E2E', 'E2E', 'WF-05', 'Hóa đơn đến biên nhận',
     'Merchant PayOS test; URL webhook HTTPS công khai (PayOS không gọi được localhost)',
     '1. Tạo hóa đơn 2. Mở checkout PayOS 3. Thanh toán thử 4. Nhận webhook',
     'Hóa đơn PAID; sinh 1 biên nhận', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I5_PaymentLaunchAndQuery'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I6_VerifiedFullSettlement'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I8_ReceiptReadAndUserBoundary')],
     note='Manual (cần URL webhook công khai). Tự động với webhook giả lập có chữ ký: RiskWorkflows.I5_PaymentLaunchAndQuery, RiskWorkflows.I6_VerifiedFullSettlement, RiskWorkflows.I8_ReceiptReadAndUserBoundary')

# ── Chuyển trạng thái ─────────────────────────────────────────────────────
case('TC-ST-01', 'Chuyển trạng thái', 'F-020', 'Company PENDING_VERIFICATION → ACTIVE',
     'Hồ sơ đã nộp',
     '1. SA duyệt hồ sơ 2. Hai SA duyệt cùng lúc',
     'Company ACTIVE; chỉ 1 lần duyệt được ghi; lỗi giữa chừng thì hoàn tác toàn bộ', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'RegistrationDecisionAtomicityAndCompanyProfilePrivacy')])
case('TC-ST-02', 'Chuyển trạng thái', 'F-020', 'Hồ sơ bị từ chối, Company không được kích hoạt',
     'Hồ sơ REJECTED / NEED_MORE_INFO',
     '1. Nộp lại không sửa 2. Chuyển thẳng sang APPROVED',
     'REGISTRATION_SUPPLEMENT_REQUIRED; INVALID_REGISTRATION_TRANSITION; Company vẫn PENDING_VERIFICATION', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'ReturnedApplication_RequiresActualCorrection_ThenResubmitsSameCompany'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/RegistrationResubmissionTests.cs', 'RequestSupplement_PersistsVisibleReasonReviewerAndTime_WithoutActivatingCompany')])
case('TC-ST-03', 'Chuyển trạng thái', 'F-029, F-055', 'Membership PENDING_FEE → ACTIVE khi hóa đơn PAID',
     'Membership PENDING_FEE có hóa đơn',
     '1. Gửi sự kiện PAID 2. Gửi lặp lại; gửi sai tương quan',
     'ACTIVE đúng 1 lần; sự kiện sai/không PAID không kích hoạt', 'Member 5',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'PaidInboxAtomicityCorrelationIdempotencyAndRecovery'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipPackageTests.cs', 'ReconciliationActivatesPaidPurchaseWithoutBrokerAndLateDeliveryDoesNotExtendItAgain')])
case('TC-ST-04', 'Chuyển trạng thái', 'F-029', 'Membership EXPIRED → gia hạn',
     'Membership EXPIRED',
     '1. AA khôi phục trực tiếp 2. B mua gói gia hạn',
     'Không khôi phục được nếu chưa trả tiền; chỉ mở để mua lại', 'Member 1',
     tests=[('services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/MembershipLifecycleTests.cs', 'ExpiredPaidTermCanOnlyBeUnfrozenForRepurchase'),
            ('services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests/RiskWorkflowTests.cs', 'DirectMembershipLifecycleAndFinancialBoundary')])
case('TC-ST-05', 'Chuyển trạng thái', 'F-035', 'BusinessNeed DRAFT → ACTIVE',
     'Bài nháp',
     '1. Công bố 2. Công bố với phiên bản cũ',
     'ACTIVE, ghi mốc công bố đầu; phiên bản cũ bị 409', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/BusinessNeedTests.cs', 'LifecyclePreservesFirstPublicationAndChecksVersion')])
case('TC-ST-06', 'Chuyển trạng thái', 'F-035', 'BusinessNeed ACTIVE → PAUSED/CLOSED; không gia hạn sau khi hết hạn',
     'Bài ACTIVE',
     '1. Tạm ẩn, đóng 2. Để quá hạn hiển thị rồi gia hạn',
     'Đóng giữ phạm vi và lịch sử; quá hạn thì ẩn ngay, không gia hạn được', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/BusinessPostExpiryTests.cs', 'EndBoundaryClosesDisplayBeforeWorkerAndCannotBeExtendedAfterwards'),
            ('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/AssociationNetworkingLifecycleTests.cs', 'ClosingPostRetainsScopesAndHistoricalFirstPublication')])
case('TC-ST-07', 'Chuyển trạng thái', 'F-040', 'Connection PENDING → CONNECTED',
     'Lời mời PENDING',
     '1. Người nhận chấp nhận 2. Người gửi tự chấp nhận',
     'CONNECTED; người gửi không tự chấp nhận được', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/NetworkingTests.cs', 'Connection_Pair_Lifecycle_And_ContextPolicies_AreEnforced')])
case('TC-ST-08', 'Chuyển trạng thái', 'F-040, F-041', 'Connection BLOCKED không gửi được tin',
     'Kết nối ở PENDING/CLOSED/BLOCKED/DECLINED',
     '1. Gửi tin nhắn',
     'Bị chặn (409); chỉ CONNECTED gửi được', 'Member 2',
     tests=[('services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests/MessagingTests.cs', 'Messaging_Privacy_And_ReceiptPolicies_AreEnforced')])
case('TC-ST-09', 'Chuyển trạng thái', 'F-018', 'SupportRequest OPEN → IN_PROGRESS',
     'Yêu cầu OPEN',
     '1. Người gửi trả lời 2. Người nhận trả lời lần đầu',
     'Người gửi trả lời: vẫn OPEN; người nhận trả lời: IN_PROGRESS', 'Member 4',
     tests=[('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SupportWorkflowDomainTests.cs', 'First_receiver_reply_starts_work_but_requester_reply_does_not')])
case('TC-ST-10', 'Chuyển trạng thái', 'F-018', 'SupportRequest OPEN → RESOLVED bị chặn',
     'Yêu cầu OPEN',
     '1. Giải quyết khi chưa xử lý / không có kết quả',
     'Bị từ chối; vẫn OPEN', 'Member 4',
     tests=[('services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/SupportWorkflowDomainTests.cs', 'Resolution_requires_work_and_a_result')])
case('TC-ST-11', 'Chuyển trạng thái', 'F-055', 'Invoice ISSUED → PAID qua webhook',
     'Hóa đơn ISSUED có checkout',
     '1. Webhook có chữ ký đúng 2. Webhook lặp lại, đồng thời',
     'PAID; đúng 1 giao dịch và 1 lần phân bổ', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I6_VerifiedFullSettlement'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I7_PaymentRacesReplayRollback')])
case('TC-ST-12', 'Chuyển trạng thái', 'F-048', 'VotingSession DRAFT → OPEN chốt cử tri; công bố khi CLOSED',
     'Phiên DRAFT',
     '1. Mở phiên 2. Đổi dữ liệu hội viên 3. Đóng và công bố',
     'Danh sách cử tri chốt lúc mở; công bố chỉ khi CLOSED, ghi PublishedAt', 'Member 4',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs', 'SnapshotSurvivesUpstreamChangesAndMappingFailsClosedWithoutReevaluation')],
     note='Tự động phần chốt cử tri: VotingFlowTests.SnapshotSurvivesUpstreamChangesAndMappingFailsClosedWithoutReevaluation. Phần công bố: Manual (chưa có test tự động)')

# ── Phi chức năng ─────────────────────────────────────────────────────────
case('TC-NFR-01', 'Phi chức năng', 'NFR', 'p95 API B2B ≤ 500 ms',
     'Gateway local; 27 DN, 20 bài BUY/SELL; k6 2.3.0 (Docker)',
     '1. Chạy `tests/load/business.js` 1 VU và 5 VU, mỗi lượt 2 phút',
     'p95 ≤ 500 ms', 'Member 3',
     note='Đã đo 22/10 (tests/load/RESULTS-2026-10-22.json): B2B p95 374,5 ms (1 VU) và 367,68 ms (5 VU). Chưa đo thanh toán, AI, HTTPS')
case('TC-NFR-02', 'Phi chức năng', 'NFR', 'Cô lập dữ liệu giữa các hiệp hội',
     'Hai hiệp hội chế độ Isolated (schema riêng)',
     '1. Đọc dữ liệu hiệp hội A bằng ngữ cảnh hiệp hội B 2. Truy vấn thiếu bộ lọc tenant',
     'Không trả dòng của hiệp hội khác; row security vẫn chặn', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/TenantSchemaPostgresTests.cs', 'Isolated_storage_never_returns_another_associations_rows'),
            ('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/TenantSchemaPostgresTests.cs', 'Row_security_confines_association_requests_even_without_a_tenant_filter')])
case('TC-NFR-03', 'Phi chức năng', 'NFR / F-048', 'Phiếu bầu không lưu định danh cử tri',
     'Phiên OPEN, đã có phiếu',
     '1. Kiểm tra cấu trúc bảng Ballot và dữ liệu đã ghi',
     'Ballot chỉ có phiên, lựa chọn, thời điểm; không có AccountId/MembershipId; lượt tham gia tách bảng riêng', 'Member 3',
     tests=[('services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs', 'BallotSchemaAndResponsesPreservePrivacyAndParticipationUniqueConstraints')])
case('TC-NFR-04', 'Phi chức năng', 'NFR / F-055', 'Chặn webhook PayOS giả mạo',
     'Hóa đơn ISSUED',
     '1. Gửi webhook sai chữ ký, sai định dạng, đơn lạ, lệch số tiền',
     'Không thay đổi tiền hay trạng thái hóa đơn', 'Member 5',
     tests=[('services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests/RiskWorkflows.cs', 'I6_VerifiedFullSettlement'),
            ('services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests/PayOsProtocolTests.cs', 'WebhookDataIsSortedByKeyAndNullsAreEmpty')])

assert len(CASES) == 66
