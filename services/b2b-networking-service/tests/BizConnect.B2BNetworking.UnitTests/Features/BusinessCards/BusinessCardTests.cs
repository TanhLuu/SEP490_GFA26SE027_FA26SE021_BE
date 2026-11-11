using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards;

public sealed class BusinessCardTests
{
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    private Task<PersonalBusinessCardView> MyCard(bool represents = true, bool active = true) =>
        new GetPersonalBusinessCardQueryHandler(new CardProfiles(), new OwnerName(), new Representation(represents), TestActor.Owner(_a), new Authority(active))
            .Handle(new GetPersonalBusinessCardQuery(_a), default);

    private static Task<BusinessCardDetails> Scan(string qr, bool package = true) =>
        new ResolveBusinessCardQrQueryHandler(new BusinessCardResolver(new CardProfiles(), new PackageAccess(package))).Handle(new ResolveBusinessCardQrQuery(qr), default);

    // FN-041-01 View my business card and fixed QR
    [Fact, UnitCase("FN-041-01", "UTCID01", "N", Pre = "Owner representing ACTIVE company A", Input = "open my card", Return = "Card with representative name and QR 'bizconnect:company:v1:<A>'")]
    public async Task FN041_01_UTCID01_ShowsMyCard()
    {
        var card = await MyCard();

        Assert.Equal("Phạm Văn D", card.Details.RepresentativeName);
        Assert.Equal(CompanyCardQr.For(_a), card.QrData);
    }

    // FN-041-02 Scan QR and view partner business card
    [Fact, UnitCase("FN-041-02", "UTCID01", "N", Pre = "Partner B active, association has the B2B package", Input = "scan B's QR", Return = "B's public card (no tax ID)")]
    public async Task FN041_02_UTCID01_ScanShowsPublicCard()
    {
        var card = await Scan(CompanyCardQr.For(_b));

        Assert.Equal(_b, card.CompanyId);
        Assert.Null(card.TaxId);
    }

    // FN-041-03 Send a connection request after scanning
    [Fact, UnitCase("FN-041-03", "UTCID02", "A", Pre = "Caller owns company B", Input = "request a connection for company A from a QR", Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN041_03_UTCID02_OnlyForOwnCompany() => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() =>
        new RequestConnectionFromBusinessCardCommandHandler(null!, null!, TestActor.Owner(_b)).Handle(new RequestConnectionFromBusinessCardCommand(_a, CompanyCardQr.For(_b), Guid.NewGuid()), default))).Status);

    [Fact, UnitCase("FN-041-03", "UTCID03", "A", Pre = "Owner of A", Input = "unreadable QR text", Return = "No request", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public Task FN041_03_UTCID03_UnreadableQr() => Expect.Failure(
        () => new RequestConnectionFromBusinessCardCommandHandler(new BusinessCardResolver(new CardProfiles(), new PackageAccess()), null!, TestActor.Owner(_a))
            .Handle(new RequestConnectionFromBusinessCardCommand(_a, "not-a-card", Guid.NewGuid()), default),
        "BUSINESS_CARD_QR_NOT_FOUND");
}
