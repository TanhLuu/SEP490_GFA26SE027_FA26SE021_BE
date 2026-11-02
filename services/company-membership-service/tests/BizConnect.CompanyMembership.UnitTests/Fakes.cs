using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class FixedClock : TimeProvider
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 10, 0, 0, TimeSpan.FromHours(7));
    public DateTimeOffset Now { get; set; } = T0;
    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}

/// <summary>Grants exactly the roles a case sets up: Super Admin, owner of one company, admin of one association.</summary>
public sealed class TestActor : IBusinessActor
{
    public Guid AccountId { get; init; } = Guid.NewGuid();
    public bool SuperAdmin { get; set; }
    public Guid? Company { get; set; }
    public Guid? Tenant { get; set; }
    public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
    public Task SuperAdminAsync(CancellationToken ct) => SuperAdmin ? Task.CompletedTask : throw new BusinessException(403, "SUPER_ADMIN_REQUIRED");
    public Task OwnerAsync(Guid companyId, CancellationToken ct) => Company == companyId ? Task.CompletedTask : throw new BusinessException(403, "COMPANY_OWNER_REQUIRED");
    public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Tenant == tenantId ? Task.CompletedTask : throw new BusinessException(403, "ASSOCIATION_ADMIN_REQUIRED");
}

/// <summary>In-memory unit of work over every entity type; predicates are the same LINQ expressions EF would translate.</summary>
public sealed partial class MemoryStore : ICompanyStore
{
    private readonly List<object> _entities = new();
    public void Add<T>(T entity) where T : class => _entities.Add(entity);
    public void Remove<T>(T entity) where T : class => _entities.Remove(entity);
    public void Touch(IVersionedEntity entity) => entity.Version++;
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => operation();
    public IEnumerable<T> All<T>() => _entities.OfType<T>();
    public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
        => Task.FromResult(_entities.OfType<T>().FirstOrDefault(predicate.Compile()));
    public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
        => Task.FromResult<IReadOnlyList<T>>(_entities.OfType<T>().Where(predicate.Compile()).ToList());
    public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct)
        => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct);
    public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct)
        => FindAsync<MembershipInvitation>(x => x.InvitationId == id && (tenantId == null || x.TenantId == tenantId) && (companyId == null || x.CompanyId == companyId), ct);
    public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
        => Page(_entities.OfType<MembershipInvitation>().Where(x => (tenantId == null || x.TenantId == tenantId) && (companyId == null || x.CompanyId == companyId) && (status == null || x.Status == status)), page, pageSize);
    public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
        => Page(_entities.OfType<T>().Where(predicate.Compile()).OrderBy(order.Compile()), page, size);
    public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Task.FromResult(new RegistrationPage([], page, pageSize, 0));
    public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => Task.FromResult(new MyRegistrationPage([], page, pageSize, 0));
    public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => Task.FromResult(new AdminCompanyPage([], page, pageSize, 0));
    public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => Task.FromResult<IReadOnlyList<Industry>>(_entities.OfType<Industry>().ToList());
    public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct)
        => Page(_entities.OfType<MembershipPackage>().Where(x => x.TenantId == tenantId && (status == null || x.Status == status)), page, pageSize);
    public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct)
        => Page(_entities.OfType<MembershipApplication>().Where(x => x.TenantId == tenantId && (status == null || x.Status == status)), page, pageSize);
    private static Task<MembershipPage<T>> Page<T>(IEnumerable<T> rows, int page, int size)
    {
        var all = rows.ToList();
        return Task.FromResult(new MembershipPage<T>(all.Skip((page - 1) * size).Take(size).ToArray(), page, size, all.Count));
    }
}

public sealed class MemoryDocuments : IDocumentStorage
{
    public readonly Dictionary<string, byte[]> Objects = new();
    public async Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, ct);
        var key = $"{kind}/{id:N}/{Guid.NewGuid():N}";
        Objects[key] = copy.ToArray();
        return new StoredDocument(key, contentType, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(copy.ToArray())));
    }
    public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
        => Task.FromResult(new DocumentDownload(Objects.GetValueOrDefault(key) ?? [], "application/pdf", fileName));
    public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) { Objects.Remove(key); return Task.CompletedTask; }
}

public sealed class TenantState(TargetTenantState state = TargetTenantState.ACTIVE) : ITargetTenantValidation
{
    public TargetTenantState State { get; set; } = state;
    public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(State);
}

public sealed class PlatformQuota(decimal? limit = null, long aiQuestions = 100) : IPlatformMembershipQuota
{
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult(limit);
    public Task<long> AiQuestionsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(aiQuestions);
}

/// <summary>Billing double: issues invoices, answers source lookups from <see cref="Invoices"/>, records cancellations.</summary>
public sealed class FakeBilling : IBillingMembershipFeeClient
{
    public readonly Dictionary<Guid, BillingInvoiceReference> Invoices = new();
    public readonly List<Guid> Cancelled = new();
    public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId,
            "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, "ISSUED");
        Invoices[request.MembershipFeeObligationId] = invoice;
        return Task.FromResult(invoice);
    }
    public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) => Task.FromResult(Invoices.GetValueOrDefault(obligationId));
    public Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct) { Cancelled.Add(obligationId); return Task.CompletedTask; }
}

public sealed class OwnerLookup : ICompanyOwnerLookup
{
    public readonly HashSet<Guid> CompaniesWithOwner = new();
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(companyIds.Where(CompaniesWithOwner.Contains)
            .Select(id => new CompanyOwnerRecipient(id, Guid.NewGuid(), "ceo@abc.vn", "Pham Van D")).ToList());
}

public sealed class NoDelivery : IMembershipInvitationDelivery
{
    public int Calls;
    public Task DeliverAsync(Guid invitationId, CancellationToken ct) { Calls++; return Task.CompletedTask; }
}

/// <summary>Shared builders: an approved ACTIVE company owned by the actor, an association with a package, a membership.</summary>
public sealed class CmHarness
{
    public readonly FixedClock Clock = new();
    public readonly MemoryStore Store = new();
    public readonly TestActor Actor = new();
    public readonly MemoryDocuments Documents = new();
    public readonly TenantState Tenants = new();
    public readonly FakeBilling Billing = new();
    public readonly OwnerLookup Owners = new();
    public readonly NoDelivery Delivery = new();
    public readonly Guid TenantId = Guid.NewGuid();
    public DateTimeOffset T0 => FixedClock.T0;

    public Company ApprovedCompany(bool owned = true, CompanyStatus status = CompanyStatus.ACTIVE, string taxId = "0123456789")
    {
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            TaxId = taxId,
            LegalName = "Cong ty TNHH ABC",
            DisplayName = "ABC Corp",
            Email = "lienhe@abc.vn",
            Phone = "0901234567",
            Address = "12 Le Loi, Quan 1",
            FoundedDate = new DateOnly(2020, 1, 1),
            Description = "Cong ty phan phoi thiet bi",
            Status = status,
            VerifiedAt = T0.AddDays(-30),
            CreatedAt = T0.AddDays(-40),
            UpdatedAt = T0.AddDays(-30),
            Version = 3
        };
        Store.Add(company);
        Store.Add(new BusinessRegistration
        {
            RegistrationId = Guid.NewGuid(),
            CompanyId = company.CompanyId,
            ApplicantAccountId = Actor.AccountId,
            Status = BusinessRegistrationStatus.APPROVED,
            ReviewedAt = T0.AddDays(-30),
            CreatedAt = T0.AddDays(-40),
            UpdatedAt = T0.AddDays(-30)
        });
        if (owned) Actor.Company = company.CompanyId;
        return company;
    }

    public (MembershipPackage Package, MembershipPackageVersion Version) Package(decimal price = 1_000_000m, string cycle = "MONTHLY")
    {
        var package = new MembershipPackage
        {
            PackageId = Guid.NewGuid(),
            TenantId = TenantId,
            Code = "STANDARD",
            Name = "Goi chuan",
            Status = ActiveStatus.ACTIVE,
            Price = price,
            BillingCycle = cycle,
            CurrentVersion = 1,
            CreatedAt = T0.AddDays(-60)
        };
        var version = new MembershipPackageVersion
        {
            PackageVersionId = Guid.NewGuid(),
            PackageId = package.PackageId,
            Version = 1,
            Name = "Goi chuan",
            Price = price,
            BillingCycle = cycle,
            MeetingRequestsPerMonth = 10,
            ConnectionRequestsPerMonth = 50,
            CreatedAt = T0.AddDays(-60)
        };
        package.CurrentVersionId = version.PackageVersionId;
        Store.Add(package);
        Store.Add(version);
        return (package, version);
    }

    public Membership Member(Guid companyId, MembershipStatus status, Guid? packageId = null, DateTimeOffset? endsAt = null)
    {
        var member = new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TenantId,
            CompanyId = companyId,
            Status = status,
            PackageId = packageId,
            StartsAt = status == MembershipStatus.PENDING_FEE ? null : T0.AddDays(-10),
            EndsAt = endsAt,
            CreatedAt = T0.AddDays(-30),
            UpdatedAt = T0.AddDays(-10)
        };
        Store.Add(member);
        return member;
    }

    public MembershipPackageSubscription PaidTerm(Membership member, Guid versionId, DateTimeOffset startsAt, DateTimeOffset endsAt,
        MembershipPackageOperation operation = MembershipPackageOperation.PURCHASE)
    {
        var term = new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            PackageVersionId = versionId,
            ClientRequestId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PAID,
            Operation = operation,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            DueAt = startsAt.ToUniversalTime(),
            BillingInvoiceId = Guid.NewGuid(),
            CreatedAt = startsAt.ToUniversalTime()
        };
        Store.Add(term);
        Billing.Invoices[term.SubscriptionId] = new BillingInvoiceReference(term.BillingInvoiceId!.Value, TenantId, "MEMBERSHIP_FEE",
            term.SubscriptionId, "COMPANY", member.CompanyId, "TENANT", TenantId, term.DueAt, "PAID");
        return term;
    }

    public MembershipPromotionService Promotions() => new(Store, Actor, Clock);
    public MembershipQuotaGuard Quota(decimal? limit = null) => new(Store, new PlatformQuota(limit));
    public BillingInvoiceStatusHandler BillingStatus() => new(Store, Clock, Billing);
    public MembershipPackageService Packages() => new(Store, Actor, Clock, Billing, Quota(), Tenants, Promotions());
    public MembershipApplicationService Applications() => new(Store, Actor, Clock, Tenants, Documents);
    public MembershipApprovalService Approvals(decimal? limit = null) => new(Store, Actor, Clock, Quota(limit));
    public MembershipInvitationService Invitations() => new(Store, Actor, Clock, Applications(), Owners, Delivery);
    public MembershipCatalogService Catalog(long aiCeiling = 100) => new(Store, Actor, Clock, Tenants, Promotions(), new PlatformQuota(null, aiCeiling));
    public MembershipLifecycleService Lifecycle() => new(Store, Actor, Clock, Quota(), BillingStatus());
    public MembershipReminderService Reminders() => new(Store, Actor, Clock, Tenants);
    public RegistrationService Registrations() => new(Store, Actor, Clock, Documents);
    public CompanyProfileService Profiles() => new(Store, Actor, Clock);
    public CompanySuspensionService Suspensions() => new(Store, Actor, Clock, BillingStatus());
    public CompanyVerificationService Verifications() => new(Store, Actor, Clock, Documents, Suspensions());
    public IndustryCatalogService Industries() => new(Store, Actor, Clock);
    public DocumentTypeCatalogService DocumentTypes() => new(Store, Actor);
}
