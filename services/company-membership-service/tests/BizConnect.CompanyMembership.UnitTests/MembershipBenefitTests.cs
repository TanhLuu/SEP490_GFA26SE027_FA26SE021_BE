using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipBenefitTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    internal sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    }
    internal sealed class Store : ICompanyStore
    {
        public readonly List<object> Rows = [];
        private readonly SemaphoreSlim mutex = new(1);
        public async Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct)
        { await mutex.WaitAsync(ct); try { return await action(); } finally { mutex.Release(); } }
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Task.FromResult(Rows.OfType<T>().SingleOrDefault(p.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> p, CancellationToken ct) where T : class =>
            Task.FromResult<IReadOnlyList<T>>(Rows.OfType<T>().Where(p.Compile()).ToArray());
        public void Add<T>(T row) where T : class => Rows.Add(row);
        /// <summary>When set, the next removal fails as an unsaved database change would.</summary>
        public bool FailNextRemove;
        public void Remove<T>(T row) where T : class
        { if (FailNextRemove) { FailNextRemove = false; throw new InvalidOperationException("save failed"); } Rows.Remove(row); }
        public void Touch(IVersionedEntity row) => row.Version++;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenant, CancellationToken ct) => FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenant, ct);
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenant, Guid? company, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant, Guid? company, MembershipInvitationStatus? status, int p, int s, DateTimeOffset n, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> p, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid a, BusinessRegistrationStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid t, ActiveStatus? s, int p, int z, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid t, MembershipApplicationStatus? s, string? q, int p, int z, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class Fixture
    {
        public readonly ActiveTenant Tenant = new();
        public readonly Store Store = new(); public readonly Clock Clock = new();
        public readonly Membership Member;
        public readonly MembershipPackageSubscription Term;
        public readonly MembershipBenefitDefinition Definition;
        public readonly MembershipBenefitService Service;
        public Fixture(long? limit = 2, BenefitMeasureKind kind = BenefitMeasureKind.COUNTER, BenefitResetPeriod reset = BenefitResetPeriod.MONTH)
        {
            Member = new() { MembershipId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(),
                Status = MembershipStatus.ACTIVE, CreatedAt = Clock.Now.AddYears(-1) };
            Term = new() { SubscriptionId = Guid.NewGuid(), MembershipId = Member.MembershipId, PackageVersionId = Guid.NewGuid(),
                Status = "PAID", StartsAt = Clock.Now.AddDays(-10), EndsAt = Clock.Now.AddYears(1) };
            Definition = new() { Code = "TEST_ACTION", Name = "Tên từ dữ liệu", Unit = "đơn vị từ dữ liệu",
                EnforcedBy = "test-service", MeasureKind = kind, ResetPeriod = reset,
                DefaultWhenUnset = BenefitDefaultWhenUnset.NOT_INCLUDED, Status = ActiveStatus.ACTIVE };
            Store.Rows.AddRange([new Company { CompanyId = Member.CompanyId, Status = CompanyStatus.ACTIVE }, Member, Term, Definition, new MembershipPackageVersionBenefit { PackageVersionId = Term.PackageVersionId,
                BenefitCode = Definition.Code, Included = true, LimitValue = limit, MeasureKind = kind, ResetPeriod = reset }]);
            Service = new(Store, new Actor(), Clock, new(TimeZoneInfo.Utc), Tenant);
        }
        public BenefitConsumeInput Input(string key, string? reference = null) =>
            new(Member.TenantId, Member.CompanyId, Definition.Code, 1, key, "test-service", reference ?? key);
    }
    [Fact] public async Task SuperAdminEditsOnlyPresentation_CountingStaysWithEnforcingCode()
    {
        var f = new Fixture();
        var updated = await f.Service.UpdateDefinitionAsync(f.Definition.Code, new() { Version = 0, Name = "  Tên mới ",
            Description = " ", Unit = "lượt", DisplayOrder = 5 }, default);
        Assert.Equal(("Tên mới", null, "lượt", 5), (updated.Name, updated.Description, updated.Unit, updated.DisplayOrder));
        Assert.Equal(("test-service", BenefitMeasureKind.COUNTER, BenefitResetPeriod.MONTH, BenefitDefaultWhenUnset.NOT_INCLUDED),
            (updated.EnforcedBy, updated.MeasureKind, updated.ResetPeriod, updated.DefaultWhenUnset));
        Assert.Equal("BENEFIT_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => f.Service.UpdateDefinitionAsync("MISSING",
            new() { Version = 0, Name = "x", Unit = "x", DisplayOrder = 0 }, default))).Code);
        var stopped = await f.Service.SetDefinitionStatusAsync(f.Definition.Code, f.Definition.Version, ActiveStatus.INACTIVE, default);
        Assert.Equal(ActiveStatus.INACTIVE, stopped.Status);
        Assert.Equal(ActiveStatus.ACTIVE, (await f.Service.SetDefinitionStatusAsync(f.Definition.Code, stopped.Version, ActiveStatus.ACTIVE, default)).Status);
    }
    [Fact] public async Task AdminCatalogReportsRestrictingPackagesAssociationsAndUses()
    {
        var f = new Fixture();
        f.Store.Rows.Add(new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = f.Member.TenantId, Status = ActiveStatus.ACTIVE,
            CurrentVersionId = f.Term.PackageVersionId });
        Assert.True((await f.Service.ConsumeAsync(f.Input("first"), default)).Allowed);
        var row = Assert.Single(await f.Service.AdminDefinitionsAsync(default));
        Assert.Equal((1, 1, 1), (row.RestrictingPackages, row.RestrictingAssociations, row.RecordedUses));
    }
    [Fact] public async Task ParallelRequestsNeverExceedLimit_AndReplayHasOriginalResult()
    {
        var f = new Fixture();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => f.Service.ConsumeAsync(f.Input(i.ToString()), default)));
        Assert.Equal(2, results.Count(x => x.Allowed)); Assert.All(results.Where(x => !x.Allowed), x => Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", x.Code));
        var replay = await f.Service.ConsumeAsync(f.Input("0"), default); Assert.Equal(results[0] with { Duplicate = true }, replay);
        Assert.Equal(2, f.Store.Rows.OfType<MembershipBenefitUsage>().Sum(x => x.Quantity));
        await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(f.Input("0") with { SourceReference = "another" }, default));
    }
    [Fact] public async Task MonthResetAndTenantIsolationUseCurrentPeriodOnly()
    {
        var f = new Fixture(1); Assert.True((await f.Service.ConsumeAsync(f.Input("oct"), default)).Allowed);
        f.Clock.Now = f.Clock.Now.AddMonths(1); Assert.True((await f.Service.ConsumeAsync(f.Input("nov"), default)).Allowed);
        var usage = await f.Service.ReadUsageAsync(f.Member.TenantId, f.Member.CompanyId, default);
        Assert.Equal(1, Assert.Single(usage.Benefits).Used);
        await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(f.Input("foreign") with { TenantId = Guid.NewGuid() }, default));
    }
    [Fact] public async Task ConcurrentReleaseIsIdempotent_CompensationAllowsRetryWithoutDoubleCharge()
    {
        var f = new Fixture(1, BenefitMeasureKind.CONCURRENT, BenefitResetPeriod.NONE);
        Assert.True((await f.Service.ConsumeAsync(f.Input("create", "resource"), default)).Allowed);
        var release = f.Input("release", "resource");
        Assert.Equal(0, (await f.Service.ReleaseAsync(release, default)).Used);
        Assert.Equal(0, (await f.Service.ReleaseAsync(release, default)).Used);
        Assert.True((await f.Service.ConsumeAsync(f.Input("create", "resource"), default)).Allowed);
        await f.Service.ReleaseAsync(release, default); // Replay cannot release the new reservation.
        Assert.Equal(1, f.Store.Rows.OfType<MembershipBenefitUsage>().Sum(x => x.Quantity));
    }
    [Fact] public async Task DefaultComesFromDefinition_AndPurchasedSnapshotIsStable()
    {
        var f = new Fixture(); var offer = f.Store.Rows.OfType<MembershipPackageVersionBenefit>().Single();
        f.Definition.DefaultWhenUnset = BenefitDefaultWhenUnset.UNLIMITED;
        Assert.Equal(2, (await f.Service.ConsumeAsync(f.Input("one"), default)).Limit);
        f.Store.Rows.Remove(offer);
        Assert.Null((await f.Service.ConsumeAsync(f.Input("two"), default)).Limit);
        f.Definition.DefaultWhenUnset = BenefitDefaultWhenUnset.NOT_INCLUDED;
        Assert.Equal("MEMBERSHIP_BENEFIT_NOT_INCLUDED", (await f.Service.ConsumeAsync(f.Input("three"), default)).Code);
    }
    [Fact] public async Task ExistingConcurrentResourcesCanExceedNewLimit_ThenNewActionsAreDenied()
    {
        var f = new Fixture(1, BenefitMeasureKind.CONCURRENT, BenefitResetPeriod.NONE);
        var baseline = new BenefitBaselineInput(f.Member.TenantId, f.Member.CompanyId, f.Definition.Code, "test-service", ["legacy-a", "legacy-b"]);
        Assert.Equal(2, await f.Service.RegisterExistingConcurrentAsync(baseline, default));
        Assert.Equal(0, await f.Service.RegisterExistingConcurrentAsync(baseline, default));
        Assert.False((await f.Service.ConsumeAsync(f.Input("new"), default)).Allowed);
        await f.Service.ReleaseAsync(f.Input("release-a", "legacy-a"), default);
        await f.Service.ReleaseAsync(f.Input("release-b", "legacy-b"), default);
        Assert.Equal(0, await f.Service.RegisterExistingConcurrentAsync(baseline, default));
        Assert.True((await f.Service.ConsumeAsync(f.Input("new-attempt"), default)).Allowed);
    }
    [Fact] public async Task LegacyCloseBeforeDelayedReconciliationDoesNotResurrectUsage()
    {
        var f = new Fixture(1, BenefitMeasureKind.CONCURRENT, BenefitResetPeriod.NONE);
        await f.Service.ReleaseAsync(f.Input("closed-before-rollout", "old-resource"), default);
        Assert.Equal(0, await f.Service.RegisterExistingConcurrentAsync(new(f.Member.TenantId, f.Member.CompanyId,
            f.Definition.Code, "test-service", ["old-resource"]), default));
        Assert.True((await f.Service.ConsumeAsync(f.Input("new-resource"), default)).Allowed);
    }
    [Fact] public void CalendarMonthUsesConfiguredTimeZone_AndTermUsesPurchasedDates()
    {
        var f = new Fixture(); var zone = TimeZoneInfo.CreateCustomTimeZone("test-zone", TimeSpan.FromHours(7), "test", "test");
        var instant = new DateTimeOffset(2026, 10, 31, 20, 0, 0, TimeSpan.Zero);
        var month = MembershipBenefitPeriods.Resolve(BenefitMeasureKind.COUNTER, BenefitResetPeriod.MONTH, f.Member, f.Term, instant, zone);
        Assert.Equal(new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero), month.Start);
        var term = MembershipBenefitPeriods.Resolve(BenefitMeasureKind.COUNTER, BenefitResetPeriod.TERM, f.Member, f.Term, instant, zone);
        Assert.Equal(f.Term.StartsAt, term.Start); Assert.Equal(f.Term.EndsAt, term.End);
    }
    [Fact] public async Task Suspension_blocks_replayed_consumption_but_allows_compensation_and_other_tenants()
    {
        var f = new Fixture(1, BenefitMeasureKind.CONCURRENT, BenefitResetPeriod.NONE);
        var input = f.Input("create", "resource");
        await f.Service.ConsumeAsync(input, default);
        f.Tenant.Suspended = f.Member.TenantId;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(input, default));
        Assert.Equal("TENANT_NOT_ACTIVE", error.Code);
        Assert.Equal(0, (await f.Service.ReleaseAsync(f.Input("release", "resource"), default)).Used);
        Assert.Equal(TargetTenantState.ACTIVE, await MembershipRules.TenantAsync(f.Tenant, Guid.NewGuid(), default));
    }
    public sealed class ActiveTenant : ITargetTenantValidation
    {
        public Guid? Suspended;
        public Task<TargetTenantState> ValidateAsync(Guid tenant, CancellationToken ct) =>
            Task.FromResult(Suspended == tenant ? TargetTenantState.NOT_ACTIVE : TargetTenantState.ACTIVE);
    }
}
