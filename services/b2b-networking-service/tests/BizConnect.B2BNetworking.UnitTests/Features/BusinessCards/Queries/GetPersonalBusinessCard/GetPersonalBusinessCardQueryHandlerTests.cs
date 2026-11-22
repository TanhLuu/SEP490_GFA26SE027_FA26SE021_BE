using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Queries.GetPersonalBusinessCard;

public sealed class GetPersonalBusinessCardQueryHandlerTests
{
    private readonly Guid _a = Guid.NewGuid();

    private Task<PersonalBusinessCardView> MyCard(bool represents = true, bool active = true) =>
        new GetPersonalBusinessCardQueryHandler(new CardProfiles(), new OwnerName(), new Representation(represents), TestActor.Owner(_a), new Authority(active))
            .Handle(new GetPersonalBusinessCardQuery(_a), default);

    [Fact]
    public async Task ShowsMyCard()
    {
        var card = await MyCard();

        Assert.Equal("Phạm Văn D", card.Details.RepresentativeName);
        Assert.Equal(CompanyCardQr.For(_a), card.QrData);
    }
}
