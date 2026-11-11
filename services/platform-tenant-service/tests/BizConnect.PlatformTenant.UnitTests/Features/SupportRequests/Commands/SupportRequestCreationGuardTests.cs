using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateCompanySupportRequest;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateTenantSupportRequest;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-01 Send request to the correct handling party
public sealed class SupportRequestCreationGuardTests
{
    private readonly SupportRequestsWorld _w = new();
    public SupportRequestCreationGuardTests() { _w.Actor.IsSuperAdmin = false; _w.Actor.Granted.Add(TenantPermissions.SupportCreate); }

    private Task<SupportRequestResponse> FromAssociation(CreateSupportRequest request)
    {
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        return new CreateTenantSupportRequestCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, request), default);
    }

    private Task<SupportRequestResponse> FromCompany(CreateSupportRequest request, Guid? company = null)
    {
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        return new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(company ?? TestData.CompanyId, request), default);
    }

    private static SupportAttachmentFile Image(int i) => new($"screen-{i}.jpg", "image/jpeg", TestData.SupportImage);

    [Fact, UnitCase("FN-018-01", "UTCID13", "A", Pre = "Association administrator", Input = "Association request addressed to another association",
        Return = "No request stored", Exception = "ApplicationValidationException (association requests go to BizConnect)")]
    public async Task FN018_01_UTCID13_AssociationRequestCannotTargetAnotherAssociation()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => FromAssociation(new("Question", "Please assist", Guid.NewGuid())));
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-018-01", "UTCID14", "A", Pre = "Association is CLOSED", Input = "New association support request",
        Return = "No request stored", Exception = "ConflictException (support not available in this status)")]
    public async Task FN018_01_UTCID14_ClosedAssociationCannotOpenRequest()
    {
        _w.Store.Tenant = TestData.Tenant(TenantStatus.CLOSED);

        await Assert.ThrowsAsync<ConflictException>(() => FromAssociation(new("Question", "Please assist")));
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-018-01", "UTCID15", "A", Pre = "Business owner of company A", Input = "Support request on behalf of company B",
        Return = "No request stored", Exception = "ForbiddenException (company owner is required)")]
    public async Task FN018_01_UTCID15_OwnerCannotSendForAnotherCompany()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => FromCompany(new("Question", "Please assist"), Guid.NewGuid()));
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-018-01", "UTCID16", "B", Pre = "A request accepts at most 3 images", Input = "Request with 3 images, then with 4 images",
        Return = "3 images stored with the request; 4 images rejected", Exception = "ApplicationValidationException for 4 images")]
    public async Task FN018_01_UTCID16_ImageCountUpperBoundary()
    {
        await FromCompany(new("Question", "Please assist", TestData.TenantId) { Files = [Image(1), Image(2), Image(3)] });
        Assert.Equal(3, _w.Files.Stored.Count);

        await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            FromCompany(new("Question", "Please assist", TestData.TenantId) { Files = [Image(1), Image(2), Image(3), Image(4)] }));
        Assert.Equal(1, _w.Store.Saves);
        Assert.Equal(3, _w.Files.Stored.Count);
    }
}
