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

    [Fact, UnitCase("FN-018-05", "UTCID01", "N", Pre = "Valid stored state", Input = "Owned company support page",
        Return = "Foreign company rows excluded", Exception = "None")]
    public async Task FN018_05_UTCID01_ListsOnlyCurrentCompanyRequests()
    {
        _store.Requests.Add(SupportRequestRules.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Foreign", "Private", TestData.Now));

        var result = await new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(_request.SupportRequestId, Assert.Single(result.Items).SupportRequestId);
    }

    private Task<PagedResponse<SupportRequestListItemResponse>> List(Guid company, int size = 10) =>
        new GetCompanySupportRequestsQueryHandler(_store.Lists, _actor).Handle(new(company, 1, size), default);

    [Fact, UnitCase("FN-018-05", "UTCID03", "A", Pre = "Owner of company C1", Input = "Support page of another company", Return = "No disclosure", Exception = "ForbiddenException")]
    public Task FN018_05_UTCID03_OtherCompanyIsForbidden() => Assert.ThrowsAsync<ForbiddenException>(() => List(Guid.NewGuid()));

    [Fact, UnitCase("FN-018-05", "UTCID04", "B", Pre = "Owner of company C1", Input = "Page size 101", Return = "No list", Exception = "ApplicationValidationException")]
    public Task FN018_05_UTCID04_PageSizeOver100IsRejected() => Assert.ThrowsAsync<ApplicationValidationException>(() => List(TestData.CompanyId, 101));

    [Fact, UnitCase("FN-018-05", "UTCID05", "A", Pre = "Caller is a Super Admin", Input = "Company support page", Return = "No list (company view only)", Exception = "ForbiddenException")]
    public Task FN018_05_UTCID05_SuperAdminUsesPlatformWorkspace()
    {
        _actor.IsSuperAdmin = true;
        return Assert.ThrowsAsync<ForbiddenException>(() => List(TestData.CompanyId));
    }
}
