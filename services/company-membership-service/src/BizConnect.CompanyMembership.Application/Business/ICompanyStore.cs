using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

// Internal persistence port; controllers expose only named business use cases.
public interface ICompanyStore
{
    Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct);
    Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct);
    Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct);
    Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct);
    Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    /// <summary>Whether another company already has this (normalized) tax id. Tax ids are encrypted: never compare them in a query.</summary>
    Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct);
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct);
    Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class;
    Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct);
    /// <summary>Platform verification queue. No status: every open case (every case of one company when it is given).
    /// Search: company name, or an exact tax id. Review: only cases the owner has submitted for a decision.</summary>
    Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search,
        DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false);

    Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct);
    Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    void Add<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;
    void Touch(IVersionedEntity entity);
    Task SaveAsync(CancellationToken ct);
    Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct);
}

