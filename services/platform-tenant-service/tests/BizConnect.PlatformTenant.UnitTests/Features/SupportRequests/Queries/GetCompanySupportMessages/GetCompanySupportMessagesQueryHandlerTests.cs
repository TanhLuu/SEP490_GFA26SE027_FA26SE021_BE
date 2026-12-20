using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportMessages;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetCompanySupportMessages;

/// <summary>
/// Check company ownership before exposing messages in the conversation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetCompanySupportMessagesQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsMessagesForCompanyOwner()
    {
        var companyId = Guid.NewGuid();
        var req = SupportRequestRules.Create(TestData.TenantId, companyId, "Question", "Please assist", TestData.Now);
        req.RequesterCompanyId = companyId;
        _w.Store.Requests.Add(req);

        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        _w.Actor.CompanyId = companyId;

        var handler = new GetCompanySupportMessagesQueryHandler(_w.Store, _w.Store, _w.Actor);
        var res = await handler.Handle(new(companyId, req.SupportRequestId, 1, 10), default);

        Assert.NotNull(res);
    }

    [Fact]
    public async Task NonCompanyOwnerThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetCompanySupportMessagesQueryHandler(_w.Store, _w.Store, _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(Guid.NewGuid(), Guid.NewGuid(), 1, 10), default));
    }
}
