using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetAssociationLegalBadge;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-011-02 View association public page content
public sealed class GetAssociationLegalBadgeTests
{
    private readonly AssociationVerificationWorld _w = new();

    [Fact, UnitCase("FN-011-02", "UTCID01", "N", Pre = "Approved dossier; re-verification due now", Input = "Read the public legal badge",
        Return = "Verified with approval date; re-verification overdue", Exception = "None")]
    public async Task FN011_02_UTCID01_ShowsApprovalAndOverdueReverification()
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
