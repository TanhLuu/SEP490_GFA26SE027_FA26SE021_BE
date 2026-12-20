using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.ApplySupportConversationAction;

/// <summary>
/// A stale conversation version must not overwrite a more recent reply.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ApplySupportConversationActionCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplySupportConversationActionCommandHandlerTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplySupportConversationActionCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(null, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact]
    public async Task RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.IN_PROGRESS, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }


    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        await Apply();
        await Assert.ThrowsAsync<ConflictException>(() => Apply());
    }

}
