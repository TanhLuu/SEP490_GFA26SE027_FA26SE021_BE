using System.Text.Json;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;

/// <summary>Opens (or reopens) the one conversation of a connected pair.</summary>
public sealed class OpenConversationCommandHandler(ICurrentActor actor, IMessagingStore repository, INetworkingStore networking,
    IMessagingUnitOfWork unitOfWork, IClock clock) : IRequestHandler<OpenConversationCommand, ConversationView>
{
    public Task<ConversationView> Handle(OpenConversationCommand r, CancellationToken ct)
    {
        MessagingAuthorization.Owner(actor, r.CompanyId);
        return MessagingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var parent = await networking.GetConnectionAsync(r.CompanyId, r.ConnectionId, token)
                ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
            if (parent.Status != ConnectionStatus.CONNECTED) throw new RequestFailure(409, "CONNECTION_NOT_CONNECTED");
            var existing = await repository.FindByConnectionAsync(r.CompanyId, parent.ConnectionId, token);
            if (existing is not null) { existing.Reopen(parent); return ConversationView.From(existing); }
            var c = ConversationRules.Open(parent, r.CompanyId, clock.UtcNow); repository.Add(c);
            return ConversationView.From(c);
        }, ct));
    }
}
