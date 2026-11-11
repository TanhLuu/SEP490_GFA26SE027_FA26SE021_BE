using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange and add photos; FN-018-04 Resolve request
public sealed class SupportConversationGuardTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public SupportConversationGuardTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action, SupportReplyInput input, Guid? request = null) =>
        new ApplySupportConversationActionCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(null, request ?? _request.SupportRequestId, action, input), default);

    [Fact, UnitCase("FN-018-03", "UTCID06", "A", Pre = "SA already replied with client key K", Input = "Reply again with key K but different text",
        Return = "No second message", Exception = "ConflictException (reply key belongs to different content)")]
    public async Task FN018_03_UTCID06_ReusedReplyKeyWithOtherTextIsRejected()
    {
        var key = Guid.NewGuid();
        await Apply("REPLY", new(key, _request.Version, "We are checking"));

        await Assert.ThrowsAsync<ConflictException>(() => Apply("REPLY", new(key, _request.Version, "Something else")));

        Assert.Single(_w.Store.Messages);
    }

    [Fact, UnitCase("FN-018-03", "UTCID07", "A", Pre = "Image id was never uploaded by this account for this request", Input = "Reply with that image id",
        Return = "No message saved", Exception = "ApplicationValidationException (attachments must belong to this request and account)")]
    public async Task FN018_03_UTCID07_ForeignAttachmentIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Apply("REPLY", new(Guid.NewGuid(), _request.Version, "See screenshot", [Guid.NewGuid()])));

        Assert.Empty(_w.Store.Messages);
        Assert.Equal(SupportRequestStatus.OPEN, _request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID06", "A", Pre = "No support request with this id", Input = "SA resolves an unknown request",
        Return = "Nothing saved", Exception = "NotFoundException")]
    public async Task FN018_04_UTCID06_UnknownRequestIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Apply("RESOLVE", new(Guid.NewGuid(), 0, "Done"), Guid.NewGuid()));

        Assert.Equal(0, _w.Store.Saves);
    }
}
