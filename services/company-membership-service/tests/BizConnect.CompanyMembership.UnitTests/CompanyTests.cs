using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>FN-019 registration, FN-020 profile, FN-021 suspension, FN-022 change/reverification, FN-023 industries, FN-024 document types.</summary>
public sealed partial class CompanyTests
{
    private readonly CmHarness _h = new();
    private static async Task<BusinessException> Fails(Func<Task> action) => await Assert.ThrowsAsync<BusinessException>(action);

    private static RegistrationInput Input(string taxId = "0312345678", string legal = "Cong ty TNHH Minh Phat", string display = "Minh Phat",
        string? email = "info@minhphat.vn", DateOnly? founded = null) => new()
    {
        TaxId = taxId, LegalName = legal, DisplayName = display, Email = email, Phone = "0912345678", Address = "25 Tran Hung Dao, Ha Noi",
        FoundedDate = founded ?? new DateOnly(2018, 5, 1), Description = "Doanh nghiep san xuat bao bi giay"
    };

    private BusinessRegistration Draft(BusinessRegistrationStatus status = BusinessRegistrationStatus.DRAFT, bool requiredDocType = false)
    {
        var company = new Company { CompanyId = Guid.NewGuid(), TaxId = "0312345678", LegalName = "Cong ty TNHH Minh Phat", DisplayName = "Minh Phat",
            Email = "info@minhphat.vn", Phone = "0912345678", Address = "25 Tran Hung Dao", FoundedDate = new DateOnly(2018, 5, 1),
            Description = "Doanh nghiep san xuat bao bi", Status = CompanyStatus.PENDING_VERIFICATION, Version = 1 };
        _h.Store.Add(company);
        if (requiredDocType)
            _h.Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BIZ_LICENSE", Name = "Giay phep kinh doanh",
                Status = ActiveStatus.ACTIVE, IsRequired = true, ForBusiness = true });
        var registration = new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = company.CompanyId, ApplicantAccountId = _h.Actor.AccountId,
            Status = status, Version = 1, CreatedAt = _h.T0.AddDays(-2), UpdatedAt = _h.T0.AddDays(-2) };
        _h.Store.Add(registration);
        return registration;
    }

    // FN-019-01 Create, save and supplement registration applications
    [Fact, UnitCase("FN-019-01", "UTCID01", "N", Pre = "Applicant has no registration; tax ID unused", Input = "taxId='  0312345678  '; legalName='Cong ty TNHH Minh Phat'",
        Return = "Company PENDING_VERIFICATION with trimmed tax ID; registration DRAFT")]
    public async Task FN019_01_UTCID01_CreateRegistration()
    {
        var view = await _h.Registrations().CreateAsync(Input("  0312345678  "), default);
        Assert.Equal(BusinessRegistrationStatus.DRAFT, view.Registration.Status);
        Assert.Equal("0312345678", _h.Store.All<Company>().Single().TaxId);
    }

    [Fact, UnitCase("FN-019-01", "UTCID02", "A", Pre = "Applicant already has a registration", Input = "second registration",
        Return = "No company created", Exception = "BusinessException 409 REGISTRATION_ALREADY_EXISTS")]
    public async Task FN019_01_UTCID02_SecondRegistration_Conflict()
    {
        Draft();
        var ex = await Fails(() => _h.Registrations().CreateAsync(Input("0398765432"), default));
        Assert.Equal("REGISTRATION_ALREADY_EXISTS", ex.Code);
    }

    [Fact, UnitCase("FN-019-01", "UTCID03", "A", Pre = "Tax ID 0123456789 used by another company", Input = "taxId=0123456789",
        Return = "No company created", Exception = "BusinessException 409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN019_01_UTCID03_TaxIdInUse_Conflict()
    {
        _h.ApprovedCompany(owned: false);
        _h.Store.Remove(_h.Store.All<BusinessRegistration>().Single());
        var ex = await Fails(() => _h.Registrations().CreateAsync(Input("0123456789"), default));
        Assert.Equal("COMPANY_TAX_ID_IN_USE", ex.Code);
    }

    [Fact, UnitCase("FN-019-01", "UTCID04", "A", Pre = "Tax ID must be 10 or 13 digits", Input = "taxId=01234ABCDE",
        Return = "Rejected", Exception = "BusinessException COMPANY_TAX_ID_INVALID")]
    public void FN019_01_UTCID04_InvalidTaxId_Rejected()
        => Assert.Equal("COMPANY_TAX_ID_INVALID", Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateLegal("Cong ty A", "01234ABCDE")).Code);

    [Fact, UnitCase("FN-019-01", "UTCID05", "B", Pre = "Founded date not in the future (UTC+7)", Input = "foundedDate = tomorrow (Vietnam time)",
        Return = "Rejected", Exception = "BusinessException COMPANY_FOUNDED_DATE_INVALID")]
    public async Task FN019_01_UTCID05_FutureFoundedDate_Rejected()
    {
        var tomorrow = DateOnly.FromDateTime(_h.T0.ToOffset(TimeSpan.FromHours(7)).DateTime).AddDays(1);
        Assert.Equal("COMPANY_FOUNDED_DATE_INVALID", (await Fails(() => _h.Registrations().CreateAsync(Input(founded: tomorrow), default))).Code);
    }

    [Fact, UnitCase("FN-019-01", "UTCID06", "A", Pre = "Registration APPROVED", Input = "edit via draft API",
        Return = "Not editable")]
    public void FN019_01_UTCID06_ApprovedNotEditable() => Assert.False(Rules.Editable(BusinessRegistrationStatus.APPROVED));

    // FN-019-02 Submit, resubmit and track progress
    [Fact, UnitCase("FN-019-02", "UTCID01", "N", Pre = "DRAFT registration with complete profile; no required document types", Input = "submit version=1",
        Return = "Status SUBMITTED; SubmittedAt=T0")]
    public async Task FN019_02_UTCID01_Submit()
    {
        var registration = Draft();
        var view = await _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = 1 }, false, false, default);
        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, view.Registration.Status);
    }

    [Fact, UnitCase("FN-019-02", "UTCID02", "A", Pre = "Required type BIZ_LICENSE not uploaded", Input = "submit version=1",
        Return = "Stays DRAFT", Exception = "BusinessException 400 REGISTRATION_DOCUMENTS_REQUIRED")]
    public async Task FN019_02_UTCID02_SubmitWithoutRequiredDocument_Rejected()
    {
        var registration = Draft(requiredDocType: true);
        var ex = await Fails(() => _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = 1 }, false, false, default));
        Assert.Equal("REGISTRATION_DOCUMENTS_REQUIRED", ex.Code);
        Assert.Equal(BusinessRegistrationStatus.DRAFT, registration.Status);
    }

    [Fact, UnitCase("FN-019-02", "UTCID03", "B", Pre = "Registration version is 1", Input = "submit version=0 (stale)",
        Return = "Stays DRAFT", Exception = "BusinessException 409")]
    public async Task FN019_02_UTCID03_StaleVersion_Conflict()
    {
        var registration = Draft();
        Assert.Equal(409, (await Fails(() => _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = 0 }, false, false, default))).Status);
    }

    [Fact, UnitCase("FN-019-02", "UTCID04", "A", Pre = "Registration NEED_MORE_INFO without any supplement", Input = "resubmit version=1",
        Return = "Stays NEED_MORE_INFO", Exception = "BusinessException 400 REGISTRATION_SUPPLEMENT_REQUIRED")]
    public async Task FN019_02_UTCID04_ResubmitWithoutSupplement_Rejected()
    {
        var registration = Draft(BusinessRegistrationStatus.NEED_MORE_INFO);
        _h.Store.Add(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = registration.RegistrationId,
            FromStatus = BusinessRegistrationStatus.UNDER_REVIEW, ToStatus = BusinessRegistrationStatus.NEED_MORE_INFO, ChangedAt = _h.T0.AddDays(-1) });
        var ex = await Fails(() => _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = 1 }, false, true, default));
        Assert.Equal("REGISTRATION_SUPPLEMENT_REQUIRED", ex.Code);
    }

    // FN-019-03 Receive, request more information or approve (SA)
    [Fact, UnitCase("FN-019-03", "UTCID01", "N", Pre = "SA; registration SUBMITTED", Input = "start review version=1",
        Return = "Status UNDER_REVIEW")]
    public async Task FN019_03_UTCID01_StartReview()
    {
        var registration = Draft(BusinessRegistrationStatus.SUBMITTED);
        _h.Actor.SuperAdmin = true;
        var view = await _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.UNDER_REVIEW, new ReviewCommand { Version = 1 }, true, false, default);
        Assert.Equal(BusinessRegistrationStatus.UNDER_REVIEW, view.Registration.Status);
    }

    [Fact, UnitCase("FN-019-03", "UTCID02", "A", Pre = "SA; registration UNDER_REVIEW", Input = "need more info with empty reason",
        Return = "Status unchanged", Exception = "BusinessException 400 REASON_REQUIRED")]
    public async Task FN019_03_UTCID02_MoreInfoWithoutReason_Rejected()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Actor.SuperAdmin = true;
        Assert.Equal("REASON_REQUIRED", (await Fails(() => _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.NEED_MORE_INFO,
            new ReviewCommand { Version = 1, Reason = " " }, true, false, default))).Code);
    }

    [Fact, UnitCase("FN-019-03", "UTCID03", "N", Pre = "SA; registration UNDER_REVIEW with complete profile", Input = "approve version=1",
        Return = "Status APPROVED; ReviewedAt=T0")]
    public async Task FN019_03_UTCID03_Approve()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Actor.SuperAdmin = true;
        var view = await _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.APPROVED, new ReviewCommand { Version = 1 }, true, false, default);
        Assert.Equal(BusinessRegistrationStatus.APPROVED, view.Registration.Status);
    }

    [Fact, UnitCase("FN-019-03", "UTCID04", "A", Pre = "Actor is the applicant (not SA)", Input = "approve own registration",
        Return = "Status unchanged", Exception = "BusinessException 403")]
    public async Task FN019_03_UTCID04_ApplicantCannotApprove()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        Assert.Equal(403, (await Fails(() => _h.Registrations().TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.APPROVED, new ReviewCommand { Version = 1 }, true, false, default))).Status);
    }

    // FN-020-01 View and edit company profile
    [Fact, UnitCase("FN-020-01", "UTCID01", "N", Pre = "Owner of ACTIVE company, version 3", Input = "description='Mo ta moi cua cong ty'; version=3",
        Return = "Description saved; DESCRIPTION history recorded; legal name unchanged")]
    public async Task FN020_01_UTCID01_UpdateDescription()
    {
        var company = _h.ApprovedCompany();
        await _h.Profiles().UpdateAsync(company.CompanyId, new ProfileInput { Description = "Mo ta moi cua cong ty", Version = 3 }, default);
        Assert.Equal("Mo ta moi cua cong ty", company.Description);
        Assert.Equal("Cong ty TNHH ABC", company.LegalName);
        Assert.Contains(_h.Store.All<CompanyProfileChange>(), c => c.Field == "DESCRIPTION");
    }

    [Fact, UnitCase("FN-020-01", "UTCID02", "A", Pre = "Company SUSPENDED", Input = "update description",
        Return = "Profile unchanged", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN020_01_UTCID02_SuspendedCannotEdit()
    {
        var company = _h.ApprovedCompany(status: CompanyStatus.SUSPENDED);
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => _h.Profiles().UpdateAsync(company.CompanyId, new ProfileInput { Description = "Mo ta moi cua cong ty", Version = 3 }, default))).Code);
    }

    [Fact, UnitCase("FN-020-01", "UTCID03", "B", Pre = "Description max 4000 characters", Input = "description of 4000 characters",
        Return = "Accepted")]
    public void FN020_01_UTCID03_DescriptionAtMaximum() => CompanyProfileRules.ValidateFree(new string('D', 4000), null);

    [Fact, UnitCase("FN-020-01", "UTCID04", "B", Pre = "Logo reference max 500 characters", Input = "logoObjectKey of 501 characters",
        Return = "Rejected", Exception = "BusinessException COMPANY_LOGO_REFERENCE_INVALID")]
    public void FN020_01_UTCID04_LogoKeyTooLong()
        => Assert.Equal("COMPANY_LOGO_REFERENCE_INVALID", Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateFree("Mo ta hop le", new string('k', 501))).Code);

    // FN-020-02 Assign or remove company industries
    [Fact, UnitCase("FN-020-02", "UTCID01", "N", Pre = "ACTIVE industry IND_IT", Input = "assign IND_IT; version=3",
        Return = "CompanyIndustry created; INDUSTRY history recorded")]
    public async Task FN020_02_UTCID01_AssignIndustry()
    {
        var company = _h.ApprovedCompany();
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "IND_IT", Name = "Cong nghe thong tin", Status = ActiveStatus.ACTIVE };
        _h.Store.Add(industry);
        await _h.Profiles().IndustryAsync(company.CompanyId, industry.IndustryId, new VersionCommand { Version = 3 }, default);
        Assert.Single(_h.Store.All<CompanyIndustry>());
    }

    [Fact, UnitCase("FN-020-02", "UTCID02", "A", Pre = "Industry IND_OLD is INACTIVE", Input = "assign IND_OLD",
        Return = "No assignment", Exception = "BusinessException 409 INDUSTRY_NOT_ACTIVE")]
    public async Task FN020_02_UTCID02_AssignInactiveIndustry_Rejected()
    {
        var company = _h.ApprovedCompany();
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "IND_OLD", Name = "Nganh cu", Status = ActiveStatus.INACTIVE };
        _h.Store.Add(industry);
        Assert.Equal("INDUSTRY_NOT_ACTIVE", (await Fails(() => _h.Profiles().IndustryAsync(company.CompanyId, industry.IndustryId, new VersionCommand { Version = 3 }, default))).Code);
    }

    [Fact, UnitCase("FN-020-02", "UTCID03", "N", Pre = "Company has IND_IT assigned", Input = "unassign IND_IT; version=3",
        Return = "Assignment removed")]
    public async Task FN020_02_UTCID03_UnassignIndustry()
    {
        var company = _h.ApprovedCompany();
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "IND_IT", Name = "CNTT", Status = ActiveStatus.ACTIVE };
        _h.Store.Add(industry);
        _h.Store.Add(new CompanyIndustry { CompanyId = company.CompanyId, IndustryId = industry.IndustryId });
        Assert.True(await _h.Profiles().UnassignIndustryAsync(company.CompanyId, industry.IndustryId, new VersionCommand { Version = 3 }, default));
        Assert.Empty(_h.Store.All<CompanyIndustry>());
    }

    [Fact, UnitCase("FN-020-02", "UTCID04", "A", Pre = "Actor owns another company", Input = "assign industry to company C1",
        Return = "No assignment", Exception = "BusinessException 403")]
    public async Task FN020_02_UTCID04_NotOwner_Forbidden()
    {
        var company = _h.ApprovedCompany(owned: false);
        Assert.Equal(403, (await Fails(() => _h.Profiles().IndustryAsync(company.CompanyId, Guid.NewGuid(), new VersionCommand { Version = 3 }, default))).Status);
    }

    // FN-020-03 Configure and view public profile
    private static PublicProfileSettingsInput Settings(bool email) => new()
    { ShowDescription = true, ShowFoundedDate = true, ShowEmail = email, ShowPhone = false, ShowAddress = false, Version = 3 };

    [Fact, UnitCase("FN-020-03", "UTCID01", "N", Pre = "Company has description, founded date and email", Input = "show description, founded date, email",
        Return = "Settings saved; PUBLIC_SETTINGS history recorded")]
    public async Task FN020_03_UTCID01_ConfigurePublicProfile()
    {
        var company = _h.ApprovedCompany();
        await _h.Profiles().UpdatePublicSettingsAsync(company.CompanyId, Settings(email: true), default);
        Assert.True(company.PublicShowEmail);
        Assert.Contains(_h.Store.All<CompanyProfileChange>(), c => c.Field == "PUBLIC_SETTINGS");
    }

    [Fact, UnitCase("FN-020-03", "UTCID02", "A", Pre = "Company has no email", Input = "showEmail=true",
        Return = "Settings unchanged", Exception = "BusinessException 400 PUBLIC_PROFILE_FIELD_EMPTY")]
    public async Task FN020_03_UTCID02_ShowEmptyField_Rejected()
    {
        var company = _h.ApprovedCompany();
        company.Email = null;
        Assert.Equal("PUBLIC_PROFILE_FIELD_EMPTY", (await Fails(() => _h.Profiles().UpdatePublicSettingsAsync(company.CompanyId, Settings(email: true), default))).Code);
    }

    [Fact, UnitCase("FN-020-03", "UTCID03", "N", Pre = "ACTIVE company", Input = "guest views public profile",
        Return = "Public profile returned")]
    public async Task FN020_03_UTCID03_GuestViewsPublicProfile()
    {
        var company = _h.ApprovedCompany(owned: false);
        Assert.NotNull(await _h.Profiles().PublicAsync(company.CompanyId, default));
    }

    [Fact, UnitCase("FN-020-03", "UTCID04", "A", Pre = "Company SUSPENDED", Input = "guest views public profile",
        Return = "Hidden", Exception = "BusinessException 404 PUBLIC_PROFILE_NOT_FOUND")]
    public async Task FN020_03_UTCID04_SuspendedProfileHidden()
    {
        var company = _h.ApprovedCompany(owned: false, status: CompanyStatus.SUSPENDED);
        Assert.Equal("PUBLIC_PROFILE_NOT_FOUND", (await Fails(() => _h.Profiles().PublicAsync(company.CompanyId, default))).Code);
    }

    // FN-021-01 Look up approved company profiles (SA)
    [Fact, UnitCase("FN-021-01", "UTCID01", "N", Pre = "SA; verified company with one membership", Input = "admin detail of the company",
        Return = "Detail with approved registration id and 1 membership")]
    public async Task FN021_01_UTCID01_AdminDetail()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Member(company.CompanyId, MembershipStatus.ACTIVE);
        _h.Actor.SuperAdmin = true;
        var detail = await _h.Profiles().AdminGetAsync(company.CompanyId, default);
        Assert.NotNull(detail.RegistrationId);
        Assert.Single(detail.Memberships);
    }

    [Fact, UnitCase("FN-021-01", "UTCID02", "A", Pre = "Company never verified", Input = "admin detail",
        Return = "No data", Exception = "BusinessException 404 COMPANY_NOT_FOUND")]
    public async Task FN021_01_UTCID02_UnverifiedNotListed()
    {
        var company = _h.ApprovedCompany(owned: false);
        company.VerifiedAt = null;
        _h.Actor.SuperAdmin = true;
        Assert.Equal("COMPANY_NOT_FOUND", (await Fails(() => _h.Profiles().AdminGetAsync(company.CompanyId, default))).Code);
    }

    [Fact, UnitCase("FN-021-01", "UTCID03", "A", Pre = "Actor is a business owner", Input = "admin list",
        Return = "No data", Exception = "BusinessException 403")]
    public async Task FN021_01_UTCID03_NotSuperAdmin_Forbidden()
        => Assert.Equal(403, (await Fails(() => _h.Profiles().AdminListAsync(null, null, 1, 20, default))).Status);

    [Fact, UnitCase("FN-021-01", "UTCID04", "B", Pre = "SA", Input = "search of 256 characters (max 255)",
        Return = "No data", Exception = "BusinessException 400 INVALID_SEARCH")]
    public async Task FN021_01_UTCID04_SearchTooLong_Rejected()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_SEARCH", (await Fails(() => _h.Profiles().AdminListAsync(null, new string('s', 256), 1, 20, default))).Code);
    }

    // FN-021-02 Suspend or restore a company
    [Fact, UnitCase("FN-021-02", "UTCID01", "N", Pre = "SA; company ACTIVE version 3", Input = "suspend; reason='Vi pham quy dinh'; version=3",
        Return = "Status SUSPENDED")]
    public async Task FN021_02_UTCID01_Suspend()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Actor.SuperAdmin = true;
        Assert.Equal(CompanyStatus.SUSPENDED, (await _h.Suspensions().SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "Vi pham quy dinh", Version = 3 }, default)).Status);
    }

    [Fact, UnitCase("FN-021-02", "UTCID02", "N", Pre = "SA; company SUSPENDED", Input = "restore; reason='Da khac phuc'; version=3",
        Return = "Status ACTIVE")]
    public async Task FN021_02_UTCID02_Restore()
    {
        var company = _h.ApprovedCompany(owned: false, status: CompanyStatus.SUSPENDED);
        _h.Actor.SuperAdmin = true;
        Assert.Equal(CompanyStatus.ACTIVE, (await _h.Suspensions().RestoreAsync(company.CompanyId, new CompanyStatusInput { Reason = "Da khac phuc", Version = 3 }, default)).Status);
    }

    [Fact, UnitCase("FN-021-02", "UTCID03", "A", Pre = "SA; company ACTIVE", Input = "suspend with empty reason",
        Return = "Status ACTIVE", Exception = "BusinessException 400")]
    public async Task FN021_02_UTCID03_SuspendWithoutReason_Rejected()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Actor.SuperAdmin = true;
        Assert.Equal(400, (await Fails(() => _h.Suspensions().SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = " ", Version = 3 }, default))).Status);
    }

    [Fact, UnitCase("FN-021-02", "UTCID04", "B", Pre = "Company version 3", Input = "suspend version=2 (stale)",
        Return = "Status ACTIVE", Exception = "BusinessException 409")]
    public async Task FN021_02_UTCID04_StaleVersion_Conflict()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Actor.SuperAdmin = true;
        Assert.Equal(409, (await Fails(() => _h.Suspensions().SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "Vi pham", Version = 2 }, default))).Status);
    }

    // FN-022-01 Create and submit an information change request
    [Fact, UnitCase("FN-022-01", "UTCID01", "N", Pre = "Owner of ACTIVE company; no open case", Input = "reason='Doi dia chi tru so'; address='99 Nguyen Hue, Quan 1'",
        Return = "Case AWAITING_OWNER (CHANGE_REQUEST); company address unchanged")]
    public async Task FN022_01_UTCID01_CreateChangeRequest()
    {
        var company = _h.ApprovedCompany();
        var view = await _h.Verifications().CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Doi dia chi tru so", Address = "99 Nguyen Hue, Quan 1" }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, view.Case.Status);
        Assert.Equal("12 Le Loi, Quan 1", company.Address);
    }

    [Fact, UnitCase("FN-022-01", "UTCID02", "A", Pre = "Change request already open", Input = "create another change request",
        Return = "No new case", Exception = "BusinessException 409 VERIFICATION_CASE_ALREADY_OPEN")]
    public async Task FN022_01_UTCID02_SecondOpenCase_Conflict()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        await service.CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Doi dia chi tru so", Address = "99 Nguyen Hue, Quan 1" }, default);
        Assert.Equal("VERIFICATION_CASE_ALREADY_OPEN", (await Fails(() => service.CreateChangeRequestAsync(company.CompanyId,
            new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" }, default))).Code);
    }

    [Fact, UnitCase("FN-022-01", "UTCID03", "A", Pre = "Phone must be 0 + 9 digits", Input = "phone=1234567890",
        Return = "Rejected", Exception = "BusinessException COMPANY_PHONE_INVALID")]
    public void FN022_01_UTCID03_InvalidPhone()
        => Assert.Equal("COMPANY_PHONE_INVALID", Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "a@biz.vn", "1234567890", "Dia chi 1", new DateOnly(2020, 1, 1), _h.Clock)).Code);

    [Fact, UnitCase("FN-022-01", "UTCID04", "B", Pre = "Founded date lower bound 01/01/1900", Input = "foundedDate=1900-01-01",
        Return = "Accepted")]
    public void FN022_01_UTCID04_FoundedDateLowerBound()
        => CompanyProfileRules.ValidateVerified("Cong ty", "a@biz.vn", "0900000000", "Dia chi 1", new DateOnly(1900, 1, 1), _h.Clock);

    [Fact, UnitCase("FN-022-01", "UTCID05", "A", Pre = "Change request proposes a new legal name without documents", Input = "submit version=0",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 400 LEGAL_CHANGE_DOCUMENT_REQUIRED")]
    public async Task FN022_01_UTCID05_LegalChangeWithoutDocument_Rejected()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await service.CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Doi ten theo giay phep moi", LegalName = "Cong ty CP ABC" }, default);
        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", (await Fails(() => service.SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    // FN-022-02 Require company reverification (SA)
    private ReverificationInput Reverify(int days = 14, VerificationSeverity severity = VerificationSeverity.NOTICE) => new()
    { Reason = "Cap nhat giay phep kinh doanh moi", DocumentTypes = ["BUSINESS_LICENSE"], DueDays = days, Severity = severity };
    private Company VerifiableCompany()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_LICENSE", Name = "Giay phep kinh doanh", Status = ActiveStatus.ACTIVE, ForBusiness = true });
        _h.Actor.SuperAdmin = true;
        return company;
    }

    [Fact, UnitCase("FN-022-02", "UTCID01", "N", Pre = "SA; verified ACTIVE company", Input = "documentTypes=[BUSINESS_LICENSE]; dueDays=14; severity=NOTICE",
        Return = "REVERIFICATION case AWAITING_OWNER due T0+14d; company stays ACTIVE")]
    public async Task FN022_02_UTCID01_OpenReverification()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        Assert.Equal(VerificationCaseKind.REVERIFICATION, view.Case.Kind);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact, UnitCase("FN-022-02", "UTCID02", "N", Pre = "SA; verified ACTIVE company", Input = "severity=SUSPEND",
        Return = "Company SUSPENDED by the case (SuspendedByCase=true)")]
    public async Task FN022_02_UTCID02_SuspendSeverity()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(severity: VerificationSeverity.SUSPEND), default);
        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
        Assert.True(view.Case.SuspendedByCase);
    }

    [Fact, UnitCase("FN-022-02", "UTCID03", "B", Pre = "Due days 1–90", Input = "dueDays=91",
        Return = "No case", Exception = "BusinessException 400 VERIFICATION_DUE_DAYS_INVALID")]
    public async Task FN022_02_UTCID03_DueDaysOverLimit()
    {
        var company = VerifiableCompany();
        Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", (await Fails(() => _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(days: 91), default))).Code);
    }

    [Fact, UnitCase("FN-022-02", "UTCID04", "B", Pre = "Due days 1–90", Input = "dueDays=1",
        Return = "Case due T0 + 1 day")]
    public async Task FN022_02_UTCID04_DueDaysLowerBound()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(days: 1), default);
        Assert.Equal(_h.Clock.GetUtcNow().AddDays(1), view.Case.DueAt);
    }

    // FN-022-03 Supplement, withdraw or cancel a case
    [Fact, UnitCase("FN-022-03", "UTCID01", "N", Pre = "Owner's change request AWAITING_OWNER", Input = "cancel",
        Return = "Case CANCELLED")]
    public async Task FN022_03_UTCID01_CancelChangeRequest()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await service.CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Doi so dien thoai lien he", Phone = "0987654321" }, default);
        var cancelled = await service.CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal(VerificationCaseStatus.CANCELLED, cancelled.Case.Status);
    }

    [Fact, UnitCase("FN-022-03", "UTCID02", "A", Pre = "Reverification requires BUSINESS_LICENSE, none uploaded", Input = "owner submits",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 400 REQUESTED_DOCUMENTS_MISSING")]
    public async Task FN022_03_UTCID02_SubmitReverificationMissingDocs()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        _h.Actor.SuperAdmin = false; _h.Actor.Company = company.CompanyId;
        Assert.Equal("REQUESTED_DOCUMENTS_MISSING", (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-022-03", "UTCID03", "A", Pre = "Case is a platform reverification", Input = "owner cancels it",
        Return = "Case unchanged", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_03_UTCID03_OwnerCannotCancelReverification()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        _h.Actor.SuperAdmin = false; _h.Actor.Company = company.CompanyId;
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-022-03", "UTCID04", "N", Pre = "Open/closed case statuses", Input = "IsOpen(AWAITING_OWNER, SUBMITTED, APPROVED)",
        Return = "true, true, false")]
    public void FN022_03_UTCID04_OpenStates()
    {
        Assert.True(CompanyVerificationRules.IsOpen(VerificationCaseStatus.AWAITING_OWNER));
        Assert.True(CompanyVerificationRules.IsOpen(VerificationCaseStatus.SUBMITTED));
        Assert.False(CompanyVerificationRules.IsOpen(VerificationCaseStatus.APPROVED));
    }

    // FN-022-04 Review change/reverification cases (SA)
    private async Task<(Company Company, Guid CaseId)> SubmittedChange()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await service.CreateChangeRequestAsync(company.CompanyId, new ChangeRequestInput { Reason = "Doi so dien thoai lien he", Phone = "0987654321" }, default);
        await service.SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        _h.Actor.SuperAdmin = true;
        return (company, view.Case.CaseId);
    }

    [Fact, UnitCase("FN-022-04", "UTCID01", "N", Pre = "SA; change request SUBMITTED (phone -> 0987654321)", Input = "approve",
        Return = "Case APPROVED; company phone 0987654321")]
    public async Task FN022_04_UTCID01_ApproveAppliesChange()
    {
        var (company, caseId) = await SubmittedChange();
        var item = _h.Store.All<CompanyVerificationCase>().Single();
        var view = await _h.Verifications().ApproveAsync(caseId, new VerificationDecisionInput { Version = item.Version }, default);
        Assert.Equal(VerificationCaseStatus.APPROVED, view.Case.Status);
        Assert.Equal("0987654321", company.Phone);
    }

    [Fact, UnitCase("FN-022-04", "UTCID02", "N", Pre = "SA; change request SUBMITTED", Input = "request more info; reason='Bo sung giay to'",
        Return = "Back to AWAITING_OWNER with reason")]
    public async Task FN022_04_UTCID02_RequestMoreInfo()
    {
        var (_, caseId) = await SubmittedChange();
        var item = _h.Store.All<CompanyVerificationCase>().Single();
        var view = await _h.Verifications().RequestMoreInfoAsync(caseId, new VerificationMoreInfoInput { Reason = "Bo sung giay to", Version = item.Version }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, view.Case.Status);
    }

    [Fact, UnitCase("FN-022-04", "UTCID03", "B", Pre = "More-info reason min 5 chars", Input = "reason='Thieu' (5 chars) then 'Sai' (3 chars)",
        Return = "'Sai' rejected", Exception = "BusinessException 400 VERIFICATION_REASON_REQUIRED")]
    public async Task FN022_04_UTCID03_ShortReason_Rejected()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("VERIFICATION_REASON_REQUIRED", (await Fails(() => _h.Verifications().RequestMoreInfoAsync(caseId, new VerificationMoreInfoInput { Reason = "Sai", Version = 0 }, default))).Code);
    }

    [Fact, UnitCase("FN-022-04", "UTCID04", "A", Pre = "Case APPROVED", Input = "approve again",
        Return = "Status APPROVED", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_04_UTCID04_ApproveTwice_Rejected()
    {
        var (_, caseId) = await SubmittedChange();
        var item = _h.Store.All<CompanyVerificationCase>().Single();
        await _h.Verifications().ApproveAsync(caseId, new VerificationDecisionInput { Version = item.Version }, default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().ApproveAsync(caseId, new VerificationDecisionInput { Version = item.Version }, default))).Code);
    }

    // FN-023-01 Look up, create and edit industries
    [Fact, UnitCase("FN-023-01", "UTCID01", "N", Pre = "SA", Input = "code=' ind_it '; name='Cong nghe thong tin'; status=ACTIVE",
        Return = "Industry IND_IT created (code upper-cased)")]
    public async Task FN023_01_UTCID01_CreateIndustry()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = " ind_it ", Name = "Cong nghe thong tin", Status = ActiveStatus.ACTIVE }, default);
        Assert.Equal("IND_IT", item.Code);
    }

    [Fact, UnitCase("FN-023-01", "UTCID02", "A", Pre = "Industry IND_IT exists", Input = "create code=IND_IT",
        Return = "No duplicate", Exception = "BusinessException 409 INDUSTRY_CODE_EXISTS")]
    public async Task FN023_01_UTCID02_DuplicateCode()
    {
        _h.Actor.SuperAdmin = true;
        await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_IT", Name = "CNTT", Status = ActiveStatus.ACTIVE }, default);
        Assert.Equal("INDUSTRY_CODE_EXISTS", (await Fails(() => _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "ind_it", Name = "Khac", Status = ActiveStatus.ACTIVE }, default))).Code);
    }

    [Fact, UnitCase("FN-023-01", "UTCID03", "A", Pre = "Industry IND_IT exists", Input = "edit with code=IND_ICT",
        Return = "Code unchanged", Exception = "BusinessException 409 INDUSTRY_CODE_IMMUTABLE")]
    public async Task FN023_01_UTCID03_CodeImmutable()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_IT", Name = "CNTT", Status = ActiveStatus.ACTIVE }, default);
        Assert.Equal("INDUSTRY_CODE_IMMUTABLE", (await Fails(() => _h.Industries().SaveAsync(item.IndustryId, new IndustryCatalogInput { Code = "IND_ICT", Name = "CNTT", Status = ActiveStatus.ACTIVE }, default))).Code);
    }

    [Fact, UnitCase("FN-023-01", "UTCID04", "B", Pre = "Name max 200 chars", Input = "name of 201 characters",
        Return = "No industry", Exception = "BusinessException 400 INVALID_INDUSTRY")]
    public async Task FN023_01_UTCID04_NameTooLong()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_INDUSTRY", (await Fails(() => _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_X", Name = new string('n', 201), Status = ActiveStatus.ACTIVE }, default))).Code);
    }

    // FN-023-02 Delete an industry conditionally
    [Fact, UnitCase("FN-023-02", "UTCID01", "N", Pre = "SA; industry not assigned to any company", Input = "delete",
        Return = "Industry removed")]
    public async Task FN023_02_UTCID01_DeleteUnused()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_X", Name = "X", Status = ActiveStatus.ACTIVE }, default);
        await _h.Industries().DeleteAsync(item.IndustryId, default);
        Assert.Empty(_h.Store.All<Industry>());
    }

    [Fact, UnitCase("FN-023-02", "UTCID02", "A", Pre = "Industry assigned to one company", Input = "delete",
        Return = "Industry kept", Exception = "BusinessException 409 INDUSTRY_IN_USE")]
    public async Task FN023_02_UTCID02_DeleteInUse()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_X", Name = "X", Status = ActiveStatus.ACTIVE }, default);
        _h.Store.Add(new CompanyIndustry { CompanyId = Guid.NewGuid(), IndustryId = item.IndustryId });
        Assert.Equal("INDUSTRY_IN_USE", (await Fails(() => _h.Industries().DeleteAsync(item.IndustryId, default))).Code);
    }

    [Fact, UnitCase("FN-023-02", "UTCID03", "A", Pre = "Unknown industry id", Input = "delete",
        Return = "Nothing removed", Exception = "BusinessException 404 INDUSTRY_NOT_FOUND")]
    public async Task FN023_02_UTCID03_DeleteUnknown()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INDUSTRY_NOT_FOUND", (await Fails(() => _h.Industries().DeleteAsync(Guid.NewGuid(), default))).Code);
    }

    // FN-024-01 Look up, create and edit document types
    [Fact, UnitCase("FN-024-01", "UTCID01", "N", Pre = "SA", Input = "name='Dieu le hiep hoi'; forAssociation=true; requiredForAssociation=true; ACTIVE",
        Return = "Type created with code DOC_<id>, shown to associations")]
    public async Task FN024_01_UTCID01_CreateAssociationType()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.DocumentTypes().SaveAsync(null, new DocumentTypeInput { Name = "Dieu le hiep hoi", Status = ActiveStatus.ACTIVE,
            ForBusiness = false, ForAssociation = true, RequiredForAssociation = true }, default);
        Assert.StartsWith("DOC_", item.Code);
        Assert.Single(await _h.DocumentTypes().AssociationTypesAsync(default));
    }

    [Fact, UnitCase("FN-024-01", "UTCID02", "A", Pre = "SA", Input = "ACTIVE type shown to no audience",
        Return = "No type", Exception = "BusinessException 400 DOCUMENT_TYPE_AUDIENCE_REQUIRED")]
    public async Task FN024_01_UTCID02_NoAudience()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("DOCUMENT_TYPE_AUDIENCE_REQUIRED", (await Fails(() => _h.DocumentTypes().SaveAsync(null,
            new DocumentTypeInput { Name = "Giay to X", Status = ActiveStatus.ACTIVE, ForBusiness = false, ForAssociation = false }, default))).Code);
    }

    [Fact, UnitCase("FN-024-01", "UTCID03", "A", Pre = "SA", Input = "isRequired=true while status=INACTIVE",
        Return = "No type", Exception = "BusinessException 409 REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE")]
    public async Task FN024_01_UTCID03_RequiredMustBeActive()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE", (await Fails(() => _h.DocumentTypes().SaveAsync(null,
            new DocumentTypeInput { Name = "Giay phep", Status = ActiveStatus.INACTIVE, IsRequired = true }, default))).Code);
    }

    [Fact, UnitCase("FN-024-01", "UTCID04", "A", Pre = "SA", Input = "audience filter='COMPANY'",
        Return = "No list", Exception = "BusinessException 400 INVALID_DOCUMENT_AUDIENCE")]
    public async Task FN024_01_UTCID04_InvalidAudienceFilter()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_DOCUMENT_AUDIENCE", (await Fails(() => _h.DocumentTypes().ListAsync(null, null, 1, 20, default, "COMPANY"))).Code);
    }

    // FN-024-02 Delete a document type conditionally
    private RegistrationDocumentType SeedType(bool required = false, bool requiredForAssociation = false)
    {
        var item = new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "DOC_A", Name = "Giay to A", Status = ActiveStatus.ACTIVE,
            IsRequired = required, ForBusiness = true, ForAssociation = requiredForAssociation, RequiredForAssociation = requiredForAssociation, Version = 2 };
        _h.Store.Add(item);
        _h.Actor.SuperAdmin = true;
        return item;
    }

    [Fact, UnitCase("FN-024-02", "UTCID01", "N", Pre = "Optional type not used by any registration", Input = "delete version=2",
        Return = "Type removed")]
    public async Task FN024_02_UTCID01_DeleteUnused()
    {
        var item = SeedType();
        await _h.DocumentTypes().DeleteAsync(item.DocumentTypeId, new VersionCommand { Version = 2 }, default);
        Assert.Empty(_h.Store.All<RegistrationDocumentType>());
    }

    [Fact, UnitCase("FN-024-02", "UTCID02", "A", Pre = "Type required for associations", Input = "delete version=2",
        Return = "Type kept", Exception = "BusinessException 409 REQUIRED_DOCUMENT_TYPE_PROTECTED")]
    public async Task FN024_02_UTCID02_DeleteRequired()
    {
        var item = SeedType(requiredForAssociation: true);
        Assert.Equal("REQUIRED_DOCUMENT_TYPE_PROTECTED", (await Fails(() => _h.DocumentTypes().DeleteAsync(item.DocumentTypeId, new VersionCommand { Version = 2 }, default))).Code);
    }

    [Fact, UnitCase("FN-024-02", "UTCID03", "A", Pre = "A registration document uses the type", Input = "delete version=2",
        Return = "Type kept", Exception = "BusinessException 409 DOCUMENT_TYPE_IN_USE")]
    public async Task FN024_02_UTCID03_DeleteInUse()
    {
        var item = SeedType();
        _h.Store.Add(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = Guid.NewGuid(), DocumentType = "DOC_A", FileName = "a.pdf", ObjectKey = "k", ContentType = "application/pdf" });
        Assert.Equal("DOCUMENT_TYPE_IN_USE", (await Fails(() => _h.DocumentTypes().DeleteAsync(item.DocumentTypeId, new VersionCommand { Version = 2 }, default))).Code);
    }

    [Fact, UnitCase("FN-024-02", "UTCID04", "B", Pre = "Type version is 2", Input = "delete version=1 (stale)",
        Return = "Type kept", Exception = "BusinessException 409")]
    public async Task FN024_02_UTCID04_StaleVersion()
    {
        var item = SeedType();
        Assert.Equal(409, (await Fails(() => _h.DocumentTypes().DeleteAsync(item.DocumentTypeId, new VersionCommand { Version = 1 }, default))).Status);
    }
}
