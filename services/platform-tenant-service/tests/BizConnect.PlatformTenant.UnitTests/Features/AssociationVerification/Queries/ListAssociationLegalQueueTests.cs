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

    [Fact, UnitCase("FN-012-05", "UTCID09", "B", Pre = "Queue status must be an exact status code", Input = "List the queue with status 'submitted'",
        Return = "No queue returned", Exception = "ApplicationValidationException")]
    public async Task FN012_05_UTCID09_RejectsUnknownQueueStatus()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new ListAssociationLegalQueueQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new("submitted"), default));
    }
}
