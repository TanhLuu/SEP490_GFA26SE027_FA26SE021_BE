using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequests;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-018-02 View requests and start handling
public sealed class GetAdminSupportRequestsTests
{
    private readonly FakeSupportStore _store = new();
    private readonly SupportRequest _request;
    public GetAdminSupportRequestsTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    private Task<PagedResponse<SupportRequestListItemResponse>> Read(GetAdminSupportRequestsQuery request, CancellationToken ct = default) =>
        new GetAdminSupportRequestsQueryHandler(_store.Lists).Handle(request, ct);

    [Fact, UnitCase("FN-018-02", "UTCID03", "N", Pre = "Valid stored state", Input = "Existing tenant, page 1",
        Return = "Tenant support page", Exception = "None")]
    public async Task FN018_02_UTCID03_ReturnsTenantScopedPage()
    {
        var result = await Read(new(TestData.TenantId, 1, 10));

        Assert.Equal(_request.SupportRequestId, Assert.Single(result.Items).SupportRequestId);
        Assert.Equal(1, _store.Lists.Reads);
    }
}
