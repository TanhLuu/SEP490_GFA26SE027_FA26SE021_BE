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
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new NotImplementedException();
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
            => Task.FromResult(new DocumentDownload([1], "application/pdf", fileName));
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Scenario
    {
        public MemoryStore Store { get; } = new();
        public Actor Actor { get; } = new();
        public Company Company { get; } = new() { CompanyId = Guid.NewGuid(), TaxId = "same-tax-id", LegalName = "Legal", DisplayName = "Business",
            Status = CompanyStatus.PENDING_VERIFICATION, UpdatedAt = ReturnedAt.AddMinutes(-1) };
        public BusinessRegistration Registration { get; }
        public RegistrationService Service { get; }
        public Scenario(BusinessRegistrationStatus status)
        {
            Registration = new() { RegistrationId = Guid.NewGuid(), CompanyId = Company.CompanyId, ApplicantAccountId = Actor.AccountId,
                Status = status, SubmittedAt = ReturnedAt.AddDays(-1), DecisionReason = "Missing evidence", ReviewedAt = ReturnedAt };
            Store.Add(Company); Store.Add(Registration);
            Store.Add(new BusinessRegistrationHistory { RegistrationId = Registration.RegistrationId, ToStatus = status,
                ChangedAt = ReturnedAt, Reason = "Missing evidence" });
            Store.Add(new BusinessRegistrationDocument { RegistrationId = Registration.RegistrationId,
                DocumentType = DocumentEvidence.RequiredLegalType, UploadedAt = ReturnedAt.AddDays(-1), FileName = "original.pdf" });
            Service = new(Store, Actor, new Clock(), new Storage());
        }
        public RegistrationInput Input(string name = "Business") => new() { TaxId = Company.TaxId, LegalName = Company.LegalName,
            DisplayName = name, Version = Registration.Version, CompanyVersion = Company.Version };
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
        Assert.Same(s.Company, view.Company); Assert.Equal("same-tax-id", view.Company.TaxId);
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
    public async Task NewEvidenceAllowsResubmission_ButOldRoundEvidenceCannotSatisfyNewReturn()
    {
        var s = new Scenario(BusinessRegistrationStatus.REJECTED);
        await s.Service.AddDocumentAsync(s.Registration.RegistrationId, new DocumentInput { Version = 0,
            DocumentType = "CORRECTION", FileName = "correction.pdf" }, default);
        await s.Resubmit();
        s.Registration.Status = BusinessRegistrationStatus.NEED_MORE_INFO;
        s.Store.Add(new BusinessRegistrationHistory { RegistrationId = s.Registration.RegistrationId,
            ToStatus = BusinessRegistrationStatus.NEED_MORE_INFO, ChangedAt = ReturnedAt.AddMinutes(2), Reason = "Another correction" });
        Assert.Equal("REGISTRATION_SUPPLEMENT_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(s.Resubmit)).Code);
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
        Assert.Equal("BUSINESS_REGISTRATION_CERTIFICATE_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(s.Resubmit)).Code);
        s.Registration.Status = BusinessRegistrationStatus.UNDER_REVIEW;
        Assert.Equal("REASON_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.TransitionAsync(s.Registration.RegistrationId,
            BusinessRegistrationStatus.REJECTED, new ReviewCommand { Version = 0, Reason = " " }, true, false, default))).Code);
    }
    private sealed class MemoryStore : ICompanyStore
    {
        public List<object> Entities { get; } = [];
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult(Entities.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult<IReadOnlyList<T>>(Entities.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<CompanyLookupItem>> ActiveCompaniesAsync(string search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipTier>> TiersAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipRequirement>> RequirementsAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, Guid? companyId, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public void Add<T>(T entity) where T : class => Entities.Add(entity);
        public void Remove<T>(T entity) where T : class { }
        public void Touch(IVersionedEntity entity) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
