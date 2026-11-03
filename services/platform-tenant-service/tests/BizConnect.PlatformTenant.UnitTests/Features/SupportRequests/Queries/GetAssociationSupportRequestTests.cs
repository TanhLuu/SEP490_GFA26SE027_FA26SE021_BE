using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-018-02 View requests and start handling
public sealed class GetAssociationSupportRequestTests
{
    private readonly FakeSupportStore _store = new();
    private readonly TestAccount _actor = new();
    private TenantAccessPolicy Access() => new(_actor);
    private readonly SupportRequest _request;
    public GetAssociationSupportRequestTests()
    {
        _actor.IsSuperAdmin = false; _actor.Roles = ["ASSOCIATION_ADMIN"]; _actor.Granted.UnionWith([TenantPermissions.SupportRead, TenantPermissions.SupportCreate]);
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now, TestData.TenantId);
        _store.Requests.Add(_request);
    }

    [Fact, UnitCase("FN-018-02", "UTCID04", "N", Pre = "Valid stored state", Input = "Owned request id",
        Return = "Support response DTO", Exception = "None")]
    public async Task FN018_02_UTCID04_MapsOwnedRequestToResponse()
    {
        var result = await new GetAssociationSupportRequestQueryHandler(_store, Access(), _actor).Handle(new(TestData.TenantId, _request.SupportRequestId), default);

        Assert.Equal((_request.SupportRequestId, "Question"), (result.SupportRequestId, result.Subject));
    }
}
