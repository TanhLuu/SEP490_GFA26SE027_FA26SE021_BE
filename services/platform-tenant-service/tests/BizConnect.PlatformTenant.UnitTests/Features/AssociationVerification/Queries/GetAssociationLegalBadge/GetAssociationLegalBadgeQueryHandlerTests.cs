using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.GetAssociationLegalBadge;

/// <summary>
/// Distinguish approved evidence from overdue reverification in the association status.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAssociationLegalBadgeQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact]
    public async Task ShowsApprovalAndOverdueReverification()
    {
        _w.Store.Seed(AssociationVerificationStatus.APPROVED);
        var open = _w.Store.Seed(AssociationVerificationStatus.DRAFT, AssociationVerificationKind.REVERIFICATION);
        open.DueAt = TestData.Now;

        var result = await new GetAssociationLegalBadgeQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId), default);

        Assert.True(result.Verified);
        Assert.Equal(TestData.Now.AddDays(-1), result.VerifiedAt);
        Assert.True(result.ReverificationOverdue);
    }
}
