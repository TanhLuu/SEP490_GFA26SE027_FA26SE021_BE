using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RejectTenantChangeRequest;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RequestTenantChangeInformation;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-04 Review or request additional information
public sealed class TenantChangeDecisionTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public TenantChangeDecisionTests() => _w.Actor.IsSuperAdmin = true;

    private Task<TenantChangeRequestView> Approve(Guid id, long version, string? reason = "Decision after document review") =>
        new ApproveTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(id, new(version, reason)), default);
    private Task<TenantChangeRequestView> Reject(Guid id, long version, string? reason) =>
        new RejectTenantChangeRequestCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(id, new(version, reason)), default);
    private Task<TenantChangeRequestView> AskMore(Guid id, long version, string? reason) =>
        new RequestTenantChangeInformationCommandHandler(_w.Store, _w.Actor, _w.Clock, Gate()).Handle(new(id, new(version, reason)), default);

    private TenantChangeRequest Stored => Assert.Single(_w.Store.Requests);

    [Fact, UnitCase("FN-014-04", "UTCID04", "N", Pre = "SUBMITTED request proposing legal name, email and phone", Input = "SA approves",
        Return = "Tenant legal name, contact email and phone updated; one change row per changed field", Exception = "None")]
    public async Task FN014_04_UTCID04_ApprovalAppliesEveryProposedField()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);
        row.ProposedLegalName = "Hiệp hội Doanh nghiệp Mới";
        row.ProposedContactEmail = "new@example.com";
        row.ProposedContactPhone = "0912345678";

        await Approve(row.RequestId, row.Version);

        Assert.Equal("Hiệp hội Doanh nghiệp Mới", _w.Store.Tenant.LegalName);
        Assert.Equal(("new@example.com", "0912345678"), (_w.Store.Profile.ContactEmail, _w.Store.Profile.ContactPhone));
        Assert.Equal(["CONTACT_EMAIL", "CONTACT_PHONE", "DISPLAY_NAME", "LEGAL_NAME"], _w.Store.Changes.Select(c => c.Field).Order().ToArray());
        Assert.All(_w.Store.Changes, c => Assert.Equal(TenantProfileChangeSource.REQUEST_APPROVED, c.Source));
    }

    [Fact, UnitCase("FN-014-04", "UTCID05", "N", Pre = "SUBMITTED request", Input = "SA requests more information with a reason",
        Return = "Request back to AWAITING_TENANT with the reason; no decision date", Exception = "None")]
    public async Task FN014_04_UTCID05_RequestInformationReturnsToTenant()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var result = await AskMore(row.RequestId, row.Version, "Please attach the new business licence.");

        Assert.Equal((TenantChangeRequestStatus.AWAITING_TENANT, "Please attach the new business licence.", (DateTimeOffset?)null), (result.Request.Status, result.Request.DecisionReason, result.Request.DecidedAt));
        Assert.Empty(_w.Store.Changes);
    }

    [Fact, UnitCase("FN-014-04", "UTCID07", "A", Pre = "No request with this id", Input = "SA approves an unknown request",
        Return = "Nothing saved", Exception = "NotFoundException")]
    public async Task FN014_04_UTCID07_UnknownRequestIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Approve(Guid.NewGuid(), 1));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-04", "UTCID08", "A", Pre = "Request already APPROVED", Input = "SA approves again",
        Return = "Request unchanged", Exception = "ConflictException INVALID_CHANGE_REQUEST_TRANSITION")]
    public async Task FN014_04_UTCID08_DecidedRequestCannotBeDecidedAgain()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.APPROVED);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Approve(row.RequestId, row.Version));

        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", error.Code);
        Assert.Equal(TenantChangeRequestStatus.APPROVED, Stored.Status);
    }

    [Fact, UnitCase("FN-014-04", "UTCID09", "A", Pre = "SUBMITTED request at version 1", Input = "SA rejects with version 0",
        Return = "Request still SUBMITTED", Exception = "ConflictException CONCURRENCY_CONFLICT")]
    public async Task FN014_04_UTCID09_StaleVersionIsRejected()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Reject(row.RequestId, 0, "Documents do not match."));

        Assert.Equal("CONCURRENCY_CONFLICT", error.Code);
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, Stored.Status);
    }

    [Fact, UnitCase("FN-014-04", "UTCID10", "A", Pre = "SUBMITTED request", Input = "SA rejects without a reason",
        Return = "Request still SUBMITTED", Exception = "ApplicationValidationException DECISION_REASON_REQUIRED")]
    public async Task FN014_04_UTCID10_RejectionNeedsReason()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Reject(row.RequestId, row.Version, "  "));

        Assert.Equal("DECISION_REASON_REQUIRED", error.Code);
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, Stored.Status);
    }

    [Fact, UnitCase("FN-014-04", "UTCID11", "A", Pre = "Caller is an association administrator", Input = "Request more information",
        Return = "Request still SUBMITTED", Exception = "ForbiddenException (Super Admin is required)")]
    public async Task FN014_04_UTCID11_OnlySuperAdminRequestsInformation()
    {
        _w.Actor.IsSuperAdmin = false;
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ForbiddenException>(() => AskMore(row.RequestId, row.Version, "Need more papers."));
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, Stored.Status);
    }

    [Fact, UnitCase("FN-014-04", "UTCID13", "B", Pre = "Reason must be 5–2000 characters", Input = "Reject with 4 characters, then with 5 characters",
        Return = "4 characters rejected; 5 characters accepted (REJECTED)", Exception = "ApplicationValidationException DECISION_REASON_REQUIRED for 4 characters")]
    public async Task FN014_04_UTCID13_RejectionReasonLowerBoundary()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Reject(row.RequestId, row.Version, "Late"));
        var result = await Reject(row.RequestId, row.Version, "Wrong");

        Assert.Equal(TenantChangeRequestStatus.REJECTED, result.Request.Status);
    }

    [Fact, UnitCase("FN-014-04", "UTCID14", "B", Pre = "Approval note may be up to 2000 characters", Input = "Approve with a 2001-character note, then with 2000 characters",
        Return = "2001 rejected; 2000 accepted (APPROVED)", Exception = "ApplicationValidationException DECISION_REASON_INVALID for 2001 characters")]
    public async Task FN014_04_UTCID14_ApprovalNoteUpperBoundary()
    {
        var row = _w.Store.Seed(TenantChangeRequestStatus.SUBMITTED);

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Approve(row.RequestId, row.Version, new string('a', 2001)));
        var result = await Approve(row.RequestId, row.Version, new string('a', 2000));

        Assert.Equal("DECISION_REASON_INVALID", error.Code);
        Assert.Equal(TenantChangeRequestStatus.APPROVED, result.Request.Status);
    }
}
