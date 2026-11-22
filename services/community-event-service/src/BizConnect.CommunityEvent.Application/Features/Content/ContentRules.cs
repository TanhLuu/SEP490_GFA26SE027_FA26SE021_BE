using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Content;
public static class ContentRules
{
    public static Guid ConsumerAccount(ICurrentActor actor)
    {
        if (!actor.IsAuthenticated || actor.AccountId is not Guid id)
            throw new UnauthenticatedException();
        return id;
    }
}
