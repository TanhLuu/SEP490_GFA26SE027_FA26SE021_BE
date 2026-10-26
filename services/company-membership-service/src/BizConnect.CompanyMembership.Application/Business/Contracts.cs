using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class BusinessException(int status, string code, int? maxQuestionChars = null) : Exception(code)
{
    public int Status { get; } = status;
    public int? MaxQuestionChars { get; } = maxQuestionChars;
    public string Code { get; } = code;
}
public static class Rules
{
    public static void Require(bool allowed, int status, string code) { if (!allowed) throw new BusinessException(status, code); }
    public static void Version(long actual, long? expected)
    {
        Require(expected is >= 0, 400, "VERSION_REQUIRED");
        Require(actual == expected, 409, "CONCURRENCY_CONFLICT");
    }
    // Legacy REJECTED dossiers can still be corrected; new reviews only approve or request supplementation.
    public static bool Editable(BusinessRegistrationStatus status) => status is BusinessRegistrationStatus.DRAFT or BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.REJECTED;
    public static bool Transition(BusinessRegistrationStatus from, BusinessRegistrationStatus to) => (from, to) switch
    {
        (BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW) => true,
        (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED) => true,
        (BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.REJECTED, BusinessRegistrationStatus.SUBMITTED) => true,
        _ => false
    };
    public static void Page(int page, int size) => Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100, 400, "INVALID_PAGINATION");
}

// The actor is resolved through trusted IAM responses, never request DTOs or external identity headers.
public interface IBusinessActor
{
    Guid AccountId { get; }
    Task ApplicantAsync(CancellationToken ct);
    Task SuperAdminAsync(CancellationToken ct);
    Task OwnerAsync(Guid companyId, CancellationToken ct);
    Task AssociationAsync(Guid tenantId, CancellationToken ct);
}
public sealed record VerifiedAccount(Guid AccountId, bool EmailVerified);
public sealed record IamRole(string Code, string Type);
public sealed record IamScope(string ScopeType, Guid? ScopeId, IReadOnlyList<IamRole> Roles);
public interface IIamIdentity
{
    Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct);
    Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct);
}
// Internal persistence port; controllers expose only named business use cases.
public interface ICompanyStore
{
    async Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class =>
        (await ListAsync(predicate, ct)).Count;
    Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct);
    Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct) =>
        FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == id, ct);
    Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct);
    Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct);
    Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    /// <summary>Whether another company already has this (normalized) tax id. Tax ids are encrypted: never compare them in a query.</summary>
    async Task<bool> TaxIdInUseAsync(string taxId, Guid? exceptCompanyId, CancellationToken ct) =>
        await FindAsync<Company>(x => x.TaxId == taxId && (exceptCompanyId == null || x.CompanyId != exceptCompanyId), ct) is not null;
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    async Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant, CancellationToken ct) =>
        (await ListAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct)).Select(KnowledgeDocumentView.From).ToArray();
    Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class;
    Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct);
    /// <summary>Platform verification queue. No status: every open case (every case of one company when it is given).
    /// Search: company name, or an exact tax id. Review: only cases the owner has submitted for a decision.</summary>
    async Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search,
        DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false)
    {
        var cases = await ListAsync<CompanyVerificationCase>(x => companyId == null || x.CompanyId == companyId, ct);
        var ids = cases.Select(x => x.CompanyId).Distinct().ToArray();
        var companies = (await ListAsync<Company>(x => ids.Contains(x.CompanyId), ct)).ToDictionary(x => x.CompanyId);
        var rows = cases.Where(x => (kind == null || x.Kind == kind)
                && (status == null ? companyId != null || CompanyVerificationRules.IsOpen(x.Status) : x.Status == status)
                && (!overdue || CompanyVerificationRules.Overdue(x, now)) && companies.ContainsKey(x.CompanyId)
                && (!review || CompanyVerificationRules.AwaitingReview.Contains(x.Status))
                && (string.IsNullOrWhiteSpace(search) || companies[x.CompanyId].DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || companies[x.CompanyId].LegalName.Contains(search, StringComparison.OrdinalIgnoreCase) || companies[x.CompanyId].TaxId == search))
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.CaseId).ToArray();
        return new(rows.Skip((page - 1) * pageSize).Take(pageSize).Select(x => new VerificationCaseItem(x.CaseId, x.CompanyId,
            companies[x.CompanyId].DisplayName, companies[x.CompanyId].LegalName, x.Kind, x.Status, x.Severity, x.DueAt,
            CompanyVerificationRules.Overdue(x, now), x.SubmittedAt, x.CreatedAt, x.UpdatedAt, CompanyVerificationRules.ProposedFields(x)))
            .ToArray(), page, pageSize, rows.Length);
    }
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
public class VersionCommand { [Required, Range(0, long.MaxValue)] public long? Version { get; init; } }
public class ProfileFields
{
    [Required, StringLength(255, MinimumLength = 2)] public string DisplayName { get; init; } = "";
    [Required, EmailAddress, StringLength(320)] public string? Email { get; init; }
    [Required, StringLength(50)] public string? Phone { get; init; }
    [Required, StringLength(500, MinimumLength = 5)] public string? Address { get; init; }
    [Required] public DateOnly? FoundedDate { get; init; }
    [Required, StringLength(4000, MinimumLength = 10)] public string? Description { get; init; }
    [StringLength(500)] public string? LogoObjectKey { get; init; }
}
public sealed class RegistrationInput : ProfileFields
{
    [Required, StringLength(50)] public string TaxId { get; init; } = "";
    [Required, StringLength(255, MinimumLength = 2)] public string LegalName { get; init; } = "";
    public long? Version { get; init; }
    public long? CompanyVersion { get; init; }
    [MaxLength(20)] public Guid[]? IndustryIds { get; init; }
}
/// <summary>The values an owner changes freely. Identity and contact values change only through a verification case.</summary>
public sealed class ProfileInput : VersionCommand
{
    [Required, StringLength(4000, MinimumLength = 10)] public string? Description { get; init; }
    [StringLength(500)] public string? LogoObjectKey { get; init; }
}
public sealed class PublicProfileSettingsInput : VersionCommand
{
    [Required] public bool? ShowDescription { get; init; }
    [Required] public bool? ShowFoundedDate { get; init; }
    [Required] public bool? ShowEmail { get; init; }
    [Required] public bool? ShowPhone { get; init; }
    [Required] public bool? ShowAddress { get; init; }
    public bool ShowRepresentative { get; init; }
}
public sealed class ReviewCommand : VersionCommand { [StringLength(2000)] public string? Reason { get; init; } }
public sealed class DocumentInput : VersionCommand
{
    [Required, StringLength(80)] public string DocumentType { get; init; } = "";
    [Required, StringLength(255)] public string FileName { get; init; } = "";
    [Required, StringLength(500)] public string ObjectKey { get; init; } = "";
    [Required, StringLength(120)] public string ContentType { get; init; } = "";
    [Required, RegularExpression("^[a-fA-F0-9]{64}$")] public string ChecksumSha256 { get; init; } = "";
}
public sealed record RegistrationView(BusinessRegistration Registration, Company Company, IReadOnlyList<IndustryView>? Industries = null, RegistrationDocumentChecklist? DocumentChecklist = null);
public sealed record RegistrationItem(Guid RegistrationId, Guid CompanyId, string LegalName, string DisplayName,
    BusinessRegistrationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset CreatedAt);
public sealed record RegistrationPage(IReadOnlyList<RegistrationItem> Items, int Page, int PageSize, int Total);
/// <summary>Applicant-facing summary of the caller's own registration (self-only list).</summary>
public sealed record MyRegistrationItem(Guid RegistrationId, Guid CompanyId, BusinessRegistrationStatus Status, string TaxId,
    string LegalName, string DisplayName, string? DecisionReason, DateTimeOffset? SubmittedAt, DateTimeOffset? ReviewedAt,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version);
public sealed record MyRegistrationPage(IReadOnlyList<MyRegistrationItem> Items, int Page, int PageSize, int Total);
/// <summary>SA directory row of a company the platform has verified (its registration was approved).</summary>
public sealed record AdminCompanyItem(Guid CompanyId, string TaxId, string LegalName, string DisplayName, CompanyStatus Status,
    DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt, int ActiveMemberships);
public sealed record AdminCompanyPage(IReadOnlyList<AdminCompanyItem> Items, int Page, int PageSize, int Total);
public sealed record AdminCompanyMembership(Guid MembershipId, Guid TenantId, MembershipStatus Status,
    DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, DateTimeOffset CreatedAt);
/// <summary>SA view of one verified company: full profile, the approved registration (documents) and every association membership.</summary>
public sealed record AdminCompanyDetail(OwnerProfile Profile, Guid? RegistrationId, IReadOnlyList<AdminCompanyMembership> Memberships,
    Guid? StatusChangedByAccountId = null);
/// <summary>Minimal identification of an ACTIVE company for Association membership invitation. OwnerEmail is masked
/// (ab***@domain) unless the search term is that exact address, so lookups cannot harvest emails.
/// Relationship with the association: MEMBER (current membership), INVITED (open invitation) or null.</summary>
public sealed record CompanyLookupItem(Guid CompanyId, string DisplayName, string? OwnerEmail = null, string? Relationship = null);
public sealed record IndustryView(Guid IndustryId, string Code, string Name);
public sealed record OwnerProfile(Company Company, IReadOnlyList<IndustryView> Industries, Guid? RegistrationId = null);
public sealed record PublicCompany(Guid CompanyId, string DisplayName,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DateOnly? FoundedDate,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Description,
    string? LogoObjectKey,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Email = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Phone = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Address = null,
    bool Verified = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? RepresentativeName = null);
public sealed record PublicProfile(PublicCompany Company, IReadOnlyList<IndustryView> Industries);
