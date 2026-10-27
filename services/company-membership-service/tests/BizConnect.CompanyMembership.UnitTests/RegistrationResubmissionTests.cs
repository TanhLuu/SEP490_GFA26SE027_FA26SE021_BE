using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

// Application workflow tests with isolated ports. No PostgreSQL or real service is accessed.
public sealed class RegistrationResubmissionTests
{
    private static readonly DateTimeOffset ReturnedAt = DateTimeOffset.Parse("2026-10-10T00:00:00Z");
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => ReturnedAt.AddMinutes(1); }
    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Storage : IDocumentStorage
    {
        public byte[] Bytes { get; set; } = [1];
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new NotImplementedException();
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
            => Task.FromResult(new DocumentDownload(Bytes, "application/pdf", fileName));
        public List<string> Deleted { get; } = [];
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) { Deleted.Add(key); return Task.CompletedTask; }
    }

    private sealed class Scenario
    {
        public MemoryStore Store { get; } = new();
        public Actor Actor { get; } = new();
        public Storage Storage { get; } = new();
        public Company Company { get; } = new() { CompanyId = Guid.NewGuid(), TaxId = "0123456789", LegalName = "Legal", DisplayName = "Business",
            Email = "business@example.test", Phone = "0901234567", Address = "Registered address",
            FoundedDate = new DateOnly(2019, 1, 1), Description = "Business description",
            Status = CompanyStatus.PENDING_VERIFICATION, UpdatedAt = ReturnedAt.AddMinutes(-1) };
        public BusinessRegistration Registration { get; }
        public RegistrationService Service { get; }
        public Scenario(BusinessRegistrationStatus status)
        {
            Registration = new() { RegistrationId = Guid.NewGuid(), CompanyId = Company.CompanyId, ApplicantAccountId = Actor.AccountId,
                Status = status, SubmittedAt = ReturnedAt.AddDays(-1), DecisionReason = "Missing evidence", ReviewedAt = ReturnedAt };
            Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_REGISTRATION_CERTIFICATE", Name = "Giấy chứng nhận đăng ký doanh nghiệp", IsRequired = true, Status = ActiveStatus.ACTIVE });
            Store.Add(Company); Store.Add(Registration);
            Store.Add(new BusinessRegistrationHistory { RegistrationId = Registration.RegistrationId, ToStatus = status,
                ChangedAt = ReturnedAt, Reason = "Missing evidence" });
            Store.Add(new BusinessRegistrationDocument { RegistrationId = Registration.RegistrationId,
                DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE", UploadedAt = ReturnedAt.AddDays(-1), FileName = "original.pdf" });
            Service = new(Store, Actor, new Clock(), Storage);
        }
        public RegistrationInput Input(string name = "Business") => new() { TaxId = Company.TaxId, LegalName = Company.LegalName,
            DisplayName = name, Email = Company.Email, Phone = Company.Phone, Address = Company.Address,
            FoundedDate = Company.FoundedDate, Description = Company.Description, Version = Registration.Version, CompanyVersion = Company.Version };
        public Task<RegistrationView> Resubmit() => Service.TransitionAsync(Registration.RegistrationId,
            BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = Registration.Version }, false, true, default);
    }

    [Theory]
    [InlineData(BusinessRegistrationStatus.REJECTED)]
    [InlineData(BusinessRegistrationStatus.NEED_MORE_INFO)]
    public async Task ReturnedApplication_RequiresActualCorrection_ThenResubmitsSameCompany(BusinessRegistrationStatus status)
    {
        var s = new Scenario(status);
        Assert.Equal("REGISTRATION_SUPPLEMENT_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(s.Resubmit)).Code);
        await s.Service.EditAsync(s.Registration.RegistrationId, s.Input(), default);
        Assert.Equal("REGISTRATION_SUPPLEMENT_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(s.Resubmit)).Code);
        await s.Service.EditAsync(s.Registration.RegistrationId, s.Input("Corrected business"), default);
        var view = await s.Resubmit();
        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, view.Registration.Status);
        Assert.Same(s.Company, view.Company); Assert.Equal("0123456789", view.Company.TaxId);
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, view.Company.Status);
        Assert.Null(view.Registration.DecisionReason); Assert.Null(view.Registration.ReviewedAt);
        Assert.Equal(ReturnedAt.AddDays(-1), view.Registration.SubmittedAt);
        Assert.Contains(s.Store.Entities.OfType<BusinessRegistrationHistory>(), h => h.Reason == "Missing evidence");
        Assert.Empty(s.Store.Entities.OfType<OutboxMessage>());
        await s.Service.TransitionAsync(s.Registration.RegistrationId, BusinessRegistrationStatus.UNDER_REVIEW,
            new ReviewCommand { Version = s.Registration.Version }, true, false, default);
        await s.Service.TransitionAsync(s.Registration.RegistrationId, BusinessRegistrationStatus.APPROVED,
            new ReviewCommand { Version = s.Registration.Version }, true, false, default);
        Assert.Equal(CompanyStatus.ACTIVE, s.Company.Status);
        Assert.Single(s.Store.Entities.OfType<OutboxMessage>(), x => x.EventType == "BusinessRegistrationApproved");
    }



    [Fact]
    public async Task CorrectionDoesNotBypassOwnershipRequiredEvidenceReasonOrReview()
    {
        var s = new Scenario(BusinessRegistrationStatus.REJECTED);
        s.Registration.ApplicantAccountId = Guid.NewGuid();
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => s.Service.EditAsync(s.Registration.RegistrationId, s.Input("New"), default))).Status);
        s.Registration.ApplicantAccountId = s.Actor.AccountId;
        Assert.Equal("INVALID_REGISTRATION_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.TransitionAsync(s.Registration.RegistrationId,
            BusinessRegistrationStatus.APPROVED, new ReviewCommand { Version = 0 }, true, false, default))).Code);
        await s.Service.EditAsync(s.Registration.RegistrationId, s.Input("New"), default);
        s.Store.Entities.RemoveAll(x => x is BusinessRegistrationDocument);
        Assert.Equal("REGISTRATION_DOCUMENTS_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(s.Resubmit)).Code);
        s.Registration.Status = BusinessRegistrationStatus.UNDER_REVIEW;
        Assert.Equal("REASON_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.TransitionAsync(s.Registration.RegistrationId,
            BusinessRegistrationStatus.NEED_MORE_INFO, new ReviewCommand { Version = 0, Reason = " " }, true, false, default))).Code);
    }

    [Fact]
    public async Task RequestSupplement_PersistsVisibleReasonReviewerAndTime_WithoutActivatingCompany()
    {
        var s = new Scenario(BusinessRegistrationStatus.UNDER_REVIEW);
        var result = await s.Service.TransitionAsync(s.Registration.RegistrationId,
            BusinessRegistrationStatus.NEED_MORE_INFO,
            new ReviewCommand { Version = s.Registration.Version, Reason = "  Please add the missing page  " },
            true, false, default);
        Assert.Equal("Please add the missing page", result.Registration.DecisionReason);
        Assert.Equal(ReturnedAt.AddMinutes(1), result.Registration.ReviewedAt);
        Assert.Equal(s.Actor.AccountId, result.Registration.ReviewedByAccountId);
        Assert.Equal(CompanyStatus.PENDING_VERIFICATION, result.Company.Status);
        Assert.Contains(s.Store.Entities.OfType<BusinessRegistrationHistory>(),
            h => h.ToStatus == BusinessRegistrationStatus.NEED_MORE_INFO && h.ChangedByAccountId == s.Actor.AccountId
                && h.Reason == "Please add the missing page");
        Assert.Empty(s.Store.Entities.OfType<OutboxMessage>());
    }





    [Theory]
    [InlineData(BusinessRegistrationStatus.DRAFT)]
    [InlineData(BusinessRegistrationStatus.SUBMITTED)]
    [InlineData(BusinessRegistrationStatus.UNDER_REVIEW)]
    [InlineData(BusinessRegistrationStatus.NEED_MORE_INFO)]
    [InlineData(BusinessRegistrationStatus.REJECTED)]
    [InlineData(BusinessRegistrationStatus.APPROVED)]
    public async Task AnAccountCannotCreateAnotherCompanyInAnyDossierState(BusinessRegistrationStatus status)
    {
        var s = new Scenario(status);
        var error = await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateAsync(s.Input(), default));
        Assert.Equal("REGISTRATION_ALREADY_EXISTS", error.Code);
        Assert.Single(s.Store.Entities.OfType<Company>());
        Assert.Single(s.Store.Entities.OfType<BusinessRegistration>());
    }


    [Fact]
    public async Task TaxIdentityCannotBeReusedWithOuterWhitespace()
    {
        var s = new Scenario(BusinessRegistrationStatus.DRAFT);
        s.Company.TaxId = "0123456789";
        s.Store.Entities.RemoveAll(x => x is BusinessRegistration);
        var error = await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateAsync(new RegistrationInput {
            TaxId = " 0123456789 ", LegalName = "Another business", DisplayName = "Another business",
            Email = s.Company.Email, Phone = s.Company.Phone, Address = s.Company.Address,
            FoundedDate = s.Company.FoundedDate, Description = s.Company.Description }, default));
        Assert.Equal("COMPANY_TAX_ID_IN_USE", error.Code);
        Assert.Single(s.Store.Entities.OfType<Company>());
    }

    [Theory]
    [InlineData("TaxId", "", "COMPANY_TAX_ID_REQUIRED")]
    [InlineData("LegalName", "  ", "COMPANY_LEGAL_NAME_REQUIRED")]
    [InlineData("DisplayName", "", "COMPANY_DISPLAY_NAME_REQUIRED")]
    [InlineData("Email", "", "COMPANY_EMAIL_REQUIRED")]
    [InlineData("Phone", "", "COMPANY_PHONE_REQUIRED")]
    [InlineData("Address", "", "COMPANY_ADDRESS_REQUIRED")]
    [InlineData("Description", "", "COMPANY_DESCRIPTION_REQUIRED")]
    [InlineData("FoundedDate", null, "COMPANY_FOUNDED_DATE_REQUIRED")]
    [InlineData("TaxId", "arbitrary-tax", "COMPANY_TAX_ID_INVALID")]
    [InlineData("Email", "User <a@example.test>", "COMPANY_EMAIL_INVALID")]
    [InlineData("Email", "a@localhost", "COMPANY_EMAIL_INVALID")]
    [InlineData("Phone", "0901abc567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "1234567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "1234567890123456", "COMPANY_PHONE_INVALID")]
    [InlineData("LegalName", "X", "COMPANY_LEGAL_NAME_INVALID")]
    [InlineData("DisplayName", "X", "COMPANY_DISPLAY_NAME_INVALID")]
    [InlineData("Address", "abc", "COMPANY_ADDRESS_INVALID")]
    [InlineData("Description", "short", "COMPANY_DESCRIPTION_INVALID")]
    [InlineData("FoundedDate", "2099-01-01", "COMPANY_FOUNDED_DATE_INVALID")]
    [InlineData("FoundedDate", "1899-12-31", "COMPANY_FOUNDED_DATE_INVALID")]
    [InlineData("TaxId", "012345678", "COMPANY_TAX_ID_INVALID")]
    [InlineData("TaxId", "01234567890", "COMPANY_TAX_ID_INVALID")]
    [InlineData("TaxId", "0123456789-001", "COMPANY_TAX_ID_INVALID")]
    [InlineData("TaxId", "0123456789001", "COMPANY_TAX_ID_INVALID")]
    [InlineData("TaxId", "01234a6789", "COMPANY_TAX_ID_INVALID")]
    [InlineData("TaxId", "０１２３４５６７８９", "COMPANY_TAX_ID_INVALID")]
    [InlineData("Phone", "1901234567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "090123456", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "09012345678", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "+84901234567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "090 123 4567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "090-123-4567", "COMPANY_PHONE_INVALID")]
    [InlineData("Phone", "０９０１２３４５６７", "COMPANY_PHONE_INVALID")]
    public async Task InvalidFieldsNeverPersistACompany(string field, string? value, string expected)
    {
        var s = new Scenario(BusinessRegistrationStatus.DRAFT);
        s.Store.Entities.Clear();
        var input = s.Input();
        var property = typeof(RegistrationInput).GetProperty(field)!;
        property.SetValue(input, field == "FoundedDate" && value != null ? DateOnly.Parse(value) : value);
        var error = await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateAsync(input, default));
        Assert.Equal(expected, error.Code);
        Assert.Empty(s.Store.Entities);
    }









    private sealed class MemoryStore : ICompanyStore
    {
        public List<object> Entities { get; } = [];
        private readonly SemaphoreSlim gate = new(1);
        public async Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try { await Task.Yield(); return await operation(); }
            finally { gate.Release(); }
        }
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult(Entities.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult<IReadOnlyList<T>>(Entities.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public void Add<T>(T entity) where T : class => Entities.Add(entity);
        public void Remove<T>(T entity) where T : class { Entities.Remove(entity); }
        public void Touch(IVersionedEntity entity) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
