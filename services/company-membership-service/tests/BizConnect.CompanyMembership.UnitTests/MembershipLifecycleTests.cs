using System.Linq.Expressions;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class MembershipLifecycleTests
{
    private readonly Store store = new();
    private readonly Actor actor = new();
    private readonly Policy policy = new();
    private MembershipLifecycleService Service => new(store, actor, TimeProvider.System, new(store, policy), new(store, TimeProvider.System, new NoBilling()));
    private Membership Member(MembershipStatus status)
    {
        var row = new Membership { MembershipId = Guid.NewGuid(), TenantId = actor.Tenant, CompanyId = actor.Company, Status = status,
            StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(10), Version = 4 };
        store.Rows.Add(row); return row;
    }
    [Fact]
    public async Task ExpiredPaidTermCanOnlyBeUnfrozenForRepurchase()
    {
        var m = Member(MembershipStatus.SUSPENDED); m.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        store.Rows.Add(new MembershipPackageSubscription { MembershipId = m.MembershipId, Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), StartsAt = m.StartsAt, EndsAt = m.EndsAt });
        await Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default);
        Assert.Equal(MembershipStatus.EXPIRED, m.Status);
    }
    private sealed class NoBilling : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) => Task.FromResult<BillingInvoiceReference?>(null);
    }
    private sealed class Policy : IPlatformMembershipQuota
    { public decimal? Limit; public Task<decimal?> LimitAsync(Guid t, CancellationToken ct) => Task.FromResult(Limit); }
    private sealed class Actor : IBusinessActor
    {
        public Guid Tenant { get; } = Guid.NewGuid(); public Guid Company { get; } = Guid.NewGuid(); public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task OwnerAsync(Guid id, CancellationToken ct) => id == Company ? Task.CompletedTask : throw new BusinessException(403, "BUSINESS_OWNER_REQUIRED");
        public Task AssociationAsync(Guid id, CancellationToken ct) => id == Tenant ? Task.CompletedTask : throw new BusinessException(403, "ASSOCIATION_ADMIN_REQUIRED");
    }
    private sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        public int Reads;
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Read<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public void Add<T>(T row) where T : class => Rows.Add(row);
        public void Remove<T>(T row) where T : class => Rows.Remove(row);
        public void Touch(IVersionedEntity row) => row.Version++;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenant, CancellationToken ct) => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenant, ct);
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenant, Guid? company, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant, Guid? company, MembershipInvitationStatus? status, int p, int s, DateTimeOffset n, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> p, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class
        { var items = Rows.OfType<T>().Where(p.Compile()).OrderBy(order.Compile()).ToArray(); return Read(new MembershipPage<T>(items.Skip((page - 1) * size).Take(size).ToArray(), page, size, items.Length)); }
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid a, BusinessRegistrationStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
        => throw new NotSupportedException();
        private Task<T> Read<T>(T value) { Reads++; return Task.FromResult(value); }
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid t, ActiveStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid t, MembershipApplicationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
    }
}
