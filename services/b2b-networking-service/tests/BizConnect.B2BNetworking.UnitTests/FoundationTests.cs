using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class FoundationTests
{
    [Fact]
    public async Task MissingTrustedIdentity_FailsBeforeRepositoryAccess()
    {
        var repository = new DirectoryStub();
        var failure = await Assert.ThrowsAsync<RequestFailure>(() =>
            new DirectoryAuthorization(new ActorStub(), repository).AuthorizeAsync(Guid.NewGuid(), default));
        Assert.Equal(401, failure.Status);
        Assert.Equal(0, repository.MembershipReads);
    }

    [Fact]
    public void Company_HigherVersionAppliesAuthoritativeValues()
    {
        var id = Guid.NewGuid();
        var stored = new CompanySearchProjection { CompanyId = id, DisplayName = "Old", SourceVersion = 1 };
        Assert.True(stored.Apply(new CompanySearchProjection
        {
            CompanyId = id,
            DisplayName = "New",
            Description = "Updated",
            Status = "SUSPENDED",
            ProfileVisibility = "PRIVATE",
            SourceVersion = 2,
            UpdatedAt = DateTimeOffset.UtcNow
        }));
        Assert.Equal("New", stored.DisplayName);
        Assert.Equal("SUSPENDED", stored.Status);
        Assert.Equal("PRIVATE", stored.ProfileVisibility);
        Assert.Equal(2, stored.SourceVersion);
    }

    [Fact]
    public void Company_StaleAndEqualVersionsCannotDowngrade()
    {
        var stored = new CompanySearchProjection { CompanyId = Guid.NewGuid(), DisplayName = "Latest", SourceVersion = 7 };
        foreach (var version in new long[] { 6, 7 })
        {
            Assert.False(stored.Apply(new CompanySearchProjection { CompanyId = stored.CompanyId, DisplayName = "Wrong", SourceVersion = version }));
            Assert.Equal("Latest", stored.DisplayName);
            Assert.Equal(7, stored.SourceVersion);
        }
    }

    [Fact]
    public void Capability_StaleAndEqualVersionsCannotResurrectArchivedData()
    {
        var stored = new CompanyCapabilityProjection { CapabilityId = Guid.NewGuid(), Status = "ARCHIVED", SourceVersion = 5 };
        foreach (var version in new long[] { 4, 5 })
            Assert.False(stored.Apply(new CompanyCapabilityProjection { CapabilityId = stored.CapabilityId, Status = "ACTIVE", SourceVersion = version }));
        Assert.Equal("ARCHIVED", stored.Status);
        Assert.True(stored.Apply(new CompanyCapabilityProjection { CapabilityId = stored.CapabilityId, Status = "ACTIVE", SourceVersion = 6 }));
        Assert.Equal("ACTIVE", stored.Status);
    }

    [Fact]
    public async Task Membership_PreservesSourceScopeAndAuthorizationRequiresEligibility()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        var membership = new CompanyMembershipProjection { MembershipId = Guid.NewGuid(), SourceVersion = 1 };
        Assert.True(membership.Apply(new CompanyMembershipProjection
        {
            MembershipId = membership.MembershipId,
            TenantId = tenant,
            CompanyId = company,
            Status = "ACTIVE",
            SourceVersion = 2
        }));
        Assert.Equal(tenant, membership.TenantId);
        Assert.Equal(company, membership.CompanyId);
        Assert.False(membership.Apply(new CompanyMembershipProjection { MembershipId = membership.MembershipId, Status = "EXPIRED", SourceVersion = 1 }));
        var actor = new ActorStub { AccountId = Guid.NewGuid(), CompanyId = company, Role = "BUSINESS_OWNER", ScopeType = "COMPANY" };
        var repository = new DirectoryStub { Eligible = true };
        Assert.True((await new DirectoryAuthorization(actor, repository).AuthorizeAsync(tenant, default)).EligibleMember);
        repository.Eligible = false;
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => new DirectoryAuthorization(actor, repository).AuthorizeAsync(tenant, default))).Status);
        actor.Role = "ASSOCIATION_ADMIN";
        Assert.Equal("B2B_PERMISSION_CATALOG_DEPENDENCY", (await Assert.ThrowsAsync<RequestFailure>(() =>
            new DirectoryAuthorization(actor, repository).AuthorizeAsync(tenant, default))).Code);
    }

    [Fact]
    public void Visibility_DeniesUnknownInactivePrivateAndUnprovenConnections()
    {
        Assert.True(DiscoveryVisibility.CanSee("ACTIVE", "PUBLIC", false, false));
        Assert.True(DiscoveryVisibility.CanSee("ACTIVE", "MEMBERS_ONLY", false, true));
        Assert.False(DiscoveryVisibility.CanSee("ACTIVE", "MEMBERS_ONLY", false, false));
        foreach (var visibility in new[] { "PRIVATE", "CONNECTED_ONLY", "UNKNOWN" })
            Assert.False(DiscoveryVisibility.CanSee("ACTIVE", visibility, false, true));
        foreach (var status in new[] { "SUSPENDED", "DEACTIVATED", "UNKNOWN" })
            Assert.False(DiscoveryVisibility.CanSee(status, "PUBLIC", true, true));
        Assert.True(DiscoveryVisibility.CanSee("ACTIVE", "PRIVATE", true, true));
        Assert.True(DiscoveryVisibility.CanSee("ACTIVE", "CONNECTED_ONLY", true, true));
        Assert.False(DiscoveryVisibility.CanSee("ACTIVE", "UNKNOWN", true, true));
    }

    [Fact]
    public void Pagination_RejectsInvalidSizesAndOverflow()
    {
        foreach (var pagination in new[] { new Pagination(0), new Pagination(1, 0), new Pagination(1, 101), new Pagination(int.MaxValue, 100) })
            Assert.Equal(400, Assert.Throws<RequestFailure>(() => pagination.Offset).Status);
        Assert.Equal(100, new Pagination(2, 100).Offset);
        Assert.Equal(0, new Pagination().Offset);
    }

    [Fact]
    public async Task ProjectionHandler_UsesInboxBoundaryForDuplicateEventId()
    {
        var processor = new InboxStub();
        var repository = new ProjectionStub();
        var handler = new UpsertCompanySearchProjectionHandler(repository, processor);
        var now = DateTimeOffset.UtcNow;
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), "test.company", "test.producer", null, null, 1, "{}", now);
        var command = new UpsertCompanySearchProjectionCommand(envelope, Guid.NewGuid(), "Company", null, null, "PUBLIC", "ACTIVE", 1, now);
        Assert.Equal(ProjectionResult.Processed, await handler.Handle(command, default));
        Assert.Equal(ProjectionResult.Duplicate, await handler.Handle(command with { SourceVersion = 10 }, default));
        Assert.Equal(1, repository.Writes);
    }

    private sealed class ActorStub : ICurrentActor
    {
        public Guid? AccountId { get; set; }
        public string? Role { get; set; }
        public string? ScopeType { get; set; }
        public Guid? TenantId { get; set; }
        public Guid? CompanyId { get; set; }
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }

    private sealed class DirectoryStub : ICompanyDirectoryRepository
    {
        public bool Eligible { get; set; }
        public int MembershipReads { get; private set; }
        public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken)
        {
            MembershipReads++;
            return Task.FromResult(Eligible);
        }
        public Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class InboxStub : IIntegrationEventProcessor
    {
        private readonly HashSet<Guid> events = [];
        public async Task<ProjectionResult> ProcessAsync(IntegrationEnvelope envelope, Func<CancellationToken, Task> mutation, CancellationToken cancellationToken)
        {
            if (!events.Add(envelope.EventId)) return ProjectionResult.Duplicate;
            await mutation(cancellationToken);
            return ProjectionResult.Processed;
        }
    }

    private sealed class ProjectionStub : IProjectionRepository
    {
        public int Writes { get; private set; }
        public Task UpsertAsync(CompanySearchProjection projection, CancellationToken cancellationToken) { Writes++; return Task.CompletedTask; }
        public Task UpsertAsync(CompanyCapabilityProjection projection, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task UpsertAsync(CompanyMembershipProjection projection, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ReplaceIndustriesAsync(Guid companyId, IReadOnlyList<CompanyIndustryProjection> industries, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
