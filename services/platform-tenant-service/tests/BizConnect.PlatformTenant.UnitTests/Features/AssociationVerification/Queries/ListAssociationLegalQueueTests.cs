using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-012-05 Review the association legal dossier
public sealed class ListAssociationLegalQueueTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact, UnitCase("FN-012-05", "UTCID11", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN012_05_UTCID11_DefaultQueueContainsSubmittedDossiers()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await new ListAssociationLegalQueueQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(null), default);

        Assert.Equal(row.VerificationId, Assert.Single(result).VerificationId);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-05", "UTCID12", "B", Pre = "Valid stored state", Input = "Noncanonical status",
        Return = "No queue response", Exception = "ApplicationValidationException")]
    public async Task FN012_05_UTCID12_RejectsUnknownQueueStatus()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new ListAssociationLegalQueueQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new("submitted"), default));
    }
}
