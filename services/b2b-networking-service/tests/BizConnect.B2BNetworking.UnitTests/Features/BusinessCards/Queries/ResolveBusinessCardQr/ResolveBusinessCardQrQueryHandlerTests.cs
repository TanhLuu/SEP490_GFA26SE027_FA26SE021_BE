using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Queries.ResolveBusinessCardQr;

/// <summary>
/// A scanned company QR resolves only a canonical company identifier, requires the target company to be
/// active in a B2B package and returns the public profile without private owner contact fields.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ResolveBusinessCardQrQueryHandlerTests
{
    private readonly Guid _company = Guid.NewGuid();

    private Task<BusinessCardDetails> Scan(string qr, bool package = true, RequestFailure? companyFailure = null) =>
        new ResolveBusinessCardQrQueryHandler(new BusinessCardResolver(new CardProfiles(),
            new PackageAccess(package) { CompanyFailure = companyFailure }))
            .Handle(new ResolveBusinessCardQrQuery(qr), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ValidQrReturnsPublicCardWithoutPrivateFields()
    {
        var card = await Scan(CompanyCardQr.For(_company));

        Assert.Equal(_company, card.CompanyId);
        Assert.Equal(("ABC Corp", "lienhe@abc.vn", "Phân phối thiết bị"), (card.CompanyDisplayName, card.Email, card.Description));
        Assert.Null(card.LegalName);
        Assert.Null(card.TaxId);
        Assert.Null(card.Phone);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InactiveCompanyIsHiddenAsNotFound()
    {
        await Expect.Failure(() => Scan(CompanyCardQr.For(_company), companyFailure: new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED")),
            "BUSINESS_CARD_QR_NOT_FOUND", 404);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DisabledB2BPackageIsRejected()
    {
        await Expect.Failure(() => Scan(CompanyCardQr.For(_company), package: false), "B2B_PACKAGE_REQUIRED", 403);
    }
}
