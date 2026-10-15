using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BusinessNeedTests
{
    [Fact]
    public async Task BusinessNeed_Policies_And_Lifecycle_AreEnforced()
    {
        // Creation: Validates Canonical Values Window And Normalizes Scopes
        {
            foreach (var type in BusinessNeedPolicy.NeedTypes)
            {
                var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details() with { NeedType = type }, [], Now);
                Assert.Equal("DRAFT", need.Status);
                Assert.Equal(0, need.Version);
                Assert.Equal("Need title", need.Title);
            }
            var scope = Guid.NewGuid();
            var scoped = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details("ASSOCIATION_SCOPED"), [scope, scope], Now);
            Assert.Single(scoped.Scopes);
            foreach (var invalid in new[] { Details() with { Title = " " }, Details() with { Title = new string('a', 251) },
                Details() with { Description = "" }, Details() with { NeedType = "FIND_PARTNER" }, Details("CONNECTED_ONLY"),
                Details() with { ValidFrom = Now, ValidUntil = Now } })
                Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(invalid, []));
            Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details(), [Guid.Empty]));
            var offset = Details() with { ValidFrom = Now.ToOffset(TimeSpan.FromHours(7)) };
            Assert.Equal(TimeSpan.Zero, BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), offset, [], Now).ValidFrom!.Value.Offset);
        }
        // Ownership: Requires Trusted Business Owner Of Exact Company
        {
            var company = Guid.NewGuid();
            var actor = new Actor { AccountId = Guid.NewGuid(), CompanyId = company };
            Assert.Equal(actor.AccountId, BusinessNeedAuthorization.RequireCompanyOwner(actor, company));
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, Guid.NewGuid())).Status);
            actor.Role = "ASSOCIATION_ADMIN";
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, company)).Status);
            actor.AccountId = null;
            Assert.Equal(401, Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, company)).Status);
        }
        // Scope Eligibility: Requires Every Active Membership And Active Company
        {
            var company = Guid.NewGuid();
            var tenant = Guid.NewGuid();
            var repository = new Repository { Active = true };
            var mutations = new BusinessNeedMutations(new Actor { AccountId = Guid.NewGuid(), CompanyId = company },
                repository, new UnitOfWork(), new Outbox(), new Clock());
            Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details("ASSOCIATION_SCOPED"), []));
            repository.Eligible.Add(tenant);
            var command = new CreateBusinessNeedCommand(company, Details("ASSOCIATION_SCOPED"), [tenant, Guid.NewGuid()]);
            Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => mutations.CreateAsync(command, default))).Status);
            Assert.Equal(0, repository.Adds);
            var created = await mutations.CreateAsync(command with { AssociationScopeTenantIds = [tenant] }, default);
            Assert.Equal("DRAFT", created.Status);
            Assert.Single(created.AssociationScopeTenantIds);
            repository.Active = false;
            Assert.Equal("ACTIVE_COMPANY_PROJECTION_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() =>
                mutations.CreateAsync(command with { AssociationScopeTenantIds = [tenant] }, default))).Code);
        }
        // Private And Association Visibility: Require Effective Active And Eligible Scope
        {
            Assert.False(Visible("PRIVATE"));
            Assert.True(Visible("ASSOCIATION_SCOPED"));
            Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", "ASSOCIATION_SCOPED", true, true, false, true, null, null, Now));
            Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", "ASSOCIATION_SCOPED", true, true, true, false, null, null, Now));
            Assert.False(BusinessNeedPolicy.CanDiscover("PAUSED", "ASSOCIATION_SCOPED", true, true, true, true, null, null, Now));
            Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", "ASSOCIATION_SCOPED", false, true, true, true, null, null, Now));
        }
        // Cross Association And Public: Never Bypass Explicit Scopes
        {
            foreach (var visibility in new[] { "CROSS_ASSOCIATION_OPT_IN", "PUBLIC" })
            {
                Assert.True(Visible(visibility));
                Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", visibility, true, false, true, true, null, null, Now));
            }
            Assert.False(Visible("UNKNOWN"));
            Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(Details("CROSS_ASSOCIATION_OPT_IN"), []));
            Assert.Empty(BusinessNeedPolicy.Validate(Details("PUBLIC"), []));
        }
        // Lifecycle: Explicit Transitions And Terminal States Are Enforced
        {
            var need = Need();
            Assert.Throws<BusinessNeedRuleViolation>(() => need.Pause(0, Now));
            need.Activate(0, Now); need.Pause(1, Now); need.Activate(2, Now);
            need.Update(Details(), [], 3, Now);
            need.Close(4, Now);
            Assert.Equal("CLOSED", need.Status);
            Assert.Equal(5, need.Version);
            Assert.Throws<BusinessNeedRuleViolation>(() => need.Activate(5, Now));
            Assert.Throws<BusinessNeedRuleViolation>(() => need.Close(5, Now));
            Assert.Throws<BusinessNeedRuleViolation>(() => need.Update(Details(), [], 5, Now));
            var draft = Need(); draft.Close(0, Now);
            var paused = Need(); paused.Activate(0, Now); paused.Pause(1, Now); paused.Close(2, Now);
            // Models a persisted terminal EXPIRED row without introducing a scheduler.
            typeof(BusinessNeed).GetProperty(nameof(BusinessNeed.Status))!.SetValue(draft, "EXPIRED");
            Assert.Throws<BusinessNeedRuleViolation>(() => draft.Activate(1, Now));
            Assert.Throws<BusinessNeedRuleViolation>(() => draft.Update(Details(), [], 1, Now));
        }
        // Stale Expected Version: Conflicts Before Changing Fields Or Scopes
        {
            var need = Need();
            need.Update(Details() with { Title = "Latest" }, [], 0, Now);
            var failure = Assert.Throws<BusinessNeedRuleViolation>(() =>
                need.Update(Details() with { Title = "Stale" }, [Guid.NewGuid()], 0, Now));
            Assert.True(failure.Conflict);
            Assert.Equal("Latest", need.Title);
            Assert.Empty(need.Scopes);
            Assert.Equal(1, need.Version);
            Assert.False(Assert.Throws<BusinessNeedRuleViolation>(() => need.CheckVersion(-1)).Conflict);
        }
        // Effective Window: Start Is Inclusive And End Exclusive Without Status Worker
        {
            Assert.True(BusinessNeedPolicy.IsEffective(Now, Now.AddMinutes(1), Now));
            Assert.False(BusinessNeedPolicy.IsEffective(null, Now, Now));
            Assert.False(BusinessNeedPolicy.IsEffective(Now.AddMinutes(1), null, Now));
            Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", "PUBLIC", true, true, true, true, null, Now, Now));
            var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details() with { ValidUntil = Now }, [], Now);
            Assert.Throws<BusinessNeedRuleViolation>(() => need.Activate(0, Now));
            Assert.Equal("DRAFT", need.Status);
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
    private static BusinessNeedDetails Details(string visibility = "PRIVATE") => new("  Need title  ", "Description", "BUY", visibility);
    private static BusinessNeed Need() => BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), Details(), [], Now);

    private static bool Visible(string visibility) => BusinessNeedPolicy.CanDiscover("ACTIVE", visibility, true, true, true, true, null, null, Now);
    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; set; }
        public Guid? CompanyId { get; set; }
        public string? Role { get; set; } = "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY";
        public Guid? TenantId => null;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private sealed class UnitOfWork : IBusinessNeedUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct) => operation(ct);
    }
    private sealed class Outbox : IOutboxRepository
    {
        public Task AddAsync(OutboxMessage message, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task MarkPublishedAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public Task MarkFailedAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Repository : IBusinessNeedRepository
    {
        public bool Active { get; set; }
        public HashSet<Guid> Eligible { get; } = [];
        public int Adds { get; private set; }
        public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) => Task.FromResult(Active);
        public Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult(tenantIds.All(Eligible.Contains));
        public void Add(BusinessNeed need) => Adds++;
        public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
    }
}
