using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Realtime;

[Authorize]
public sealed class B2BMessagesHub(RealtimeConversationAccess access, IRealtimeActorMapper actors) : Hub
{
    internal static string Group(Guid conversation) => "b2b-conversation:" + conversation.ToString("N");
    internal static string RecommendationGroup(Guid company) => "b2b-recommendations:" + company.ToString("N");
    /// <summary>Owner of the Company only; receives "RecommendationsUpdated" metadata (need, tenant, newCount).</summary>
    public async Task SubscribeRecommendations(Guid companyId)
    {
        var actor = actors.Map(Context.User);
        if (actor.AccountId is null || actor.CompanyId != companyId || actor.Role != "BUSINESS_OWNER")
            throw new HubException("COMPANY_CONTEXT_MISMATCH");
        await Groups.AddToGroupAsync(Context.ConnectionId, RecommendationGroup(companyId), Context.ConnectionAborted);
    }
    public Task UnsubscribeRecommendations(Guid companyId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, RecommendationGroup(companyId), Context.ConnectionAborted);
    public async Task Subscribe(Guid conversationId)
    {
        try { await access.RequireAsync(actors.Map(Context.User), conversationId, Context.ConnectionAborted); }
        catch (RequestFailure e) { throw new HubException(e.Code); }
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(conversationId), Context.ConnectionAborted);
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
public sealed class SignalRRecommendationNotifier(IHubContext<B2BMessagesHub> hub) : Application.Recommendations.IRecommendationNotifier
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

