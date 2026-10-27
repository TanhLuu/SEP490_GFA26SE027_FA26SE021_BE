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
        public readonly MembershipPackageVersion Version;
        public readonly string Code;
        public readonly MembershipAllowanceService Service;
        public Fixture(long? limit = 2, bool concurrent = false)
        {
            Code = concurrent ? PackageAllowances.OpenNeeds : PackageAllowances.Connections;
            Member = new() { MembershipId=Guid.NewGuid(), TenantId=Guid.NewGuid(),CompanyId=Guid.NewGuid(),Status=MembershipStatus.ACTIVE,CreatedAt=Clock.Now.AddDays(-5) };
            Term = new() { SubscriptionId=Guid.NewGuid(),MembershipId=Member.MembershipId,PackageVersionId=Guid.NewGuid(),Status=PackageSubscriptionStatus.PAID,StartsAt=Clock.Now.AddDays(-2),EndsAt=Clock.Now.AddYears(1) };
            Version = new() { PackageVersionId=Term.PackageVersionId,ConnectionRequestsPerMonth=limit,MaxOpenBusinessNeeds=limit };
            Store.Rows.AddRange([new Company { CompanyId=Member.CompanyId,Status=CompanyStatus.ACTIVE },Member,Term,Version]);
            Service=new(Store,new Actor(),Clock,Tenant,new AiUsageFixture());
        }
        public AllowanceConsumeInput Input(string key,string? reference=null) =>
            new(Member.TenantId,Member.CompanyId,Code,1,key,"b2b-networking-service",reference??key);
    }
    [Fact] public async Task FourFieldsHaveOneSourceAndNoTechnicalCountingControls()
    {
        var fields=await new Fixture().Service.FieldsAsync(default);
        Assert.Equal(4, fields.Count);
        Assert.Equal(4, fields.Select(x=>x.FieldName).Distinct().Count());
        Assert.Contains(fields,x=>x.FieldName=="aiQuestionsPerMonth"&&x.Hint.Contains("gói hiệp hội"));
    }

    [Fact] public async Task ParallelRequestsNeverExceedLimit_AndReplayHasOriginalResult()
    {
        var f = new Fixture();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => f.Service.ConsumeAsync(f.Input(i.ToString()), default)));
        Assert.Equal(2, results.Count(x => x.Allowed)); Assert.All(results.Where(x => !x.Allowed), x => Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", x.Code));
        var replay = await f.Service.ConsumeAsync(f.Input("0"), default); Assert.Equal(results[0] with { Duplicate = true }, replay);
        Assert.Equal(2, f.Store.Rows.OfType<MembershipAllowanceUsage>().Sum(x => x.Quantity));
        await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(f.Input("0") with { SourceReference = "another" }, default));
    }
    [Fact] public async Task MonthResetAndTenantIsolationUseCurrentPeriodOnly()
    {
        var f = new Fixture(1); Assert.True((await f.Service.ConsumeAsync(f.Input("oct"), default)).Allowed);
        f.Clock.Now = f.Clock.Now.AddMonths(1); Assert.True((await f.Service.ConsumeAsync(f.Input("nov"), default)).Allowed);
        var usage = await f.Service.ReadUsageAsync(f.Member.TenantId, f.Member.CompanyId, default);
        Assert.Equal(1, Assert.Single(usage.Allowances,x=>x.FieldName=="connectionRequestsPerMonth").Used);
        await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(f.Input("foreign") with { TenantId = Guid.NewGuid() }, default));
    }
    [Fact] public async Task ConcurrentReleaseIsIdempotent_CompensationAllowsRetryWithoutDoubleCharge()
    {
        var f = new Fixture(1, concurrent:true);
        Assert.True((await f.Service.ConsumeAsync(f.Input("create", "resource"), default)).Allowed);
        var release = f.Input("release", "resource");
        Assert.Equal(0, (await f.Service.ReleaseAsync(release, default)).Used);
        Assert.Equal(0, (await f.Service.ReleaseAsync(release, default)).Used);
        Assert.True((await f.Service.ConsumeAsync(f.Input("create", "resource"), default)).Allowed);
        await f.Service.ReleaseAsync(release, default); // Replay cannot release the new reservation.
        Assert.Equal(1, f.Store.Rows.OfType<MembershipAllowanceUsage>().Sum(x => x.Quantity));
    }
    [Fact] public async Task ZeroDisablesAndNullIsUnlimitedWhileReplayKeepsCapturedLimit()
    {
        var f=new Fixture(2);
        var first=await f.Service.ConsumeAsync(f.Input("one"),default);
        f.Version.ConnectionRequestsPerMonth=null;
        Assert.Null((await f.Service.ConsumeAsync(f.Input("two"),default)).Limit);
        var replay=await f.Service.ConsumeAsync(f.Input("one"),default);
        Assert.Equal(first with {Duplicate=true},replay);
        f.Version.ConnectionRequestsPerMonth=0;
        Assert.Equal("MEMBERSHIP_BENEFIT_NOT_INCLUDED",(await f.Service.ConsumeAsync(f.Input("three"),default)).Code);
    }
    [Fact] public async Task ExistingConcurrentResourcesCanExceedNewLimit_ThenNewActionsAreDenied()
    {
        var f = new Fixture(1, concurrent:true);
        var baseline = new AllowanceBaselineInput(f.Member.TenantId, f.Member.CompanyId, f.Code, "b2b-networking-service", ["legacy-a", "legacy-b"]);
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
        var f = new Fixture(1, concurrent:true);
        await f.Service.ReleaseAsync(f.Input("closed-before-rollout", "old-resource"), default);
        Assert.Equal(0, await f.Service.RegisterExistingConcurrentAsync(new(f.Member.TenantId, f.Member.CompanyId,
            f.Code, "b2b-networking-service", ["old-resource"]), default));
        Assert.True((await f.Service.ConsumeAsync(f.Input("new-resource"), default)).Allowed);
    }
    [Fact] public void CalendarMonthIsVietnamAndOpenPostsUseTheMembershipWindow()
    {
        var f=new Fixture();var instant=DateTimeOffset.Parse("2026-10-31T20:00:00Z");
        var month=MembershipAllowanceFields.Period(PackageAllowances.Find(PackageAllowances.Connections)!,f.Member,instant);
        Assert.Equal(DateTimeOffset.Parse("2026-10-31T17:00:00Z"),month.Start);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T17:00:00Z"),month.End);
        var open=MembershipAllowanceFields.Period(PackageAllowances.Find(PackageAllowances.OpenNeeds)!,f.Member,instant);
        Assert.Equal(f.Member.CreatedAt,open.Start);Assert.Null(open.End);
    }
    [Fact] public async Task Suspension_blocks_replayed_consumption_but_allows_compensation_and_other_tenants()
    {
        var f = new Fixture(1, concurrent:true);
        var input = f.Input("create", "resource");
        await f.Service.ConsumeAsync(input, default);
        f.Tenant.Suspended = f.Member.TenantId;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Service.ConsumeAsync(input, default));
        Assert.Equal("TENANT_NOT_ACTIVE", error.Code);
        Assert.Equal(0, (await f.Service.ReleaseAsync(f.Input("release", "resource"), default)).Used);
        Assert.Equal(TargetTenantState.ACTIVE, await MembershipRules.TenantAsync(f.Tenant, Guid.NewGuid(), default));
    }
    [Theory]
    [InlineData(0, null, false)]
    [InlineData(10, 0L, false)]
    [InlineData(10, 1L, true)]
    public async Task AllowanceOverviewNeedsAiPolicyOnlyWhenQuestionsAreGranted(long platformCap, long? packageCap, bool enabled)
    {
        var f = new Fixture(); f.Version.AiQuestionsPerMonth = packageCap;
        var ai = new LimitsClient { Unavailable = !enabled };
        var service = new MembershipAllowanceService(f.Store, new Actor(), f.Clock, f.Tenant, new AiUsageFixture(platformCap), ai);
        var view = await service.ReadUsageAsync(f.Member.TenantId, f.Member.CompanyId, default);
        Assert.NotEmpty(view.Allowances);
        Assert.Equal(enabled ? 1 : 0, ai.Calls);
        Assert.Equal(enabled ? 8000 : (int?)null, view.MaxQuestionChars);
    }
    private sealed class LimitsClient : IAiAssistantClient
    {
        public bool Unavailable; public int Calls;
        public Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct)
        {
            Calls++;
            if (Unavailable) throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
            return Task.FromResult(8000);
        }
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation,
            AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null) => throw new NotSupportedException();
    }

    public sealed class ActiveTenant : ITargetTenantValidation
    {
        public Guid? Suspended;
        public Task<TargetTenantState> ValidateAsync(Guid tenant, CancellationToken ct) =>
            Task.FromResult(Suspended == tenant ? TargetTenantState.NOT_ACTIVE : TargetTenantState.ACTIVE);
    }
}
