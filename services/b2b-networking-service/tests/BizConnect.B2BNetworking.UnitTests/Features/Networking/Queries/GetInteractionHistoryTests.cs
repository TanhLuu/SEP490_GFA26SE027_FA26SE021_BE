using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetB2BInteractionHistory;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Queries;

// FN-035-01 View interaction history
public sealed class GetInteractionHistoryTests
{
    private readonly Guid _a = Guid.NewGuid();
    private readonly NetworkingStore _store = new();

    public GetInteractionHistoryTests() =>
        _store.Interactions.Add(new InteractionView(Guid.NewGuid(), "CONNECTION", Guid.NewGuid(), TestData.T0, "CONNECTED", null, null, null));

    [Fact, UnitCase("FN-035-01", "UTCID01", "N", Pre = "Owner of A with one connection event", Input = "page 1, size 20", Return = "1 interaction of kind CONNECTION")]
    public async Task FN035_01_UTCID01_ShowsHistory()
    {
        var page = await new GetB2BInteractionHistoryQueryHandler(TestActor.Owner(_a), _store).Handle(new GetB2BInteractionHistoryQuery(_a), default);

        Assert.Equal("CONNECTION", Assert.Single(page.Items).Kind);
    }

}
