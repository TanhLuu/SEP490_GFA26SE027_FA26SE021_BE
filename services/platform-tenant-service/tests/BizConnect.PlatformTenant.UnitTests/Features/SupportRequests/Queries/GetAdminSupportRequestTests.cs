using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-018-02 View requests and accept them for handling
public sealed class GetAdminSupportRequestTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public GetAdminSupportRequestTests()
    {
        
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    [Fact, UnitCase("FN-018-02", "UTCID01", "N", Pre = "Support request visible to SA", Input = "Authorized request id",
        Return = "Mapped support detail", Exception = "None")]
    public async Task FN018_02_UTCID01_ReturnsAuthorizedRequest()
    {
        var result = await new GetAdminSupportRequestQueryHandler(_w.Actions()).Handle(new(_request.SupportRequestId), default);

        Assert.Equal(_request.SupportRequestId, result.SupportRequestId);
        Assert.Equal(0, _w.Store.Saves);
    }

}
