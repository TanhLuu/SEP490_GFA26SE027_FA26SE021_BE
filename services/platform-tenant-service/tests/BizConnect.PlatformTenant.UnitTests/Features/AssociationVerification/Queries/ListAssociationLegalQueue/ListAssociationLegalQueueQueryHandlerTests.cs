using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.ListAssociationLegalQueue;

public sealed class ListAssociationLegalQueueQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact]
    public async Task RejectsUnknownQueueStatus()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new ListAssociationLegalQueueQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new("submitted"), default));
    }
}
