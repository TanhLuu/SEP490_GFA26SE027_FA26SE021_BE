using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateCompanySupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-01 Send a request to the correct handling party
public sealed class CreateCompanySupportRequestTests
{
    private readonly SupportRequestsWorld _w = new();
    public CreateCompanySupportRequestTests()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        _w.Actor.Granted.Add(TenantPermissions.SupportCreate);
    }

    [Fact, UnitCase("FN-018-01", "UTCID01", "N", Pre = "Authenticated business owner with an association relationship", Input = "New support request",
        Return = "Request, initial message and notice stored together", Exception = "None")]
    public async Task FN018_01_UTCID01_CreatesRequestAndOneNotification()
    {
        var result = await new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(TestData.CompanyId, new("Question", "Please assist", TestData.TenantId)), default);

        Assert.Equal("Question", result.Subject);
        Assert.Equal(result.SupportRequestId, Assert.Single(_w.Store.Requests).SupportRequestId);
        Assert.Single(_w.Store.Messages);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-01", "UTCID02", "A", Pre = "No company relationship with selected recipient", Input = "Association-targeted support request",
        Return = "No request stored", Exception = "ForbiddenException")]
    public async Task FN018_01_UTCID02_UnrelatedAssociationCannotReceiveCompanyRequest()
    {
        _w.Store.RelatedTenants.Clear();

        await Assert.ThrowsAsync<ForbiddenException>(() => new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(TestData.CompanyId, new("Question", "Please assist", TestData.TenantId)), default));
        Assert.Empty(_w.Store.Requests);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-01", "UTCID03", "A", Pre = "Wrong company owner or platform workspace", Input = "Support creation",
        Return = "Nothing created", Exception = "ForbiddenException")]
    public async Task FN018_01_UTCID03_RejectsWrongPrincipal()
    {
        _w.Actor.CompanyId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(TestData.CompanyId, new("Question", "Please assist", TestData.TenantId)), default));
        Assert.Empty(_w.Store.Requests);
    }
}
