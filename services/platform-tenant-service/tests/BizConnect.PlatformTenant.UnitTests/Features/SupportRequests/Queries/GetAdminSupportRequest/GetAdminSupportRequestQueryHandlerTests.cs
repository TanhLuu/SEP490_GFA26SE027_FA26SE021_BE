using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetAdminSupportRequest;

public sealed class GetAdminSupportRequestQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public GetAdminSupportRequestQueryHandlerTests()
    {
        
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    [Fact]
    public async Task ReturnsAuthorizedRequest()
    {
        var result = await new GetAdminSupportRequestQueryHandler(_w.Actions()).Handle(new(_request.SupportRequestId), default);

        Assert.Equal(_request.SupportRequestId, result.SupportRequestId);
        Assert.Equal(0, _w.Store.Saves);
    }

}
