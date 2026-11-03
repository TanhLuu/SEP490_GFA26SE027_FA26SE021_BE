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

    [Fact, UnitCase("FN-041-01", "UTCID02", "A", Pre = "Account not verified as the company's representative", Input = "open my card", Return = "No card",
        Exception = "RequestFailure 403 BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED")]
    public Task FN041_01_UTCID02_RepresentativeOnly() => Expect.Failure(() => MyCard(represents: false), "BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED");

    [Fact, UnitCase("FN-041-01", "UTCID03", "A", Pre = "Company suspended", Input = "open my card", Return = "No card", Exception = "RequestFailure 403 ACTIVE_COMPANY_REQUIRED")]
    public Task FN041_01_UTCID03_SuspendedCompanyHasNoCard() => Expect.Failure(() => MyCard(active: false), "ACTIVE_COMPANY_REQUIRED");

    // FN-041-02 Scan QR and view partner business card
    [Fact, UnitCase("FN-041-02", "UTCID01", "N", Pre = "Partner B active, association has the B2B package", Input = "scan B's QR", Return = "B's public card (no tax ID)")]
    public async Task FN041_02_UTCID01_ScanShowsPublicCard()
    {
        var card = await Scan(CompanyCardQr.For(_b));

        Assert.Equal(_b, card.CompanyId);
        Assert.Null(card.TaxId);
    }

    [Fact, UnitCase("FN-041-02", "UTCID02", "A", Pre = "QR from another system", Input = "scan 'https://evil.example/abc'", Return = "No card", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public Task FN041_02_UTCID02_ForeignQrIsNotFound() => Expect.Failure(() => Scan("https://evil.example/abc"), "BUSINESS_CARD_QR_NOT_FOUND");

    [Fact, UnitCase("FN-041-02", "UTCID03", "B", Pre = "QR must use the exact lower-case form", Input = "QR with upper-case id", Return = "Not recognised")]
    public void FN041_02_UTCID03_NonCanonicalQrIsIgnored() => Assert.Null(CompanyCardQr.Read("bizconnect:company:v1:" + _b.ToString("D").ToUpperInvariant()));

    [Fact, UnitCase("FN-041-02", "UTCID04", "A", Pre = "Partner's association has no B2B package", Input = "scan B's QR", Return = "No card", Exception = "RequestFailure 403 B2B_PACKAGE_REQUIRED")]
    public Task FN041_02_UTCID04_NoPackageNoCard() => Expect.Failure(() => Scan(CompanyCardQr.For(_b), package: false), "B2B_PACKAGE_REQUIRED");

    // FN-041-03 Send a connection request after scanning
    [Fact, UnitCase("FN-041-03", "UTCID01", "A", Pre = "Caller owns company B", Input = "request a connection for company A from a QR", Return = "Refused", Exception = "RequestFailure 403")]
    public async Task FN041_03_UTCID01_OnlyForOwnCompany() => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() =>
        new RequestConnectionFromBusinessCardCommandHandler(null!, null!, TestActor.Owner(_b)).Handle(new RequestConnectionFromBusinessCardCommand(_a, CompanyCardQr.For(_b), Guid.NewGuid()), default))).Status);

    [Fact, UnitCase("FN-041-03", "UTCID02", "A", Pre = "Owner of A", Input = "unreadable QR text", Return = "No request", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public Task FN041_03_UTCID02_UnreadableQr() => Expect.Failure(
        () => new RequestConnectionFromBusinessCardCommandHandler(new BusinessCardResolver(new CardProfiles(), new PackageAccess()), null!, TestActor.Owner(_a))
            .Handle(new RequestConnectionFromBusinessCardCommand(_a, "not-a-card", Guid.NewGuid()), default),
        "BUSINESS_CARD_QR_NOT_FOUND");
}
