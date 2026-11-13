using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests;

// FN-018-02 View requests and start handling
// FN-018-04 Resolve a request
// FN-018-04 Resolve request
public sealed class SupportRequestsActionsTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public SupportRequestsActionsTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Reply(SupportReplyInput input, string action = "REPLY", Guid? tenant = null) =>
        new ApplySupportConversationActionCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(tenant, _request.SupportRequestId, action, input), default);

    [Fact, UnitCase("FN-018-04", "UTCID01", "N", Pre = "Receiver already started handling", Input = "Resolution with current version",
        Return = "Resolution, message and notice saved", Exception = "None")]
    public async Task FN018_04_UTCID01_ReceiverResolvesInProgressRequest()
    {
        _request.Reply(true);

        var result = await Reply(new(Guid.NewGuid(), 0, "Solved"), "RESOLVE");

        Assert.Equal((SupportRequestStatus.RESOLVED, "Solved", _w.Clock.Now), (result.Status, result.ResolutionText, result.ResolvedAt));
        Assert.Equal(SupportMessageKind.RESOLVE, Assert.Single(_w.Store.Messages).Kind);
    }

    [Fact, UnitCase("FN-018-04", "UTCID03", "N", Pre = "Request still OPEN (no reply yet)", Input = "Resolve with an empty note",
        Return = "Resolved at once; standard closing note saved", Exception = "None")]
    public async Task FN018_04_UTCID03_ReceiverEndsOpenRequestWithoutNote()
    {
        var result = await Reply(new(Guid.NewGuid(), 0, ""), "RESOLVE");

        Assert.Equal((SupportRequestStatus.RESOLVED, SupportRules.DefaultResolution), (result.Status, result.ResolutionText));
        Assert.Equal(SupportRules.DefaultResolution, Assert.Single(_w.Store.Messages).Body);
    }

    [Fact, UnitCase("FN-018-04", "UTCID04", "A", Pre = "Caller is not a Super Admin", Input = "Resolution in the platform workspace", Return = "Not resolved", Exception = "ForbiddenException")]
    public async Task FN018_04_UTCID04_OnlySuperAdminResolvesPlatformRequests()
    {
        _request.Reply(true);
        _w.Actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Reply(new(Guid.NewGuid(), 0, "Solved"), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID07", "B", Pre = "Request IN_PROGRESS", Input = "Resolution text of 8001 characters (max 8000)", Return = "Not resolved", Exception = "ApplicationValidationException")]
    public async Task FN018_04_UTCID07_ResolutionOver8000IsRejected()
    {
        _request.Reply(true);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Reply(new(Guid.NewGuid(), 0, new string('r', 8001)), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID05", "A", Pre = "Request IN_PROGRESS at version 0", Input = "Resolution with version 5 (stale)", Return = "Not resolved", Exception = "ConflictException")]
    public async Task FN018_04_UTCID05_StaleResolutionIsRejected()
    {
        _request.Reply(true);

        await Assert.ThrowsAsync<ConflictException>(() => Reply(new(Guid.NewGuid(), 5, "Solved"), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }
}
