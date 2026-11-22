using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Queries.ResolveBusinessCardQr;

public sealed class ResolveBusinessCardQrQueryHandlerTests
{
    private readonly Guid _b = Guid.NewGuid();

    private static Task<BusinessCardDetails> Scan(string qr, bool package = true) =>
        new ResolveBusinessCardQrQueryHandler(new BusinessCardResolver(new CardProfiles(), new PackageAccess(package))).Handle(new ResolveBusinessCardQrQuery(qr), default);

    [Fact]
    public async Task ScanShowsPublicCard()
    {
        var card = await Scan(CompanyCardQr.For(_b));

        Assert.Equal(_b, card.CompanyId);
        Assert.Null(card.TaxId);
    }
}
