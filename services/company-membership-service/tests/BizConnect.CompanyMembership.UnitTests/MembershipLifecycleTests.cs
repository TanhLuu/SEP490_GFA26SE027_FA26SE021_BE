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
    [Theory]
    [InlineData(MembershipStatus.ACTIVE)] [InlineData(MembershipStatus.SUSPENDED)]
    [InlineData(MembershipStatus.EXPIRED)] [InlineData(MembershipStatus.PENDING_FEE)]
    public async Task OwnerLeavesDirectlyAndRecordsOneHistoryAndNotification(MembershipStatus status)
    {
        var m = Member(status);
        await Service.LeaveAsync(actor.Company, m.MembershipId, new() { Version = 4 }, default);
        Assert.Equal(MembershipStatus.CANCELLED, m.Status);
        var h = Assert.Single(store.Rows.OfType<MembershipHistory>()); Assert.Equal("LEFT", h.EventType); Assert.Equal(actor.AccountId, h.ChangedByAccountId);
        var e = Assert.Single(store.Rows.OfType<OutboxMessage>()); Assert.Equal(MembershipNotifications.StatusChanged, e.EventType);
        Assert.Equal("LEFT", JsonDocument.Parse(e.Payload).RootElement.GetProperty("action").GetString());
        await Assert.ThrowsAsync<BusinessException>(() => Service.LeaveAsync(actor.Company, m.MembershipId, new() { Version = m.Version }, default));
        Assert.Single(store.Rows.OfType<MembershipHistory>());
    }
    [Fact]
    public async Task ForeignOwnerAndTenantAreRejectedBeforeMutation()
    {
        var m = Member(MembershipStatus.ACTIVE);
        await Assert.ThrowsAsync<BusinessException>(() => Service.LeaveAsync(Guid.NewGuid(), m.MembershipId, new() { Version = 4 }, default));
        await Assert.ThrowsAsync<BusinessException>(() => Service.RestoreAsync(Guid.NewGuid(), m.MembershipId, new() { Version = 4 }, default));
        Assert.Equal(MembershipStatus.ACTIVE, m.Status); Assert.Empty(store.Rows.OfType<MembershipHistory>());
    }
    [Fact]
    public async Task StaleVersionAndMissingReasonDoNotMutate()
    {
        var m = Member(MembershipStatus.ACTIVE);
        Assert.Equal("REASON_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => Service.TransitionAsync(actor.Tenant, m.MembershipId, MembershipStatus.CANCELLED, new() { Version = 4, Reason = " " }, default))).Code);
        await Assert.ThrowsAsync<BusinessException>(() => Service.LeaveAsync(actor.Company, m.MembershipId, new() { Version = 3 }, default));
        Assert.Equal(MembershipStatus.ACTIVE, m.Status); Assert.Empty(store.Rows.OfType<OutboxMessage>());
    }
    [Theory]
    [InlineData("leave")] [InlineData("suspend")] [InlineData("cancel")] [InlineData("restore")]
    public async Task UnsettledPurchaseBlocksLifecycleChanges(string action)
    {
        var m = Member(action == "restore" ? MembershipStatus.SUSPENDED : MembershipStatus.ACTIVE);
        store.Rows.Add(new MembershipPackageSubscription { MembershipId = m.MembershipId, Status = PackageSubscriptionStatus.PENDING });
        var error = await Assert.ThrowsAsync<BusinessException>(() => action == "leave" ? Service.LeaveAsync(actor.Company, m.MembershipId, new() { Version = 4 }, default)
            : action == "restore" ? Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default)
            : Service.TransitionAsync(actor.Tenant, m.MembershipId, action == "cancel" ? MembershipStatus.CANCELLED : MembershipStatus.SUSPENDED, new() { Version = 4, Reason = "Reviewed" }, default));
        Assert.Equal("MEMBERSHIP_PAYMENT_IN_PROGRESS", error.Code); Assert.Empty(store.Rows.OfType<MembershipHistory>());
    }
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task RestoreRequiresPaidTermAndQuota(bool paid)
    {
        var m = Member(MembershipStatus.SUSPENDED);
        if (paid) store.Rows.Add(new MembershipPackageSubscription { MembershipId = m.MembershipId, Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), StartsAt = m.StartsAt, EndsAt = m.EndsAt });
        if (!paid)
        {
            Assert.Equal("PAID_MEMBERSHIP_TERM_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() => Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default))).Code);
            Assert.Equal(MembershipStatus.SUSPENDED, m.Status); return;
        }
        await Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default);
        Assert.Equal(MembershipStatus.ACTIVE, m.Status);
        Assert.Equal("RESTORED", Assert.Single(store.Rows.OfType<MembershipHistory>()).EventType);
    }
    [Fact]
    public async Task ExpiredPaidTermCanOnlyBeUnfrozenForRepurchase()
    {
        var m = Member(MembershipStatus.SUSPENDED); m.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        store.Rows.Add(new MembershipPackageSubscription { MembershipId = m.MembershipId, Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), StartsAt = m.StartsAt, EndsAt = m.EndsAt });
        await Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default);
        Assert.Equal(MembershipStatus.EXPIRED, m.Status);
    }
    [Fact]
    public async Task FullQuotaRejectsPaidReactivationBeforeMutation()
    {
        var m = Member(MembershipStatus.SUSPENDED); policy.Limit = 0;
        store.Rows.Add(new MembershipPackageSubscription { MembershipId = m.MembershipId, Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), StartsAt = m.StartsAt, EndsAt = m.EndsAt });
        Assert.Equal("MEMBERSHIP_QUOTA_EXCEEDED", (await Assert.ThrowsAsync<BusinessException>(() => Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = 4 }, default))).Code);
        Assert.Equal(MembershipStatus.SUSPENDED, m.Status); Assert.Empty(store.Rows.OfType<OutboxMessage>());
    }
    [Fact]
    public async Task TerminationFromSuspendedKeepsPackageHistoryAndRequiresReason()
    {
        var m = Member(MembershipStatus.SUSPENDED); var end = m.EndsAt;
        await Service.TransitionAsync(actor.Tenant, m.MembershipId, MembershipStatus.CANCELLED, new() { Version = 4, Reason = "  Ineligible  " }, default);
        Assert.Equal(MembershipStatus.CANCELLED, m.Status); Assert.Equal(end, m.EndsAt);
        Assert.Equal("Ineligible", Assert.Single(store.Rows.OfType<MembershipHistory>()).Reason);
        await Assert.ThrowsAsync<BusinessException>(() => Service.RestoreAsync(actor.Tenant, m.MembershipId, new() { Version = m.Version }, default));
    }
    [Fact]
    public async Task RejoiningRetainsTheMembershipAndHistoryButRequiresANewPurchase()
    {
        var m = Member(MembershipStatus.CANCELLED); m.BillingInvoiceId = Guid.NewGuid(); m.PackageId = Guid.NewGuid();
        var company = new Company { CompanyId = actor.Company, Status = CompanyStatus.ACTIVE };
        var application = new MembershipApplication { ApplicationId = Guid.NewGuid(), TenantId = actor.Tenant, CompanyId = actor.Company, Status = MembershipApplicationStatus.SUBMITTED };
        var history = new MembershipHistory { MembershipId = m.MembershipId, EventType = "LEFT" };
        store.Rows.AddRange([company, application, history, new BusinessRegistration { CompanyId = actor.Company, Status = BusinessRegistrationStatus.APPROVED }]);
        var result = await new MembershipApprovalService(store, actor, TimeProvider.System, new(store, policy)).ApproveAsync(actor.Tenant, application.ApplicationId, new() { Version = 0 }, default);
        Assert.Same(m, result.Membership); Assert.Equal(MembershipStatus.PENDING_FEE, m.Status);
        Assert.Null(m.PackageId); Assert.Null(m.BillingInvoiceId); Assert.Null(m.StartsAt); Assert.Null(m.EndsAt);
        Assert.Equal(application.ApplicationId, m.SourceId); Assert.Single(store.Rows.OfType<Membership>());
        Assert.Contains(history, store.Rows); Assert.Contains(store.Rows.OfType<MembershipHistory>(), x => x.EventType == "REJOINED_PENDING_FEE");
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
