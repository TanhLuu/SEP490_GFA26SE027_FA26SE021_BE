using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class BusinessException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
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
    public static bool Editable(BusinessRegistrationStatus status) => status is BusinessRegistrationStatus.DRAFT or BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.REJECTED;
    public static bool Transition(BusinessRegistrationStatus from, BusinessRegistrationStatus to) => (from, to) switch
    {
        (BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW) => true,
        (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED or BusinessRegistrationStatus.REJECTED) => true,
        (BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.REJECTED, BusinessRegistrationStatus.SUBMITTED) => true,
        _ => false
    };
    public static bool Public(CompanyStatus status, VisibilityLevel? profile) => status == CompanyStatus.ACTIVE && profile == VisibilityLevel.PUBLIC;
    public static VisibilityLevel DefaultVisibility(VisibilityLevel? supplied, VisibilityLevel? policy) => supplied ?? policy ?? VisibilityLevel.PRIVATE;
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
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class;
    Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class;
    Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct);
    Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct);
    Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, Guid? companyId, string? search, int page, int pageSize, CancellationToken ct);
    void Add<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;
    void Touch(IVersionedEntity entity);
    Task SaveAsync(CancellationToken ct);
    Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct);
}
public class VersionCommand { [Required, Range(0, long.MaxValue)] public long? Version { get; init; } }
public class ProfileFields
{
    [Required, StringLength(255)] public string DisplayName { get; init; } = "";
    public DateOnly? FoundedDate { get; init; }
    [StringLength(500)] public string? WebsiteUrl { get; init; }
    [StringLength(4000)] public string? Description { get; init; }
    [StringLength(500)] public string? LogoObjectKey { get; init; }
    [StringLength(100)] public string? CompanySize { get; init; }
}
public sealed class RegistrationInput : ProfileFields
{
    [Required, StringLength(50)] public string TaxId { get; init; } = "";
    [Required, StringLength(255)] public string LegalName { get; init; } = "";
    public long? Version { get; init; }
    public long? CompanyVersion { get; init; }
}
public sealed class ProfileInput : ProfileFields { [Required, Range(0, long.MaxValue)] public long? Version { get; init; } }
public sealed class ReviewCommand : VersionCommand { [StringLength(2000)] public string? Reason { get; init; } }
public sealed class DocumentInput : VersionCommand
{
    [Required, StringLength(80)] public string DocumentType { get; init; } = "";
    [Required, StringLength(255)] public string FileName { get; init; } = "";
    [Required, StringLength(500)] public string ObjectKey { get; init; } = "";
    [Required, StringLength(120)] public string ContentType { get; init; } = "";
    [Required, RegularExpression("^[a-fA-F0-9]{64}$")] public string ChecksumSha256 { get; init; } = "";
}
public sealed class ContactInput : VersionCommand
{
    [Required] public ContactType? ContactType { get; init; }
    [StringLength(100)] public string? Label { get; init; }
    [Required, StringLength(500)] public string Value { get; init; } = "";
    public bool IsPrimary { get; init; }
    public VisibilityLevel? VisibilityLevel { get; init; }
}
public sealed class RepresentativeInput : VersionCommand
{
    public Guid AccountId { get; init; }
    [Required, StringLength(150)] public string FullNameSnapshot { get; init; } = "";
    [StringLength(150)] public string? PositionTitle { get; init; }
    public bool IsPrimary { get; init; }
    [Required] public ActiveStatus? Status { get; init; }
}
public sealed class IndustryInput : VersionCommand { public bool IsPrimary { get; init; } }
public sealed class ProductInput : VersionCommand
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    [StringLength(200)] public string? CategoryText { get; init; }
    public VisibilityLevel? VisibilityLevel { get; init; }
}
public sealed class CapabilityInput : VersionCommand
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [Required, StringLength(4000)] public string Description { get; init; } = "";
    public VisibilityLevel? VisibilityLevel { get; init; }
}
public sealed class MarketInput : VersionCommand
{
    [Required] public MarketType? MarketType { get; init; }
    [Required, StringLength(50)] public string MarketCode { get; init; } = "";
    [Required, StringLength(150)] public string MarketName { get; init; } = "";
    public bool IsPrimary { get; init; }
}
public sealed class VisibilityInput : VersionCommand { [Required] public VisibilityLevel? VisibilityLevel { get; init; } }
public sealed record RegistrationView(BusinessRegistration Registration, Company Company);
public sealed record RegistrationPage(IReadOnlyList<BusinessRegistration> Items, int Page, int PageSize, int Total);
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
public sealed record AdminCompanyDetail(OwnerProfile Profile, Guid? RegistrationId, IReadOnlyList<AdminCompanyMembership> Memberships);
/// <summary>Minimal identification of an ACTIVE company for Association membership invitation (public display name only).</summary>
public sealed record CompanyLookupItem(Guid CompanyId, string DisplayName);
public sealed record IndustryView(Guid IndustryId, string Code, string Name, bool IsPrimary);
public sealed record OwnerProfile(Company Company, IReadOnlyList<CompanyContact> Contacts,
    IReadOnlyList<CompanyRepresentative> Representatives, IReadOnlyList<IndustryView> Industries,
    IReadOnlyList<ProductService> ProductsServices, IReadOnlyList<CompanyCapability> Capabilities,
    IReadOnlyList<CompanyMarket> Markets, IReadOnlyList<CompanyVisibilityPolicy> VisibilityPolicies);
public sealed record PublicCompany(Guid CompanyId, string DisplayName, DateOnly? FoundedDate,
    string? WebsiteUrl, string? Description, string? LogoObjectKey, string? CompanySize);
public sealed record PublicProfile(PublicCompany Company, IReadOnlyList<CompanyContact> Contacts,
    IReadOnlyList<IndustryView> Industries, IReadOnlyList<ProductService> ProductsServices,
    IReadOnlyList<CompanyCapability> Capabilities, IReadOnlyList<CompanyMarket> Markets);
