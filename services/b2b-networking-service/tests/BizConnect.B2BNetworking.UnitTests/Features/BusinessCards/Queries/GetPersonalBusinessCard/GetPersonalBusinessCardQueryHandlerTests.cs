using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Queries.GetPersonalBusinessCard;

/// <summary>
/// A company's own business card is returned only to its signed-in owner account after verifying that the
/// account represents the company and the company is still active; the card contains private fields and the scoped QR.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetPersonalBusinessCardQueryHandlerTests
{
    private readonly Guid _company = Guid.NewGuid();

    private Task<PersonalBusinessCardView> MyCard(TestActor? actor = null, bool represents = true, bool active = true,
        Authority? authority = null) =>
        new GetPersonalBusinessCardQueryHandler(new CardProfiles(), new OwnerName(), new Representation(represents),
            actor ?? TestActor.Owner(_company), authority ?? new Authority(active))
            .Handle(new GetPersonalBusinessCardQuery(_company), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerRepresentativeReceivesOwnPrivateCardAndQr()
    {
        var card = await MyCard();

        Assert.Equal(_company, card.Details.CompanyId);
        Assert.Equal(("Phạm Văn D", "Công ty TNHH ABC", "0123456789", "0901234567"),
            (card.Details.RepresentativeName, card.Details.LegalName, card.Details.TaxId, card.Details.Phone));
        Assert.Equal(CompanyCardQr.For(_company), card.QrData);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OwnerOfAnotherCompanyCannotReadThisCard()
    {
        var authority = new Authority();

        await Expect.Failure(() => MyCard(TestActor.Owner(Guid.NewGuid()), authority: authority), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Empty(authority.Refreshed);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnverifiedRepresentativeCannotReadOwnCard()
    {
        var authority = new Authority();

        await Expect.Failure(() => MyCard(represents: false, authority: authority), "BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED", 403);

        Assert.Empty(authority.Refreshed);
    }
}
