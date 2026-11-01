using System.Text;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>Additional FN-020…025 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class CompanyTests
{
    private static Stream Pdf() => new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7 evidence"));
    private Task<RegistrationView> Transition(BusinessRegistration r, BusinessRegistrationStatus target, long? version = 1, bool admin = false, bool resubmit = false, string? reason = null)
        => _h.Registrations().TransitionAsync(r.RegistrationId, target, new ReviewCommand { Version = version, Reason = reason }, admin, resubmit, default);

    // FN-020-01
    [Fact, UnitCase("FN-020-01", "UTCID07", "B", Pre = "Tax ID must be exactly 10 digits", Input = "taxId=0123456789001 (13 digits)",
        Return = "Rejected", Exception = "BusinessException 400 COMPANY_TAX_ID_INVALID")]
    public void FN020_01_UTCID07_ThirteenDigitTaxId_Rejected()
        => Assert.Equal("COMPANY_TAX_ID_INVALID", Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateLegal("Cong ty A", "0123456789001")).Code);

    // FN-020-02
    [Fact, UnitCase("FN-020-02", "UTCID05", "B", Pre = "DRAFT registration", Input = "submit without version",
        Return = "Stays DRAFT", Exception = "BusinessException 400 VERSION_REQUIRED")]
    public async Task FN020_02_UTCID05_NoVersion_Rejected()
        => Assert.Equal("VERSION_REQUIRED", (await Fails(() => Transition(Draft(), BusinessRegistrationStatus.SUBMITTED, null))).Code);

    [Fact, UnitCase("FN-020-02", "UTCID06", "A", Pre = "Registration already SUBMITTED", Input = "submit again",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN020_02_UTCID06_SubmitTwice_Rejected()
        => Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Fails(() => Transition(Draft(BusinessRegistrationStatus.SUBMITTED), BusinessRegistrationStatus.SUBMITTED))).Code);

    [Fact, UnitCase("FN-020-02", "UTCID07", "N", Pre = "Registration NEED_MORE_INFO; company profile edited after the return", Input = "resubmit version=1",
        Return = "Status SUBMITTED; old decision cleared")]
    public async Task FN020_02_UTCID07_ResubmitAfterSupplement()
    {
        var registration = Draft(BusinessRegistrationStatus.NEED_MORE_INFO);
        registration.DecisionReason = "Bo sung giay phep";
        _h.Store.Add(new BusinessRegistrationHistory { HistoryId = Guid.NewGuid(), RegistrationId = registration.RegistrationId,
            FromStatus = BusinessRegistrationStatus.UNDER_REVIEW, ToStatus = BusinessRegistrationStatus.NEED_MORE_INFO, ChangedAt = _h.T0.AddDays(-1) });
        _h.Store.All<Company>().Single().UpdatedAt = _h.T0.AddHours(-1);
        var view = await Transition(registration, BusinessRegistrationStatus.SUBMITTED, resubmit: true);
        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, view.Registration.Status);
        Assert.Null(registration.DecisionReason);
    }

    [Fact, UnitCase("FN-020-02", "UTCID08", "A", Pre = "Registration still DRAFT", Input = "use the resubmit route",
        Return = "Stays DRAFT", Exception = "BusinessException 409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN020_02_UTCID08_ResubmitDraft_Rejected()
        => Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Fails(() => Transition(Draft(), BusinessRegistrationStatus.SUBMITTED, resubmit: true))).Code);

    [Fact, UnitCase("FN-020-02", "UTCID09", "A", Pre = "Applicant (not SA)", Input = "move own registration to UNDER_REVIEW",
        Return = "Stays DRAFT", Exception = "BusinessException 409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN020_02_UTCID09_ApplicantCannotStartReview()
        => Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Fails(() => Transition(Draft(), BusinessRegistrationStatus.UNDER_REVIEW))).Code);

    [Fact, UnitCase("FN-020-02", "UTCID10", "N", Pre = "DRAFT registration", Input = "submit version=1",
        Return = "History row DRAFT -> SUBMITTED recorded; SubmittedAt = T0")]
    public async Task FN020_02_UTCID10_SubmitRecordsHistory()
    {
        var registration = Draft();
        await Transition(registration, BusinessRegistrationStatus.SUBMITTED);
        Assert.Equal(_h.T0, registration.SubmittedAt);
        Assert.Contains(_h.Store.All<BusinessRegistrationHistory>(), h => h.FromStatus == BusinessRegistrationStatus.DRAFT && h.ToStatus == BusinessRegistrationStatus.SUBMITTED);
    }

    // FN-020-03
    [Fact, UnitCase("FN-020-03", "UTCID05", "A", Pre = "SA; registration SUBMITTED (not yet under review)", Input = "approve",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN020_03_UTCID05_ApproveWithoutReview_Rejected()
    {
        var registration = Draft(BusinessRegistrationStatus.SUBMITTED);
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Fails(() => Transition(registration, BusinessRegistrationStatus.APPROVED, admin: true))).Code);
    }

    [Fact, UnitCase("FN-020-03", "UTCID06", "A", Pre = "SA; registration still DRAFT", Input = "start review",
        Return = "Status DRAFT", Exception = "BusinessException 409 INVALID_REGISTRATION_TRANSITION")]
    public async Task FN020_03_UTCID06_ReviewDraft_Rejected()
    {
        var registration = Draft();
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Fails(() => Transition(registration, BusinessRegistrationStatus.UNDER_REVIEW, admin: true))).Code);
    }

    [Fact, UnitCase("FN-020-03", "UTCID07", "N", Pre = "SA; registration UNDER_REVIEW", Input = "need more info; reason='  Bo sung giay phep  '",
        Return = "NEED_MORE_INFO; reason stored trimmed")]
    public async Task FN020_03_UTCID07_NeedMoreInfo_StoresReason()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Actor.SuperAdmin = true;
        await Transition(registration, BusinessRegistrationStatus.NEED_MORE_INFO, admin: true, reason: "  Bo sung giay phep  ");
        Assert.Equal("Bo sung giay phep", registration.DecisionReason);
    }

    [Fact, UnitCase("FN-020-03", "UTCID08", "N", Pre = "SA; registration UNDER_REVIEW", Input = "approve",
        Return = "Company ACTIVE; BusinessRegistrationApproved outbox event")]
    public async Task FN020_03_UTCID08_ApproveActivatesCompany()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Actor.SuperAdmin = true;
        await Transition(registration, BusinessRegistrationStatus.APPROVED, admin: true);
        Assert.Equal(CompanyStatus.ACTIVE, _h.Store.All<Company>().Single().Status);
        Assert.Contains(_h.Store.All<OutboxMessage>(), m => m.EventType == "BusinessRegistrationApproved");
    }

    [Fact, UnitCase("FN-020-03", "UTCID09", "A", Pre = "SA; company already ACTIVE", Input = "approve registration",
        Return = "Not approved", Exception = "BusinessException 409 INVALID_COMPANY_STATE")]
    public async Task FN020_03_UTCID09_ApproveActiveCompany_Rejected()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Store.All<Company>().Single().Status = CompanyStatus.ACTIVE;
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_COMPANY_STATE", (await Fails(() => Transition(registration, BusinessRegistrationStatus.APPROVED, admin: true))).Code);
    }

    [Fact, UnitCase("FN-020-03", "UTCID10", "B", Pre = "SA; registration version 1", Input = "approve version=2 (stale)",
        Return = "Status UNDER_REVIEW", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN020_03_UTCID10_ApproveStale_Rejected()
    {
        var registration = Draft(BusinessRegistrationStatus.UNDER_REVIEW);
        _h.Actor.SuperAdmin = true;
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => Transition(registration, BusinessRegistrationStatus.APPROVED, 2, admin: true))).Code);
    }

    // FN-021-01
    [Fact, UnitCase("FN-021-01", "UTCID05", "B", Pre = "Description max 4000 characters", Input = "description of 4001 characters",
        Return = "Rejected", Exception = "BusinessException 400")]
    public void FN021_01_UTCID05_DescriptionTooLong()
        => Assert.Equal(400, Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateFree(new string('D', 4001), null)).Status);

    // FN-021-03
    [Fact, UnitCase("FN-021-03", "UTCID05", "A", Pre = "Company has no description", Input = "showDescription=true",
        Return = "Settings unchanged", Exception = "BusinessException 400 PUBLIC_PROFILE_FIELD_EMPTY")]
    public async Task FN021_03_UTCID05_ShowEmptyDescription_Rejected()
    {
        var company = _h.ApprovedCompany();
        company.Description = null;
        Assert.Equal("PUBLIC_PROFILE_FIELD_EMPTY", (await Fails(() => _h.Profiles().UpdatePublicSettingsAsync(company.CompanyId, Settings(email: false), default))).Code);
    }

    [Fact, UnitCase("FN-021-03", "UTCID06", "B", Pre = "Company version 3", Input = "settings with version=2 (stale)",
        Return = "Settings unchanged", Exception = "BusinessException 409")]
    public async Task FN021_03_UTCID06_StaleVersion_Rejected()
    {
        var company = _h.ApprovedCompany();
        Assert.Equal(409, (await Fails(() => _h.Profiles().UpdatePublicSettingsAsync(company.CompanyId, StaleSettings(), default))).Status);
    }

    [Fact, UnitCase("FN-021-03", "UTCID07", "A", Pre = "Actor does not own the company", Input = "update public settings",
        Return = "Settings unchanged", Exception = "BusinessException 403")]
    public async Task FN021_03_UTCID07_NotOwner_Forbidden()
    {
        var company = _h.ApprovedCompany(owned: false);
        Assert.Equal(403, (await Fails(() => _h.Profiles().UpdatePublicSettingsAsync(company.CompanyId, Settings(email: true), default))).Status);
    }

    [Fact, UnitCase("FN-021-03", "UTCID08", "A", Pre = "No company with this id", Input = "guest views public profile",
        Return = "No data", Exception = "BusinessException 404")]
    public async Task FN021_03_UTCID08_UnknownCompany_NotFound()
        => Assert.Equal(404, (await Fails(() => _h.Profiles().PublicAsync(Guid.NewGuid(), default))).Status);

    private static PublicProfileSettingsInput StaleSettings() => new()
    { ShowDescription = true, ShowFoundedDate = true, ShowEmail = true, ShowPhone = false, ShowAddress = false, Version = 2 };

    // FN-022-02
    [Fact, UnitCase("FN-022-02", "UTCID05", "A", Pre = "SA; company already SUSPENDED", Input = "suspend again",
        Return = "Status SUSPENDED", Exception = "BusinessException 409 INVALID_COMPANY_TRANSITION")]
    public async Task FN022_02_UTCID05_SuspendSuspended_Rejected()
    {
        var company = _h.ApprovedCompany(owned: false, status: CompanyStatus.SUSPENDED);
        _h.Actor.SuperAdmin = true;
        Assert.Equal("INVALID_COMPANY_TRANSITION", (await Fails(() => _h.Suspensions().SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "Vi pham", Version = 3 }, default))).Code);
    }

    // FN-023-01
    private Task<VerificationCaseView> Change(Company company, ChangeRequestInput input) => _h.Verifications().CreateChangeRequestAsync(company.CompanyId, input, default);

    [Fact, UnitCase("FN-023-01", "UTCID06", "B", Pre = "Reason min 10 characters", Input = "reason='Doi so 123' (9 chars)",
        Return = "No case", Exception = "BusinessException 400 CHANGE_REQUEST_REASON_REQUIRED")]
    public async Task FN023_01_UTCID06_ReasonTooShort()
        => Assert.Equal("CHANGE_REQUEST_REASON_REQUIRED", (await Fails(() => Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Doi so 12", Phone = "0987654321" }))).Code);

    [Fact, UnitCase("FN-023-01", "UTCID07", "B", Pre = "Reason min 10 characters", Input = "reason of exactly 10 characters",
        Return = "Case AWAITING_OWNER")]
    public async Task FN023_01_UTCID07_ReasonAtMinimum()
        => Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, (await Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Doi so 123", Phone = "0987654321" })).Case.Status);

    [Fact, UnitCase("FN-023-01", "UTCID08", "A", Pre = "Owner of ACTIVE company", Input = "address equal to the current address",
        Return = "No case", Exception = "BusinessException 400 CHANGE_REQUEST_EMPTY")]
    public async Task FN023_01_UTCID08_NoRealChange()
        => Assert.Equal("CHANGE_REQUEST_EMPTY", (await Fails(() => Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Cap nhat dia chi", Address = "12 Le Loi, Quan 1" }))).Code);

    [Fact, UnitCase("FN-023-01", "UTCID09", "A", Pre = "Company SUSPENDED", Input = "create change request",
        Return = "No case", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN023_01_UTCID09_SuspendedCompany()
        => Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => Change(_h.ApprovedCompany(status: CompanyStatus.SUSPENDED), new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" }))).Code);

    [Fact, UnitCase("FN-023-01", "UTCID10", "A", Pre = "Tax ID 0398765432 belongs to another company", Input = "taxId=0398765432",
        Return = "No case", Exception = "BusinessException 409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN023_01_UTCID10_TaxIdInUse()
    {
        var mine = _h.ApprovedCompany();
        _h.Store.Add(new Company { CompanyId = Guid.NewGuid(), TaxId = "0398765432", LegalName = "Cong ty khac", DisplayName = "Khac", Status = CompanyStatus.ACTIVE });
        Assert.Equal("COMPANY_TAX_ID_IN_USE", (await Fails(() => Change(mine, new ChangeRequestInput { Reason = "Doi ma so thue", TaxId = "0398765432" }))).Code);
    }

    [Fact, UnitCase("FN-023-01", "UTCID11", "A", Pre = "Owner of ACTIVE company", Input = "taxId='12AB' (invalid)",
        Return = "No case", Exception = "BusinessException COMPANY_TAX_ID_INVALID")]
    public async Task FN023_01_UTCID11_InvalidTaxId()
        => Assert.Equal("COMPANY_TAX_ID_INVALID", (await Fails(() => Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Doi ma so thue", TaxId = "12AB" }))).Code);

    [Fact, UnitCase("FN-023-01", "UTCID12", "A", Pre = "Owner of ACTIVE company", Input = "email='not-an-email'",
        Return = "No case", Exception = "BusinessException 400")]
    public async Task FN023_01_UTCID12_InvalidEmail()
        => Assert.Equal(400, (await Fails(() => Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Doi email lien he", Email = "not-an-email" }))).Status);

    [Fact, UnitCase("FN-023-01", "UTCID13", "N", Pre = "Change request proposes only a new display name", Input = "submit without documents",
        Return = "Case SUBMITTED (no legal document needed)")]
    public async Task FN023_01_UTCID13_DisplayNameChange_Submits()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        Assert.Equal(VerificationCaseStatus.SUBMITTED, (await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-01", "UTCID14", "A", Pre = "Change request proposes a new founded date", Input = "submit without documents",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 400 LEGAL_CHANGE_DOCUMENT_REQUIRED")]
    public async Task FN023_01_UTCID14_FoundedDateChangeNeedsDocument()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Dieu chinh ngay thanh lap", FoundedDate = new DateOnly(2019, 6, 1) });
        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-023-01", "UTCID15", "B", Pre = "Change request version N", Input = "submit with version N+1 (stale)",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 409")]
    public async Task FN023_01_UTCID15_SubmitStale()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        Assert.Equal(409, (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version + 1 }, default))).Status);
    }

    [Fact, UnitCase("FN-023-01", "UTCID16", "N", Pre = "Owner of ACTIVE company", Input = "phone='  0987654321  '",
        Return = "Proposed phone stored trimmed: 0987654321")]
    public async Task FN023_01_UTCID16_PhoneTrimmed()
        => Assert.Equal("0987654321", (await Change(_h.ApprovedCompany(), new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "  0987654321  " })).Case.ProposedPhone);

    [Fact, UnitCase("FN-023-01", "UTCID17", "A", Pre = "Actor does not own the company", Input = "create change request",
        Return = "No case", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN023_01_UTCID17_NotOwner()
        => Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => Change(_h.ApprovedCompany(owned: false), new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" }))).Code);

    // FN-023-02
    [Fact, UnitCase("FN-023-02", "UTCID05", "B", Pre = "Due days 1–90", Input = "dueDays=0",
        Return = "No case", Exception = "BusinessException 400 VERIFICATION_DUE_DAYS_INVALID")]
    public async Task FN023_02_UTCID05_DueDaysZero()
        => Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", (await Fails(() => _h.Verifications().OpenReverificationAsync(VerifiableCompany().CompanyId, Reverify(days: 0), default))).Code);

    [Fact, UnitCase("FN-023-02", "UTCID06", "A", Pre = "SA", Input = "severity missing",
        Return = "No case", Exception = "BusinessException 400 VERIFICATION_SEVERITY_REQUIRED")]
    public async Task FN023_02_UTCID06_NoSeverity()
        => Assert.Equal("VERIFICATION_SEVERITY_REQUIRED", (await Fails(() => _h.Verifications().OpenReverificationAsync(VerifiableCompany().CompanyId,
            new ReverificationInput { Reason = "Cap nhat giay phep kinh doanh moi", DocumentTypes = ["BUSINESS_LICENSE"], DueDays = 14 }, default))).Code);

    [Fact, UnitCase("FN-023-02", "UTCID07", "A", Pre = "Reverification already open", Input = "open another reverification",
        Return = "No second case", Exception = "BusinessException 409 VERIFICATION_CASE_ALREADY_OPEN")]
    public async Task FN023_02_UTCID07_AlreadyOpen()
    {
        var company = VerifiableCompany();
        await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        Assert.Equal("VERIFICATION_CASE_ALREADY_OPEN", (await Fails(() => _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default))).Code);
    }

    [Fact, UnitCase("FN-023-02", "UTCID08", "A", Pre = "Actor is not Super Admin", Input = "open reverification",
        Return = "No case", Exception = "BusinessException 403 SUPER_ADMIN_REQUIRED")]
    public async Task FN023_02_UTCID08_NotSuperAdmin()
    {
        var company = VerifiableCompany();
        _h.Actor.SuperAdmin = false;
        Assert.Equal("SUPER_ADMIN_REQUIRED", (await Fails(() => _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default))).Code);
    }

    // FN-023-03
    private async Task<(Company Company, VerificationCaseView View)> OwnerReverification()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        _h.Actor.SuperAdmin = false; _h.Actor.Company = company.CompanyId;
        return (company, view);
    }
    private Task<CompanyVerificationDocument> Upload(Company company, Guid caseId, long version, string type = "BUSINESS_LICENSE", string name = "gpkd.pdf")
        => _h.Verifications().UploadAsync(company.CompanyId, caseId, version, type, name, "application/pdf", Pdf(), default);
    private long CaseVersion(Guid caseId) => _h.Store.All<CompanyVerificationCase>().Single(c => c.CaseId == caseId).Version;

    [Fact, UnitCase("FN-023-03", "UTCID05", "N", Pre = "Reverification requires BUSINESS_LICENSE", Input = "upload gpkd.pdf then submit",
        Return = "Case SUBMITTED")]
    public async Task FN023_03_UTCID05_SupplementAndSubmit()
    {
        var (company, view) = await OwnerReverification();
        await Upload(company, view.Case.CaseId, view.Case.Version);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, (await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-03", "UTCID06", "A", Pre = "Reverification requests BUSINESS_LICENSE only", Input = "upload type TAX_CERT",
        Return = "Nothing stored", Exception = "BusinessException 409 DOCUMENT_TYPE_NOT_REQUESTED")]
    public async Task FN023_03_UTCID06_TypeNotRequested()
    {
        var (company, view) = await OwnerReverification();
        _h.Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "TAX_CERT", Name = "Chung nhan thue", Status = ActiveStatus.ACTIVE, ForBusiness = true });
        Assert.Equal("DOCUMENT_TYPE_NOT_REQUESTED", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version, "TAX_CERT"))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID07", "A", Pre = "BUSINESS_LICENSE already uploaded this round", Input = "upload BUSINESS_LICENSE again",
        Return = "Second file refused", Exception = "BusinessException 409 DOCUMENT_TYPE_ALREADY_UPLOADED")]
    public async Task FN023_03_UTCID07_DuplicateType()
    {
        var (company, view) = await OwnerReverification();
        await Upload(company, view.Case.CaseId, view.Case.Version);
        Assert.Equal("DOCUMENT_TYPE_ALREADY_UPLOADED", (await Fails(() => Upload(company, view.Case.CaseId, CaseVersion(view.Case.CaseId)))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID08", "A", Pre = "Owner reverification open", Input = "fileName='   '",
        Return = "Nothing stored", Exception = "BusinessException 400 INVALID_DOCUMENT_METADATA")]
    public async Task FN023_03_UTCID08_BlankFileName()
    {
        var (company, view) = await OwnerReverification();
        Assert.Equal("INVALID_DOCUMENT_METADATA", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version, name: "   "))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID09", "B", Pre = "File name max 255 characters", Input = "fileName of 256 characters",
        Return = "Nothing stored", Exception = "BusinessException 400 INVALID_DOCUMENT_METADATA")]
    public async Task FN023_03_UTCID09_FileNameTooLong()
    {
        var (company, view) = await OwnerReverification();
        Assert.Equal("INVALID_DOCUMENT_METADATA", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version, name: new string('f', 252) + ".pdf"))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID10", "A", Pre = "Type OLD_TYPE is INACTIVE", Input = "upload OLD_TYPE",
        Return = "Nothing stored", Exception = "BusinessException 409 DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN023_03_UTCID10_InactiveType()
    {
        var (company, view) = await OwnerReverification();
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version, "OLD_TYPE"))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID11", "N", Pre = "Change request SUBMITTED", Input = "owner recalls it",
        Return = "Back to AWAITING_OWNER")]
    public async Task FN023_03_UTCID11_RecallSubmitted()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        await service.SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, (await service.RecallAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-03", "UTCID12", "A", Pre = "Change request still AWAITING_OWNER", Input = "recall",
        Return = "Status unchanged", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_03_UTCID12_RecallUnsubmitted()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().RecallAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID13", "N", Pre = "Change request AWAITING_OWNER (phone change)", Input = "update: display name ABC Group instead",
        Return = "Proposal replaced: display name set, phone cleared")]
    public async Task FN023_03_UTCID13_UpdateProposal()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" });
        var updated = await _h.Verifications().UpdateChangeRequestAsync(company.CompanyId, view.Case.CaseId,
            new ChangeRequestUpdateInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group", Version = view.Case.Version }, default);
        Assert.Equal("ABC Group", updated.Case.ProposedDisplayName);
        Assert.Null(updated.Case.ProposedPhone);
    }

    [Fact, UnitCase("FN-023-03", "UTCID14", "A", Pre = "Case is a platform reverification", Input = "owner edits it as a change request",
        Return = "Unchanged", Exception = "BusinessException 409 VERIFICATION_CASE_NOT_EDITABLE")]
    public async Task FN023_03_UTCID14_UpdateReverification_Rejected()
    {
        var (company, view) = await OwnerReverification();
        Assert.Equal("VERIFICATION_CASE_NOT_EDITABLE", (await Fails(() => _h.Verifications().UpdateChangeRequestAsync(company.CompanyId, view.Case.CaseId,
            new ChangeRequestUpdateInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group", Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID15", "B", Pre = "Change request version N", Input = "cancel with version N+1",
        Return = "Status unchanged", Exception = "BusinessException 409")]
    public async Task FN023_03_UTCID15_CancelStale()
    {
        var company = _h.ApprovedCompany();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" });
        Assert.Equal(409, (await Fails(() => _h.Verifications().CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version + 1 }, default))).Status);
    }

    [Fact, UnitCase("FN-023-03", "UTCID16", "A", Pre = "Change request already CANCELLED", Input = "cancel again",
        Return = "Status CANCELLED", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_03_UTCID16_CancelTwice()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi so dien thoai", Phone = "0987654321" });
        await service.CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => service.CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID17", "N", Pre = "Change request SUBMITTED", Input = "owner cancels before the platform decides",
        Return = "Case CANCELLED")]
    public async Task FN023_03_UTCID17_CancelSubmitted()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Verifications();
        var view = await Change(company, new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        await service.SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal(VerificationCaseStatus.CANCELLED, (await service.CancelAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-03", "UTCID18", "A", Pre = "Case id unknown", Input = "owner cancels",
        Return = "No data", Exception = "BusinessException 404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN023_03_UTCID18_CancelUnknown()
    {
        var company = _h.ApprovedCompany();
        Assert.Equal("VERIFICATION_CASE_NOT_FOUND", (await Fails(() => _h.Verifications().CancelAsync(company.CompanyId, Guid.NewGuid(), new VersionCommand { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID19", "B", Pre = "Reverification AWAITING_OWNER due exactly at T0", Input = "Overdue(case, T0)",
        Return = "true; a SUBMITTED case is never overdue")]
    public void FN023_03_UTCID19_OverdueBoundary()
    {
        Assert.True(CompanyVerificationRules.Overdue(new CompanyVerificationCase { Status = VerificationCaseStatus.AWAITING_OWNER, DueAt = _h.T0 }, _h.T0));
        Assert.False(CompanyVerificationRules.Overdue(new CompanyVerificationCase { Status = VerificationCaseStatus.SUBMITTED, DueAt = _h.T0.AddDays(-1) }, _h.T0));
    }

    [Fact, UnitCase("FN-023-03", "UTCID20", "N", Pre = "Company SUSPENDED by a reverification", Input = "owner uploads and submits",
        Return = "Case SUBMITTED (suspended owner can still answer)")]
    public async Task FN023_03_UTCID20_SuspendedOwnerCanAnswer()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(severity: VerificationSeverity.SUSPEND), default);
        _h.Actor.SuperAdmin = false; _h.Actor.Company = company.CompanyId;
        await Upload(company, view.Case.CaseId, view.Case.Version);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, (await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default)).Case.Status);
    }

    // FN-023-04
    private async Task<(Company Company, Guid CaseId)> SubmittedReverification(VerificationSeverity severity = VerificationSeverity.NOTICE)
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(severity: severity), default);
        _h.Actor.SuperAdmin = false; _h.Actor.Company = company.CompanyId;
        await Upload(company, view.Case.CaseId, view.Case.Version);
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default);
        _h.Actor.SuperAdmin = true;
        return (company, view.Case.CaseId);
    }
    private VerificationDecisionInput Decision(Guid caseId, string? reason = null, bool suspend = false) => new() { Version = CaseVersion(caseId), Reason = reason, Suspend = suspend };

    [Fact, UnitCase("FN-023-04", "UTCID05", "N", Pre = "SA; change request SUBMITTED", Input = "start review",
        Return = "Case UNDER_REVIEW")]
    public async Task FN023_04_UTCID05_StartReview()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal(VerificationCaseStatus.UNDER_REVIEW, (await _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) }, default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID06", "A", Pre = "SA; case UNDER_REVIEW", Input = "start review again",
        Return = "Status unchanged", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_04_UTCID06_StartReviewTwice()
    {
        var (_, caseId) = await SubmittedChange();
        await _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) }, default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID07", "N", Pre = "SA; change request UNDER_REVIEW", Input = "approve",
        Return = "APPROVED; phone applied; history PHONE recorded")]
    public async Task FN023_04_UTCID07_ApproveFromReview()
    {
        var (company, caseId) = await SubmittedChange();
        await _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) }, default);
        await _h.Verifications().ApproveAsync(caseId, Decision(caseId), default);
        Assert.Equal("0987654321", company.Phone);
        Assert.Contains(_h.Store.All<CompanyProfileChange>(), c => c.Field == "PHONE");
    }

    [Fact, UnitCase("FN-023-04", "UTCID08", "B", Pre = "SA; case version N", Input = "approve with version N-1",
        Return = "Status SUBMITTED", Exception = "BusinessException 409")]
    public async Task FN023_04_UTCID08_ApproveStale()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal(409, (await Fails(() => _h.Verifications().ApproveAsync(caseId, new VerificationDecisionInput { Version = CaseVersion(caseId) - 1 }, default))).Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID09", "A", Pre = "Case SUBMITTED; actor is the owner", Input = "approve",
        Return = "Status SUBMITTED", Exception = "BusinessException 403 SUPER_ADMIN_REQUIRED")]
    public async Task FN023_04_UTCID09_OwnerCannotApprove()
    {
        var (_, caseId) = await SubmittedChange();
        _h.Actor.SuperAdmin = false;
        Assert.Equal("SUPER_ADMIN_REQUIRED", (await Fails(() => _h.Verifications().ApproveAsync(caseId, Decision(caseId), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID10", "B", Pre = "Approval note max 2000 characters", Input = "note of 2001 characters",
        Return = "Status SUBMITTED", Exception = "BusinessException 400 VERIFICATION_REASON_INVALID")]
    public async Task FN023_04_UTCID10_ApproveNoteTooLong()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("VERIFICATION_REASON_INVALID", (await Fails(() => _h.Verifications().ApproveAsync(caseId, Decision(caseId, new string('n', 2001)), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID11", "A", Pre = "Case id unknown", Input = "approve",
        Return = "No data", Exception = "BusinessException 404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN023_04_UTCID11_ApproveUnknown()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("VERIFICATION_CASE_NOT_FOUND", (await Fails(() => _h.Verifications().ApproveAsync(Guid.NewGuid(), new VerificationDecisionInput { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID12", "N", Pre = "SA; change request SUBMITTED", Input = "reject; reason='Giay to khong hop le'",
        Return = "REJECTED; company phone unchanged")]
    public async Task FN023_04_UTCID12_Reject()
    {
        var (company, caseId) = await SubmittedChange();
        Assert.Equal(VerificationCaseStatus.REJECTED, (await _h.Verifications().RejectAsync(caseId, Decision(caseId, "Giay to khong hop le"), default)).Case.Status);
        Assert.Equal("0901234567", company.Phone);
    }

    [Fact, UnitCase("FN-023-04", "UTCID13", "B", Pre = "Reject reason min 5 characters", Input = "reason='Sai' (3 chars)",
        Return = "Status SUBMITTED", Exception = "BusinessException 400 VERIFICATION_REASON_REQUIRED")]
    public async Task FN023_04_UTCID13_RejectShortReason()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("VERIFICATION_REASON_REQUIRED", (await Fails(() => _h.Verifications().RejectAsync(caseId, Decision(caseId, "Sai"), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID14", "A", Pre = "Case APPROVED", Input = "reject",
        Return = "Status APPROVED", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_04_UTCID14_RejectApproved()
    {
        var (_, caseId) = await SubmittedChange();
        await _h.Verifications().ApproveAsync(caseId, Decision(caseId), default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().RejectAsync(caseId, Decision(caseId, "Khong hop le"), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID15", "B", Pre = "More-info due days 1–90", Input = "dueDays=0",
        Return = "Status SUBMITTED", Exception = "BusinessException 400 VERIFICATION_DUE_DAYS_INVALID")]
    public async Task FN023_04_UTCID15_MoreInfoDueDaysZero()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", (await Fails(() => _h.Verifications().RequestMoreInfoAsync(caseId,
            new VerificationMoreInfoInput { Reason = "Bo sung giay to", DueDays = 0, Version = CaseVersion(caseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID16", "N", Pre = "SA; reverification SUBMITTED", Input = "request more info; dueDays=7",
        Return = "AWAITING_OWNER; new due date T0+7d")]
    public async Task FN023_04_UTCID16_MoreInfoRestartsDueDate()
    {
        var (_, caseId) = await SubmittedReverification();
        var view = await _h.Verifications().RequestMoreInfoAsync(caseId, new VerificationMoreInfoInput { Reason = "Ban scan bi mo", DueDays = 7, Version = CaseVersion(caseId) }, default);
        Assert.Equal(_h.T0.AddDays(7), view.Case.DueAt);
    }

    [Fact, UnitCase("FN-023-04", "UTCID17", "N", Pre = "SA; company suspended by a reverification that is SUBMITTED", Input = "approve",
        Return = "APPROVED; company restored to ACTIVE")]
    public async Task FN023_04_UTCID17_ApproveRestoresCompany()
    {
        var (company, caseId) = await SubmittedReverification(VerificationSeverity.SUSPEND);
        await _h.Verifications().ApproveAsync(caseId, Decision(caseId), default);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID18", "N", Pre = "SA; reverification of an ACTIVE company SUBMITTED", Input = "reject with suspend=true",
        Return = "REJECTED; company SUSPENDED")]
    public async Task FN023_04_UTCID18_RejectAndSuspend()
    {
        var (company, caseId) = await SubmittedReverification();
        await _h.Verifications().RejectAsync(caseId, Decision(caseId, "Giay phep het han", suspend: true), default);
        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID19", "N", Pre = "SA; own reverification open", Input = "withdraw; reason='Mo nham yeu cau'",
        Return = "Case CANCELLED")]
    public async Task FN023_04_UTCID19_WithdrawReverification()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        Assert.Equal(VerificationCaseStatus.CANCELLED, (await _h.Verifications().WithdrawAsync(view.Case.CaseId, Decision(view.Case.CaseId, "Mo nham yeu cau"), default)).Case.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID20", "A", Pre = "Case is the owner's change request", Input = "SA withdraws it",
        Return = "Status unchanged", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_04_UTCID20_WithdrawChangeRequest()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().WithdrawAsync(caseId, Decision(caseId, "Khong can nua"), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID21", "A", Pre = "Case APPROVED", Input = "request more info",
        Return = "Status APPROVED", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_04_UTCID21_MoreInfoOnApproved()
    {
        var (_, caseId) = await SubmittedChange();
        await _h.Verifications().ApproveAsync(caseId, Decision(caseId), default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().RequestMoreInfoAsync(caseId,
            new VerificationMoreInfoInput { Reason = "Bo sung giay to", Version = CaseVersion(caseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID22", "B", Pre = "More-info due days 1–90", Input = "dueDays=91",
        Return = "Status SUBMITTED", Exception = "BusinessException 400 VERIFICATION_DUE_DAYS_INVALID")]
    public async Task FN023_04_UTCID22_MoreInfoDueDays91()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", (await Fails(() => _h.Verifications().RequestMoreInfoAsync(caseId,
            new VerificationMoreInfoInput { Reason = "Bo sung giay to", DueDays = 91, Version = CaseVersion(caseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID23", "N", Pre = "SA; change request SUBMITTED", Input = "approve with note 'Hop le'",
        Return = "Decision note stored; DecidedAt=T0")]
    public async Task FN023_04_UTCID23_ApproveWithNote()
    {
        var (_, caseId) = await SubmittedChange();
        var view = await _h.Verifications().ApproveAsync(caseId, Decision(caseId, "Hop le"), default);
        Assert.Equal("Hop le", view.Case.DecisionReason);
        Assert.Equal(_h.T0, view.Case.DecidedAt);
    }

    // FN-024-02
    [Fact, UnitCase("FN-024-02", "UTCID04", "A", Pre = "Actor is not Super Admin", Input = "delete industry",
        Return = "Industry kept", Exception = "BusinessException 403")]
    public async Task FN024_02_UTCID04_NotSuperAdmin()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_Y", Name = "Y", Status = ActiveStatus.ACTIVE }, default);
        _h.Actor.SuperAdmin = false;
        Assert.Equal(403, (await Fails(() => _h.Industries().DeleteAsync(item.IndustryId, default))).Status);
        Assert.Single(_h.Store.All<Industry>());
    }

    [Fact, UnitCase("FN-024-02", "UTCID05", "N", Pre = "SA; INACTIVE industry not used", Input = "delete",
        Return = "Industry removed")]
    public async Task FN024_02_UTCID05_DeleteInactive()
    {
        _h.Actor.SuperAdmin = true;
        var item = await _h.Industries().SaveAsync(null, new IndustryCatalogInput { Code = "IND_OLD", Name = "Cu", Status = ActiveStatus.INACTIVE }, default);
        await _h.Industries().DeleteAsync(item.IndustryId, default);
        Assert.Empty(_h.Store.All<Industry>());
    }

    // FN-025-01
    [Fact, UnitCase("FN-025-01", "UTCID05", "A", Pre = "SA", Input = "name='   '",
        Return = "No type", Exception = "BusinessException 400")]
    public async Task FN025_01_UTCID05_BlankName()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal(400, (await Fails(() => _h.DocumentTypes().SaveAsync(null, new DocumentTypeInput { Name = "   ", Status = ActiveStatus.ACTIVE, ForBusiness = true }, default))).Status);
    }
    // FN-023-03 (more)
    private async Task<(Company Company, VerificationCaseView View)> OwnerChange(ChangeRequestInput? input = null)
    {
        var company = _h.ApprovedCompany();
        _h.Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_LICENSE", Name = "Giay phep kinh doanh", Status = ActiveStatus.ACTIVE, ForBusiness = true });
        return (company, await Change(company, input ?? new ChangeRequestInput { Reason = "Doi ten phap ly cong ty", LegalName = "Cong ty CP ABC" }));
    }

    [Fact, UnitCase("FN-023-03", "UTCID21", "N", Pre = "Legal-name change request AWAITING_OWNER", Input = "upload gpkd.pdf then submit",
        Return = "Case SUBMITTED with 1 document")]
    public async Task FN023_03_UTCID21_LegalChangeWithDocument()
    {
        var (company, view) = await OwnerChange();
        await Upload(company, view.Case.CaseId, view.Case.Version);
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default);
        Assert.Single(_h.Store.All<CompanyVerificationDocument>());
        Assert.Equal(VerificationCaseStatus.SUBMITTED, _h.Store.All<CompanyVerificationCase>().Single().Status);
    }

    [Fact, UnitCase("FN-023-03", "UTCID22", "A", Pre = "Change request already SUBMITTED", Input = "upload another file",
        Return = "Nothing stored", Exception = "BusinessException 409 VERIFICATION_CASE_NOT_EDITABLE")]
    public async Task FN023_03_UTCID22_UploadAfterSubmit()
    {
        var (company, view) = await OwnerChange(new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal("VERIFICATION_CASE_NOT_EDITABLE", (await Fails(() => Upload(company, view.Case.CaseId, CaseVersion(view.Case.CaseId)))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID23", "B", Pre = "Document type code max 80 characters", Input = "documentType of 81 characters",
        Return = "Nothing stored", Exception = "BusinessException 400 INVALID_DOCUMENT_METADATA")]
    public async Task FN023_03_UTCID23_TypeCodeTooLong()
    {
        var (company, view) = await OwnerChange();
        Assert.Equal("INVALID_DOCUMENT_METADATA", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version, new string('T', 81)))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID24", "B", Pre = "Change request version N", Input = "upload with version N+1",
        Return = "Nothing stored", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN023_03_UTCID24_UploadStale()
    {
        var (company, view) = await OwnerChange();
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => Upload(company, view.Case.CaseId, view.Case.Version + 1))).Code);
        Assert.Empty(_h.Store.All<CompanyVerificationDocument>());
    }

    [Fact, UnitCase("FN-023-03", "UTCID25", "A", Pre = "Case belongs to another company", Input = "owner uploads to it",
        Return = "Nothing stored", Exception = "BusinessException 404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN023_03_UTCID25_UploadUnknownCase()
    {
        var (company, _) = await OwnerChange();
        Assert.Equal("VERIFICATION_CASE_NOT_FOUND", (await Fails(() => Upload(company, Guid.NewGuid(), 1))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID26", "A", Pre = "Change request AWAITING_OWNER; company then SUSPENDED", Input = "submit",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN023_03_UTCID26_SubmitWhileSuspended()
    {
        var (company, view) = await OwnerChange(new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        company.Status = CompanyStatus.SUSPENDED;
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID27", "A", Pre = "Change request already SUBMITTED", Input = "submit again",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_03_UTCID27_SubmitTwice()
    {
        var (company, view) = await OwnerChange(new ChangeRequestInput { Reason = "Doi ten hien thi", DisplayName = "ABC Group" });
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID28", "A", Pre = "Proposed tax id 0398765432 taken by another company after the request was created", Input = "submit",
        Return = "Stays AWAITING_OWNER", Exception = "BusinessException 409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN023_03_UTCID28_SubmitTaxIdTakenMeanwhile()
    {
        var (company, view) = await OwnerChange(new ChangeRequestInput { Reason = "Doi ma so thue moi", TaxId = "0398765432" });
        _h.Store.Add(new Company { CompanyId = Guid.NewGuid(), TaxId = "0398765432", LegalName = "Cong ty khac", DisplayName = "Khac", Status = CompanyStatus.ACTIVE });
        Assert.Equal("COMPANY_TAX_ID_IN_USE", (await Fails(() => _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-023-03", "UTCID29", "A", Pre = "Case is a platform reverification", Input = "owner recalls it",
        Return = "Status unchanged", Exception = "BusinessException 409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN023_03_UTCID29_RecallReverification()
    {
        var (company, view) = await OwnerReverification();
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Fails(() => _h.Verifications().RecallAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = view.Case.Version }, default))).Code);
    }

    // FN-023-04 (more)
    [Fact, UnitCase("FN-023-04", "UTCID24", "B", Pre = "SA; case version N", Input = "start review with version N+1",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN023_04_UTCID24_StartReviewStale()
    {
        var (_, caseId) = await SubmittedChange();
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) + 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID25", "A", Pre = "Case id unknown", Input = "start review",
        Return = "No data", Exception = "BusinessException 404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN023_04_UTCID25_StartReviewUnknown()
    {
        _h.Actor.SuperAdmin = true;
        Assert.Equal("VERIFICATION_CASE_NOT_FOUND", (await Fails(() => _h.Verifications().StartReviewAsync(Guid.NewGuid(), new VersionCommand { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID26", "N", Pre = "SA; NOTICE reverification SUBMITTED", Input = "reject without suspend",
        Return = "REJECTED; company stays ACTIVE")]
    public async Task FN023_04_UTCID26_RejectWithoutSuspend()
    {
        var (company, caseId) = await SubmittedReverification();
        await _h.Verifications().RejectAsync(caseId, Decision(caseId, "Giay phep chua cap nhat"), default);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID27", "A", Pre = "Proposed tax id taken by another company before approval", Input = "approve",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN023_04_UTCID27_ApproveTaxIdTaken()
    {
        var (company, view) = await OwnerChange(new ChangeRequestInput { Reason = "Doi ma so thue moi", TaxId = "0398765432" });
        await Upload(company, view.Case.CaseId, view.Case.Version);
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default);
        _h.Store.Add(new Company { CompanyId = Guid.NewGuid(), TaxId = "0398765432", LegalName = "Cong ty khac", DisplayName = "Khac", Status = CompanyStatus.ACTIVE });
        _h.Actor.SuperAdmin = true;
        Assert.Equal("COMPANY_TAX_ID_IN_USE", (await Fails(() => _h.Verifications().ApproveAsync(view.Case.CaseId, Decision(view.Case.CaseId), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID28", "N", Pre = "SA; legal-name change SUBMITTED with document", Input = "approve",
        Return = "Company legal name = 'Cong ty CP ABC'")]
    public async Task FN023_04_UTCID28_ApproveLegalName()
    {
        var (company, view) = await OwnerChange();
        await Upload(company, view.Case.CaseId, view.Case.Version);
        await _h.Verifications().SubmitAsync(company.CompanyId, view.Case.CaseId, new VersionCommand { Version = CaseVersion(view.Case.CaseId) }, default);
        _h.Actor.SuperAdmin = true;
        await _h.Verifications().ApproveAsync(view.Case.CaseId, Decision(view.Case.CaseId), default);
        Assert.Equal("Cong ty CP ABC", company.LegalName);
    }

    [Fact, UnitCase("FN-023-04", "UTCID29", "A", Pre = "Change request SUBMITTED; company DEACTIVATED", Input = "approve",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 INVALID_COMPANY_STATE")]
    public async Task FN023_04_UTCID29_ApproveDeactivatedCompany()
    {
        var (company, caseId) = await SubmittedChange();
        company.Status = CompanyStatus.DEACTIVATED;
        Assert.Equal("INVALID_COMPANY_STATE", (await Fails(() => _h.Verifications().ApproveAsync(caseId, Decision(caseId), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID30", "B", Pre = "Withdraw reason min 5 characters", Input = "reason='Sai' (3 chars)",
        Return = "Status unchanged", Exception = "BusinessException 400 VERIFICATION_REASON_REQUIRED")]
    public async Task FN023_04_UTCID30_WithdrawShortReason()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(), default);
        Assert.Equal("VERIFICATION_REASON_REQUIRED", (await Fails(() => _h.Verifications().WithdrawAsync(view.Case.CaseId, Decision(view.Case.CaseId, "Sai"), default))).Code);
    }

    [Fact, UnitCase("FN-023-04", "UTCID31", "N", Pre = "SA; company suspended by an open reverification", Input = "withdraw the reverification",
        Return = "CANCELLED; company restored to ACTIVE")]
    public async Task FN023_04_UTCID31_WithdrawRestoresCompany()
    {
        var company = VerifiableCompany();
        var view = await _h.Verifications().OpenReverificationAsync(company.CompanyId, Reverify(severity: VerificationSeverity.SUSPEND), default);
        await _h.Verifications().WithdrawAsync(view.Case.CaseId, Decision(view.Case.CaseId, "Mo nham yeu cau"), default);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact, UnitCase("FN-023-04", "UTCID32", "N", Pre = "SA; change request UNDER_REVIEW", Input = "request more info; reason='Bo sung ban scan'",
        Return = "AWAITING_OWNER; MORE_INFO notification queued")]
    public async Task FN023_04_UTCID32_MoreInfoFromReview()
    {
        var (_, caseId) = await SubmittedChange();
        await _h.Verifications().StartReviewAsync(caseId, new VersionCommand { Version = CaseVersion(caseId) }, default);
        var view = await _h.Verifications().RequestMoreInfoAsync(caseId, new VerificationMoreInfoInput { Reason = "Bo sung ban scan", Version = CaseVersion(caseId) }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, view.Case.Status);
    }
}
