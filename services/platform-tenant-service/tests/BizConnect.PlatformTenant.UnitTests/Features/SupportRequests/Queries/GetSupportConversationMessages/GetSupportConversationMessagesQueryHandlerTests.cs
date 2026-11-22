using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetSupportConversationMessages;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetSupportConversationMessages;

public sealed class GetSupportConversationMessagesQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task PlatformAdminReturnsMessages()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = null;
        _w.Store.Requests.Add(req);
        _w.Actor.IsSuperAdmin = true;

        var handler = new GetSupportConversationMessagesQueryHandler(_w.Store, _w.Access(), _w.Actor, _w.Actions());
        var res = await handler.Handle(new(null, req.SupportRequestId, 1, 10), default);

        Assert.NotNull(res);
    }

    [Fact]
    public async Task InvalidPaginationThrows()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = null;
        _w.Store.Requests.Add(req);
        _w.Actor.IsSuperAdmin = true;

        var handler = new GetSupportConversationMessagesQueryHandler(_w.Store, _w.Access(), _w.Actor, _w.Actions());

        await Assert.ThrowsAsync<ApplicationValidationException>(
            () => handler.Handle(new(null, req.SupportRequestId, 0, 10), default));
    }
}
