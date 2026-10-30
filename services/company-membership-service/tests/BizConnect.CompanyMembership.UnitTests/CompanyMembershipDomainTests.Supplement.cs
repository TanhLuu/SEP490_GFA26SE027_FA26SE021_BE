using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

// Bổ sung Report 5: các Function chưa có ca unit (FN-024-02, FN-025-02, FN-028-02, FN-030-02, FN-031-04).
public partial class CompanyMembershipDomainTests
{
    // ---------- Nâng độ phủ nhánh ≥80%: FN-020, FN-023, FN-029-01 ----------

    [Fact(DisplayName = "FN-020-02-TC09: Các bước nộp, tiếp nhận và nộp lại hồ sơ đăng ký")]
    public void FN020_02_TC09_Registration_Transition_SubmitPathMatrix()
    {
        Assert.True(Rules.Transition(BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW));
        Assert.True(Rules.Transition(BusinessRegistrationStatus.REJECTED, BusinessRegistrationStatus.SUBMITTED));
        Assert.False(Rules.Transition(BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.SUBMITTED));
        Assert.False(Rules.Transition(BusinessRegistrationStatus.APPROVED, BusinessRegistrationStatus.SUBMITTED));
        Assert.False(Rules.Transition(BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.APPROVED));
    }

    [Fact(DisplayName = "FN-020-03-TC05: SA yêu cầu bổ sung, duyệt và không tạo quyết định từ chối mới")]
    public void FN020_03_TC05_Registration_Transition_ReviewDecisions()
    {
        Assert.True(Rules.Transition(BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO));
        Assert.True(Rules.Transition(BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.APPROVED));
        Assert.False(Rules.Transition(BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.REJECTED));
        Assert.False(Rules.Transition(BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.APPROVED));
    }

    [Fact(DisplayName = "FN-020-01-TC08: Trạng thái hồ sơ được phép sửa")]
    public void FN020_01_TC08_Registration_Editable_ByStatus()
    {
        Assert.True(Rules.Editable(BusinessRegistrationStatus.DRAFT));
        Assert.True(Rules.Editable(BusinessRegistrationStatus.NEED_MORE_INFO));
        Assert.True(Rules.Editable(BusinessRegistrationStatus.REJECTED));
        Assert.False(Rules.Editable(BusinessRegistrationStatus.SUBMITTED));
        Assert.False(Rules.Editable(BusinessRegistrationStatus.UNDER_REVIEW));
        Assert.False(Rules.Editable(BusinessRegistrationStatus.APPROVED));
    }

    [Fact(DisplayName = "FN-020-01-TC09: Hồ sơ thiếu tên hiển thị, email, địa chỉ hoặc ngày thành lập")]
    public void FN020_01_TC09_CompanyProfileRules_ValidateVerified_MissingFields_Throws()
    {
        string Code(string? name, string? email, string? phone, string? address, DateOnly? founded) =>
            Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateVerified(name, email, phone, address, founded, _clock)).Code;

        Assert.Equal("COMPANY_DISPLAY_NAME_REQUIRED", Code("  ", "a@b.vn", "0900000000", "Dia chi", new DateOnly(2020, 1, 1)));
        Assert.Equal("COMPANY_DISPLAY_NAME_INVALID", Code("A", "a@b.vn", "0900000000", "Dia chi", new DateOnly(2020, 1, 1)));
        Assert.Equal("COMPANY_EMAIL_REQUIRED", Code("Cong ty", null, "0900000000", "Dia chi", new DateOnly(2020, 1, 1)));
        Assert.Equal("COMPANY_ADDRESS_INVALID", Code("Cong ty", "a@b.vn", "0900000000", "HN", new DateOnly(2020, 1, 1)));
        Assert.Equal("COMPANY_FOUNDED_DATE_REQUIRED", Code("Cong ty", "a@b.vn", "0900000000", "Dia chi", null));
    }

    [Fact(DisplayName = "FN-023-01-TC11: Ngày thành lập trước 1900, số điện thoại 9 số và email chữ hoa hợp lệ")]
    public void FN023_01_TC11_CompanyProfileRules_ValidateVerified_Boundaries()
    {
        Assert.Equal("COMPANY_FOUNDED_DATE_INVALID", Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "a@b.vn", "0900000000", "Dia chi", new DateOnly(1899, 12, 31), _clock)).Code);
        Assert.Equal("COMPANY_PHONE_INVALID", Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "a@b.vn", "090000000", "Dia chi", new DateOnly(2020, 1, 1), _clock)).Code);
        CompanyProfileRules.ValidateVerified("Cong ty", "LienHe@BizConnect.VN", " 0912345678 ", "Dia chi", new DateOnly(2020, 1, 1), _clock);
    }

    [Fact(DisplayName = "FN-023-01-TC12: Email sai cú pháp, quá dài, tên hiển thị quá dài hoặc thiếu điện thoại/địa chỉ")]
    public void FN023_01_TC12_CompanyProfileRules_ValidateVerified_EmailAndRequiredFields()
    {
        var d = new DateOnly(2020, 1, 1);
        string Code(string? name, string? email, string? phone, string? address) =>
            Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateVerified(name, email, phone, address, d, _clock)).Code;

        Assert.Equal("COMPANY_EMAIL_INVALID", Code("Cong ty", "khong-phai-email", "0900000000", "Dia chi"));
        Assert.Equal("COMPANY_EMAIL_INVALID", Code("Cong ty", "a@b.vn x@y.vn", "0900000000", "Dia chi"));
        Assert.Equal("COMPANY_EMAIL_INVALID", Code("Cong ty", new string('a', 314) + "@biz.vn", "0900000000", "Dia chi"));
        Assert.Equal("COMPANY_DISPLAY_NAME_INVALID", Code(new string('C', 256), "a@b.vn", "0900000000", "Dia chi"));
        Assert.Equal("COMPANY_PHONE_REQUIRED", Code("Cong ty", "a@b.vn", null, "Dia chi"));
        Assert.Equal("COMPANY_ADDRESS_REQUIRED", Code("Cong ty", "a@b.vn", "0900000000", " "));
    }

    [Fact(DisplayName = "FN-023-03-TC05: Chủ doanh nghiệp nộp case và SA tiếp nhận")]
    public void FN023_03_TC05_CompanyVerificationRules_Transition_OwnerSteps()
    {
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.UNDER_REVIEW));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.APPROVED));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.REJECTED, VerificationCaseStatus.SUBMITTED));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.AWAITING_OWNER));
    }

    [Fact(DisplayName = "FN-023-04-TC05: SA yêu cầu bổ sung hoặc quyết định khi đang xét duyệt")]
    public void FN023_04_TC05_CompanyVerificationRules_Transition_ReviewDecisions()
    {
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.AWAITING_OWNER));
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.REJECTED));
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.AWAITING_OWNER));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.SUBMITTED));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.APPROVED, VerificationCaseStatus.REJECTED));
    }

    [Fact(DisplayName = "FN-029-01-TC15: Đổi sang gói khác có đồng ý mất thời gian còn lại")]
    public async Task FN029_01_TC15_MembershipPackageService_ChangePlan_Accepted_PendingChangePlan()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        f.AddPaidTerm(_t0.AddDays(-10), _t0.AddDays(20));
        var otherPackage = Guid.NewGuid(); var otherVersion = Guid.NewGuid();
        f.Store.Add(new MembershipPackage { PackageId = otherPackage, TenantId = f.TenantId, Status = ActiveStatus.ACTIVE, CurrentVersionId = otherVersion, BillingCycle = "YEARLY" });
        f.Store.Add(new MembershipPackageVersion { PackageVersionId = otherVersion, PackageId = otherPackage, Name = "Gói Vàng", Price = 10000000m, BillingCycle = "YEARLY", Version = 1 });
        var request = Guid.NewGuid();

        await f.Service.ChangePlanAsync(f.CompanyId, f.MemberId, new ChangeMembershipPackageInput(otherVersion, request, AcceptRemainingTimeLoss: true), CancellationToken.None);

        var term = Assert.Single(await f.Store.ListAsync<MembershipPackageSubscription>(x => x.ClientRequestId == request, CancellationToken.None));
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status);
        Assert.Equal(MembershipPackageOperation.CHANGE_PLAN, term.Operation);
        Assert.Equal(PackagePurchaseKind.NEW_PURCHASE, PurchaseKinds.Of(f.Member, otherPackage));
    }

    // ---------- FN-024-02 Xóa ngành nghề theo điều kiện ----------

    private (InMemoryCompanyStore Store, IndustryCatalogService Service, Industry Industry) IndustryFixture()
    {
        var store = new InMemoryCompanyStore();
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "LOGISTICS", Name = "Logistics", Status = ActiveStatus.ACTIVE };
        store.Add(industry);
        return (store, new IndustryCatalogService(store, new FakeBusinessActor { IsSuperAdmin = true }, _clock), industry);
    }

    [Fact(DisplayName = "FN-024-02-TC02: Xóa ngành nghề chưa được doanh nghiệp nào gán")]
    public async Task FN024_02_TC02_IndustryCatalog_Delete_Unused_Removed()
    {
        var (store, service, industry) = IndustryFixture();

        await service.DeleteAsync(industry.IndustryId, CancellationToken.None);

        Assert.Empty(await store.ListAsync<Industry>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-024-02-TC03: Xóa ngành nghề đang được doanh nghiệp gán")]
    public async Task FN024_02_TC03_IndustryCatalog_Delete_InUse_Throws()
    {
        var (store, service, industry) = IndustryFixture();
        store.Add(new CompanyIndustry { CompanyId = Guid.NewGuid(), IndustryId = industry.IndustryId });

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(industry.IndustryId, CancellationToken.None));

        Assert.Equal("INDUSTRY_IN_USE", ex.Code);
        Assert.Single(await store.ListAsync<Industry>(x => true, CancellationToken.None));
    }

    // ---------- FN-025-02 Xóa loại giấy tờ theo điều kiện ----------

    private (InMemoryCompanyStore Store, DocumentTypeCatalogService Service, RegistrationDocumentType Type) DocumentTypeFixture(bool required)
    {
        var store = new InMemoryCompanyStore();
        var type = new RegistrationDocumentType
        {
            DocumentTypeId = Guid.NewGuid(),
            Code = "DOC_TAX",
            Name = "Giấy xác nhận thuế",
            Status = ActiveStatus.ACTIVE,
            IsRequired = required,
            Version = 3
        };
        store.Add(type);
        return (store, new DocumentTypeCatalogService(store, new FakeBusinessActor { IsSuperAdmin = true }), type);
    }

    [Fact(DisplayName = "FN-025-02-TC02: Xóa loại giấy tờ bắt buộc")]
    public async Task FN025_02_TC02_DocumentType_Delete_Required_Throws()
    {
        var (store, service, type) = DocumentTypeFixture(required: true);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteAsync(type.DocumentTypeId, new VersionCommand { Version = 3 }, CancellationToken.None));

        Assert.Equal("REQUIRED_DOCUMENT_TYPE_PROTECTED", ex.Code);
    }

    [Fact(DisplayName = "FN-025-02-TC03: Xóa loại giấy tờ đã có hồ sơ sử dụng")]
    public async Task FN025_02_TC03_DocumentType_Delete_InUse_Throws()
    {
        var (store, service, type) = DocumentTypeFixture(required: false);
        store.Add(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = Guid.NewGuid(), DocumentType = "DOC_TAX", FileName = "thue.pdf" });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteAsync(type.DocumentTypeId, new VersionCommand { Version = 3 }, CancellationToken.None));

        Assert.Equal("DOCUMENT_TYPE_IN_USE", ex.Code);
        Assert.Single(await store.ListAsync<RegistrationDocumentType>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-025-02-TC04: Xóa loại giấy tờ tùy chọn chưa được dùng")]
    public async Task FN025_02_TC04_DocumentType_Delete_OptionalUnused_Removed()
    {
        var (store, service, type) = DocumentTypeFixture(required: false);

        await service.DeleteAsync(type.DocumentTypeId, new VersionCommand { Version = 3 }, CancellationToken.None);

        Assert.Empty(await store.ListAsync<RegistrationDocumentType>(x => true, CancellationToken.None));
    }

    // ---------- FN-028-02 Kích hoạt hoặc ngừng gói hội viên ----------

    [Fact(DisplayName = "FN-028-02-TC02: Ngừng bán gói hội viên của hiệp hội")]
    public async Task FN028_02_TC02_MembershipCatalog_SetPackageActive_Deactivate()
    {
        var (store, service, tenantId) = CatalogFixture();
        var package = await service.WritePackageAsync(tenantId, null, Package(2000000m, "MONTHLY"), CancellationToken.None);

        await service.SetPackageActiveAsync(tenantId, package.PackageId, false, CancellationToken.None);

        Assert.Equal(ActiveStatus.INACTIVE, package.Status);
        Assert.Single(await store.ListAsync<MembershipPackageVersion>(x => x.PackageId == package.PackageId, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-028-02-TC03: Ngừng gói thuộc hiệp hội khác")]
    public async Task FN028_02_TC03_MembershipCatalog_SetPackageActive_OtherTenant_NotFound()
    {
        var (store, service, tenantId) = CatalogFixture();
        var foreign = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = Guid.NewGuid(), Status = ActiveStatus.ACTIVE, BillingCycle = "MONTHLY" };
        store.Add(foreign);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.SetPackageActiveAsync(tenantId, foreign.PackageId, false, CancellationToken.None));

        Assert.Equal("PACKAGE_NOT_FOUND", ex.Code);
        Assert.Equal(ActiveStatus.ACTIVE, foreign.Status);
    }

    // ---------- FN-030-02 Kết thúc hoặc xóa ưu đãi theo điều kiện ----------

    private (InMemoryCompanyStore Store, MembershipPromotionService Service, Guid TenantId) PromotionFixture()
    {
        var store = new InMemoryCompanyStore();
        var tenantId = Guid.NewGuid();
        var actor = new FakeBusinessActor { AssociationTenantId = tenantId };
        return (store, new MembershipPromotionService(store, actor, _clock), tenantId);
    }

    private MembershipPackagePromotion AddPromotion(InMemoryCompanyStore store, Guid tenantId, DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        var promotion = new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(),
            TenantId = tenantId,
            PackageId = Guid.NewGuid(),
            Name = "Ưu đãi tháng 11",
            DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 10,
            AppliesToNewPurchase = true,
            StartsAt = startsAt,
            EndsAt = endsAt,
            CreatedAt = _t0.AddDays(-10)
        };
        store.Add(promotion);
        return promotion;
    }

    [Fact(DisplayName = "FN-030-02-TC02: Kết thúc sớm ưu đãi đang chạy")]
    public async Task FN030_02_TC02_Promotion_End_Running_EndedNow()
    {
        var (store, service, tenantId) = PromotionFixture();
        var promotion = AddPromotion(store, tenantId, _t0.AddDays(-1), _t0.AddDays(10));

        var view = await service.EndAsync(tenantId, promotion.PromotionId, CancellationToken.None);

        Assert.Equal(_t0, promotion.EndedAt);
        Assert.Equal("ENDED", view.State);
    }

    [Fact(DisplayName = "FN-030-02-TC03: Kết thúc ưu đãi chưa bắt đầu")]
    public async Task FN030_02_TC03_Promotion_End_NotRunning_Throws()
    {
        var (store, service, tenantId) = PromotionFixture();
        var promotion = AddPromotion(store, tenantId, _t0.AddDays(2), _t0.AddDays(10));

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.EndAsync(tenantId, promotion.PromotionId, CancellationToken.None));

        Assert.Equal("PROMOTION_NOT_RUNNING", ex.Code);
        Assert.Null(promotion.EndedAt);
    }

    [Fact(DisplayName = "FN-030-02-TC04: Xóa ưu đãi đã lên lịch chưa có lượt dùng")]
    public async Task FN030_02_TC04_Promotion_Delete_Scheduled_Removed()
    {
        var (store, service, tenantId) = PromotionFixture();
        var promotion = AddPromotion(store, tenantId, _t0.AddDays(2), _t0.AddDays(10));

        Assert.True(await service.DeleteAsync(tenantId, promotion.PromotionId, CancellationToken.None));
        Assert.Empty(await store.ListAsync<MembershipPackagePromotion>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-030-02-TC05: Xóa ưu đãi đã bắt đầu")]
    public async Task FN030_02_TC05_Promotion_Delete_Started_Throws()
    {
        var (store, service, tenantId) = PromotionFixture();
        var promotion = AddPromotion(store, tenantId, _t0.AddDays(-1), _t0.AddDays(10));

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(tenantId, promotion.PromotionId, CancellationToken.None));

        Assert.Equal("PROMOTION_ALREADY_STARTED", ex.Code);
        Assert.Single(await store.ListAsync<MembershipPackagePromotion>(x => true, CancellationToken.None));
    }

    // ---------- FN-031-04 Cấu hình chính sách nhắc gia hạn ----------

    [Fact(DisplayName = "FN-031-04-TC02: Lưu lần đầu các mốc nhắc gia hạn")]
    public async Task FN031_04_TC02_MembershipReminder_Save_FirstPolicy_SortedDescending()
    {
        var store = new InMemoryCompanyStore();
        var tenantId = Guid.NewGuid();
        var service = new MembershipReminderService(store, new FakeBusinessActor { AssociationTenantId = tenantId }, _clock, new FakeTargetTenantValidation());

        var view = await service.SaveAsync(tenantId, new MembershipReminderInput([1, 30, 7], 0), CancellationToken.None);

        Assert.Equal([30, 7, 1], view.DaysBefore);
        Assert.Equal(1, view.Version);
        Assert.False(view.IsDefault);
    }

    [Fact(DisplayName = "FN-031-04-TC03: Mốc nhắc tại 1, 60 và ngoài khoảng 0, 61")]
    public void FN031_04_TC03_MembershipReminder_ValidateDays_Boundary()
    {
        Assert.Equal([60, 1], MembershipReminderService.ValidateDays([1, 60]));
        Assert.Equal("INVALID_MEMBERSHIP_REMINDER_DAYS", Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([0])).Code);
        Assert.Equal("INVALID_MEMBERSHIP_REMINDER_DAYS", Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([61])).Code);
    }

    [Fact(DisplayName = "FN-031-04-TC04: Mốc nhắc trùng nhau hoặc quá 6 mốc")]
    public void FN031_04_TC04_MembershipReminder_ValidateDays_DuplicateOrTooMany_Throws()
    {
        Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([7, 7]));
        Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([1, 2, 3, 4, 5, 6, 7]));
    }
}
