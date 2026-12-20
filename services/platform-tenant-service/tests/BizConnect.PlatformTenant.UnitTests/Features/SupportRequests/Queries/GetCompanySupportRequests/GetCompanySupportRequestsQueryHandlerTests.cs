using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetCompanySupportRequests;

/// <summary>
/// Exclude private support requests belonging to another company.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetCompanySupportRequestsQueryHandlerTests
{
    private readonly FakeSupportStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly SupportRequest _request;
    public GetCompanySupportRequestsQueryHandlerTests()
    {
        _actor.IsSuperAdmin = false; _actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact]
    public async Task ListsOnlyCurrentCompanyRequests()
    {
        _store.Requests.Add(SupportRequestRules.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Foreign", "Private", TestData.Now));

        var result = await new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(_request.SupportRequestId, Assert.Single(result.Items).SupportRequestId);
    }

    private Task<PagedResponse<SupportRequestListItemResponse>> List(Guid company, int size = 10) =>
        new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(company, 1, size), default);

}
