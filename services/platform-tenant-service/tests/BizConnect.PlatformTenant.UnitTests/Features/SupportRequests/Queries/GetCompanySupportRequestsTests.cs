using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-018-05 Reopen and track submitted requests
public sealed class GetCompanySupportRequestsTests
{
    private readonly FakeSupportStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly SupportRequest _request;
    public GetCompanySupportRequestsTests()
    {
        _actor.IsSuperAdmin = false; _actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact, UnitCase("FN-018-05", "UTCID01", "N", Pre = "Own company request plus a request of another company", Input = "Owned company support page",
        Return = "Foreign company rows excluded", Exception = "None")]
    public async Task FN018_05_UTCID01_ListsOnlyCurrentCompanyRequests()
    {
        _store.Requests.Add(SupportRequestRules.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Foreign", "Private", TestData.Now));

        var result = await new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(_request.SupportRequestId, Assert.Single(result.Items).SupportRequestId);
    }

    private Task<PagedResponse<SupportRequestListItemResponse>> List(Guid company, int size = 10) =>
        new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(company, 1, size), default);

}
