using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

[Authorize]
public sealed class B2BMessagesHub(RealtimeConversationAccess access, IRealtimeActorMapper actors) : Hub
{
    internal static string Group(Guid conversation) => "b2b-conversation:" + conversation.ToString("N");
    internal static string RecommendationGroup(Guid company) => "b2b-recommendations:" + company.ToString("N");
    // Both joins answer whether the connection is in the group. A client that was not let in, for good or because
    // a service it depends on is restarting, must know: it keeps polling and asks again.
    /// <summary>Owner of the Company only; receives "RecommendationsUpdated" metadata (need, tenant, newCount).</summary>
    public async Task<bool> SubscribeRecommendations(Guid companyId)
    {
        var actor = actors.Map(Context.User);
        if (actor.AccountId is null || actor.CompanyId != companyId || actor.Role != "BUSINESS_OWNER")
            return false;
        await Groups.AddToGroupAsync(Context.ConnectionId, RecommendationGroup(companyId), Context.ConnectionAborted);
        return true;
    }
    public Task UnsubscribeRecommendations(Guid companyId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, RecommendationGroup(companyId), Context.ConnectionAborted);
    public async Task<bool> Subscribe(Guid conversationId)
    {
        try { await access.RequireAsync(actors.Map(Context.User), conversationId, Context.ConnectionAborted); }
        catch (RequestFailure) { return false; }
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(conversationId), Context.ConnectionAborted);
        return true;
    }
    public Task Unsubscribe(Guid conversationId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(conversationId), Context.ConnectionAborted);
}
// Notifications contain no message body or attachment. Clients fetch through fresh IAM authorization.
public sealed class SignalRMessagePublisher(IHubContext<B2BMessagesHub> hub) : IRealtimeMessagePublisher
{
    public Task PublishAsync(MessageView message, CancellationToken ct) =>
        hub.Clients.Group(B2BMessagesHub.Group(message.ConversationId)).SendAsync("MessageSent", new { message.MessageId, message.ConversationId, message.SentAt }, ct);
}
// Metadata only: clients fetch the list through the authorized REST read.
public sealed class SignalRRecommendationNotifier(IHubContext<B2BMessagesHub> hub) : Application.Features.Recommendations.IRecommendationNotifier
{
    public Task NewRecommendationsAsync(Guid ownerCompanyId, Guid businessNeedId, Guid tenantId, int newCount, CancellationToken ct) =>
        hub.Clients.Group(B2BMessagesHub.RecommendationGroup(ownerCompanyId))
            .SendAsync("RecommendationsUpdated", new { businessNeedId, tenantId, newCount }, ct);
}
public sealed class RealtimeDeliveryDiagnostics(ILogger<RealtimeDeliveryDiagnostics> logger) : IRealtimeDeliveryDiagnostics
{
    public void Failed(Guid messageId, Guid conversationId) =>
        logger.LogWarning("Realtime message push failed. MessageId={MessageId} ConversationId={ConversationId}", messageId, conversationId);
}

