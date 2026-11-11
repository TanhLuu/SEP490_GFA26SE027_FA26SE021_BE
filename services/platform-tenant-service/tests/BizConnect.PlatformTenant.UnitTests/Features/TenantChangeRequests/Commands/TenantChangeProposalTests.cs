using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CreateTenantChangeRequest;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.SubmitTenantChangeRequest;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UpdateTenantChangeRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-02 Create, edit and submit a change request
public sealed class TenantChangeProposalTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public TenantChangeProposalTests() { _w.Actor.IsSuperAdmin = false; _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeRequestView> Create(TenantChangeRequestInput input) =>
        new CreateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, input), default);
    private Task<TenantChangeRequestView> Update(TenantChangeRequest row, TenantChangeRequestUpdate input) =>
        new UpdateTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, input), default);
    private Task<TenantChangeRequestView> Submit(TenantChangeRequest row, long version) =>
        new SubmitTenantChangeRequestCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, Gate()).Handle(new(TestData.TenantId, row.RequestId, new TenantChangeVersion(version)), default);

    [Fact, UnitCase("FN-014-02", "UTCID09", "A", Pre = "Association administrator", Input = "Reason 'Too short' (9 characters)",
        Return = "No request created", Exception = "ApplicationValidationException CHANGE_REQUEST_REASON_REQUIRED")]
    public async Task FN014_02_UTCID09_ReasonIsTooShort()
    {
        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(new("Too short", DisplayName: "Renamed association")));

        Assert.Equal("CHANGE_REQUEST_REASON_REQUIRED", error.Code);
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-014-02", "UTCID10", "A", Pre = "Association administrator", Input = "Display name equal to the current one, nothing else",
        Return = "No request created", Exception = "ConflictException CHANGE_REQUEST_EMPTY")]
    public async Task FN014_02_UTCID10_UnchangedValuesAreNotAProposal()
    {
        var error = await Assert.ThrowsAsync<ConflictException>(() => Create(new("Update business identity", DisplayName: _w.Store.Profile.DisplayName)));

        Assert.Equal("CHANGE_REQUEST_EMPTY", error.Code);
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-014-02", "UTCID11", "A", Pre = "Caller is Super Admin", Input = "Create a change request",
        Return = "No request created", Exception = "ForbiddenException (use the platform workspace)")]
    public async Task FN014_02_UTCID11_SuperAdminCannotRequestForAssociation()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ForbiddenException>(() => Create(new("Update business identity", DisplayName: "Renamed association")));
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-014-02", "UTCID12", "A", Pre = "Staff account without TENANT_PROFILE_UPDATE", Input = "Create a change request",
        Return = "No request created", Exception = "ForbiddenException")]
    public async Task FN014_02_UTCID12_ProfileUpdatePermissionIsRequired()
    {
        _w.Actor.Granted.Remove(TenantPermissions.ProfileUpdate);

        await Assert.ThrowsAsync<ForbiddenException>(() => Create(new("Update business identity", DisplayName: "Renamed association")));
        Assert.Empty(_w.Store.Requests);
    }

    [Fact, UnitCase("FN-014-02", "UTCID13", "A", Pre = "Request already SUBMITTED", Input = "Edit the proposed display name",
        Return = "Request unchanged", Exception = "ConflictException CHANGE_REQUEST_NOT_EDITABLE")]
    public async Task FN014_02_UTCID13_SubmittedRequestIsNotEditable()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Update(row, new(row.Version, "Update business identity", DisplayName: "Another name")));

        Assert.Equal("CHANGE_REQUEST_NOT_EDITABLE", error.Code);
        Assert.Equal("New association", Assert.Single(_w.Store.Requests).ProposedDisplayName);
    }

    [Fact, UnitCase("FN-014-02", "UTCID14", "A", Pre = "Request belongs to another association", Input = "Edit it from this association",
        Return = "Request unchanged", Exception = "NotFoundException (tenant isolation)")]
    public async Task FN014_02_UTCID14_OtherAssociationRequestIsHidden()
    {
        var row = _w.Store.Seed();
        row.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Update(row, new(row.Version, "Update business identity", DisplayName: "Another name")));
        Assert.Equal("New association", Assert.Single(_w.Store.Requests).ProposedDisplayName);
    }

    [Fact, UnitCase("FN-014-02", "UTCID15", "A", Pre = "Draft proposes a new legal name; no attachment", Input = "Submit",
        Return = "Request stays AWAITING_TENANT", Exception = "ConflictException LEGAL_CHANGE_DOCUMENT_REQUIRED")]
    public async Task FN014_02_UTCID15_LegalNameNeedsEvidence()
    {
        var row = _w.Store.Seed();
        row.ProposedLegalName = "Hiệp hội Doanh nghiệp Mới";

        var error = await Assert.ThrowsAsync<ConflictException>(() => Submit(row, row.Version));

        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", error.Code);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, Assert.Single(_w.Store.Requests).Status);
    }

    [Fact, UnitCase("FN-014-02", "UTCID16", "A", Pre = "Draft at version 1", Input = "Submit with version 0",
        Return = "Request stays AWAITING_TENANT", Exception = "ConflictException CONCURRENCY_CONFLICT")]
    public async Task FN014_02_UTCID16_StaleVersionIsRejected()
    {
        var row = _w.Store.Seed();

        var error = await Assert.ThrowsAsync<ConflictException>(() => Submit(row, 0));

        Assert.Equal("CONCURRENCY_CONFLICT", error.Code);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, Assert.Single(_w.Store.Requests).Status);
    }

    [Fact, UnitCase("FN-014-02", "UTCID18", "B", Pre = "Reason must be 10–2000 characters", Input = "Reason of exactly 10 characters",
        Return = "Draft created AWAITING_TENANT with only the changed field", Exception = "None")]
    public async Task FN014_02_UTCID18_ReasonLowerBoundaryIsAccepted()
    {
        var result = await Create(new("Rename now", DisplayName: "Renamed association"));

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, "Renamed association", (string?)null), (result.Request.Status, result.Request.ProposedDisplayName, result.Request.ProposedContactEmail));
        Assert.Single(_w.Store.Requests);
    }
}
