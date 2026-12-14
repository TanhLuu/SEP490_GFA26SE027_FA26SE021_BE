using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries.GetPackage;

public sealed class GetPackageQueryHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact]
    public async Task HydratesAllowancesFromImmutableOffer()
    {
        var package = TestData.Package(_w.Store);

        var result = await new GetPackageQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal((package.PackageId, 10L, 5L), (result.PackageId, result.AiQuestionsPerMonth, result.ConnectionRequestsPerMonth));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Theory]
    [InlineData(100L, 10L)]
    [InlineData(4L, 4L)]
    public async Task ShowsTheQuestionsAMemberReallyGetsUnderThePlatformPlan(long ceiling, long effective)
    {
        var package = TestData.Package(_w.Store);

        var result = await new GetPackageQueryHandler(_w.Actions(), new FakePlatformQuota { Questions = ceiling }).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal((10L, effective), (result.AiQuestionsPerMonth, result.EffectiveAiQuestionsPerMonth));
    }

    [Fact]
    public async Task OpensWithoutTheEffectiveLimitWhenThePlatformCannotBeRead()
    {
        var package = TestData.Package(_w.Store);

        var result = await new GetPackageQueryHandler(_w.Actions(), new FakePlatformQuota { Failure = new HttpRequestException() }).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal((10L, (long?)null), (result.AiQuestionsPerMonth, result.EffectiveAiQuestionsPerMonth));
    }
}
