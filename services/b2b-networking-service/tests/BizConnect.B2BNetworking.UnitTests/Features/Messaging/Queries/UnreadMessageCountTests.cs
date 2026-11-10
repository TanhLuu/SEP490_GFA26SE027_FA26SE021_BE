using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetUnreadMessageCount;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries;

public sealed class UnreadMessageCountTests
{
    [Fact, UnitCase("FN-039-03", "UTCID03", "N", Pre = "Company owner; store unread count is 7", Input = "Get unread message count", Return = "7")]
    public async Task FN039_03_UTCID03_OwnerReceivesStoreUnreadCount()
    {
        var company = Guid.NewGuid();
        var handler = new GetUnreadMessageCountQueryHandler(TestActor.Owner(company), new MessagingStore { Unread = 7 });

        var result = await handler.Handle(new GetUnreadMessageCountQuery(company), default);

        Assert.Equal(7, result.Count);
    }
}
