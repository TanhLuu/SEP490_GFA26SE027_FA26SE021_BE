using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetUnreadMessageCount;

public sealed class GetUnreadMessageCountQueryHandler(ICurrentActor actor, IMessagingStore repository) : IRequestHandler<GetUnreadMessageCountQuery, UnreadCountView>
{
    public async Task<UnreadCountView> Handle(GetUnreadMessageCountQuery r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        return new(await repository.UnreadAsync(r.CompanyId, account, ct));
    }
}
