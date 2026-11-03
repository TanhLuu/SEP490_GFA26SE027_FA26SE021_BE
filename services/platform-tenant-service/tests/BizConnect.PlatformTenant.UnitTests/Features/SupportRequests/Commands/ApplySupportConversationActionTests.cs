using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange messages and add photos
public sealed class ApplySupportConversationActionTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplySupportConversationActionTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplySupportConversationActionCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(null, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact, UnitCase("FN-018-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Current version and unique reply identity",
        Return = "Reply, notice and version saved once", Exception = "None")]
    public async Task FN018_03_UTCID04_RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.IN_PROGRESS, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }
}
