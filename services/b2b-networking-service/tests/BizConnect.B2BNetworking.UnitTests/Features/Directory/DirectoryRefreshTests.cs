using BizConnect.B2BNetworking.Application.Behaviors;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Directory;

/// <summary>A directory answer names companies of one association, so only that association's companies are read again.</summary>
public sealed class DirectoryRefreshTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Company = Guid.NewGuid();

    public static TheoryData<object> DirectoryRequests => new()
    {
        new SearchCompaniesQuery(Tenant), new GetCompanyDirectoryProfileQuery(Tenant, Guid.NewGuid()),
        new SearchBusinessNeedsQuery(Tenant), new GetBusinessNeedQuery(Guid.NewGuid(), TenantId: Tenant)
    };

    [Theory, MemberData(nameof(DirectoryRequests))]
    public async Task ADirectoryRequestRefreshesItsAssociationOnly(object request)
    {
        Authority source = await RunAsync((dynamic)request);
        Assert.Equal(Tenant, Assert.Single(source.Directories));
    }

    [Fact]
    public async Task ReadingOnesOwnNeedRefreshesNoDirectory() =>
        Assert.Empty((await RunAsync(new GetBusinessNeedQuery(Guid.NewGuid(), Company))).Directories);

    private static async Task<Authority> RunAsync<TRequest>(TRequest request) where TRequest : notnull
    {
        var source = new Authority();
        await new CompanyAuthorityBehavior<TRequest, bool>(TestActor.Owner(Company), source).Handle(request, _ => Task.FromResult(true), default);
        return source;
    }
}
