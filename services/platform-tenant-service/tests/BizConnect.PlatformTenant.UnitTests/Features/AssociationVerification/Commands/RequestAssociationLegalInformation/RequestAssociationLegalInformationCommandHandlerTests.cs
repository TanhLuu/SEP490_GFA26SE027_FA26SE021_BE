using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;

/// <summary>
/// Returning a reverification starts a fresh fourteen-day window. Initial dossiers have no such deadline.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RequestAssociationLegalInformationCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Request(LegalCase row, long? version = null) =>
        new RequestAssociationLegalInformationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact]
    public async Task RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await Request(row);

        Assert.Equal((AssociationVerificationStatus.NEED_MORE_INFO, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.NEED_MORE_INFO, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Theory]
    [InlineData(null, 14)]
    [InlineData(-1, 14)]
    [InlineData(3, 14)]
    [InlineData(30, 14)]
    public async Task ReturnedReverificationGetsFourteenDaysFromTheReturn(int? dueInDays, int expectedDays)
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.DueAt = dueInDays is { } days ? TestData.Now.AddDays(days) : null;
        row.Severity = AssociationVerificationSeverity.SUSPEND;

        var result = await Request(row);

        Assert.Equal(TestData.Now.AddDays(expectedDays), result.Current!.Verification.DueAt);
        Assert.False(result.Current.Overdue);
        Assert.False(EnforceAssociationDocumentsCommandHandler.Overdue(row, TestData.Now));
    }

    [Fact]
    public async Task ReturningInitialDossierDoesNotCreateAReverificationDeadline()
    {
        _w.Actor.IsSuperAdmin = true;
        var result = await Request(_w.Store.Seed(AssociationVerificationStatus.SUBMITTED));

        Assert.Null(result.Current!.Verification.DueAt);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);
        await Assert.ThrowsAsync<ForbiddenException>(() => Request(row));
    }

    [Fact]
    public async Task MissingVerificationBoundaryThrows()
    {
        _w.Actor.IsSuperAdmin = true;
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new RequestAssociationLegalInformationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(Guid.Empty, new() { Version = 1, Reason = "Missing" }), default));
    }

}
