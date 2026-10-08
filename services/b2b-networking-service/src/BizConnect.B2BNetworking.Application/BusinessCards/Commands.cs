using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public sealed record IssueBusinessCardCommand(Guid CompanyId, string DisplayName, string? PositionTitle = null, DateTimeOffset? ExpiresAt = null) : IRequest<IssuedBusinessCardView>;
public sealed record RevokeBusinessCardCommand(Guid CompanyId, Guid BusinessCardId) : IRequest<BusinessCardView>;
public sealed record RequestConnectionFromBusinessCardCommand(Guid CompanyId, string QrToken, Guid TenantId, string? Reason = null) : IRequest<ConnectionView>;
public sealed class IssueBusinessCardHandler(IBusinessCardRepository repository, IBusinessCardUnitOfWork uow,
    IMeetingParticipantVerifier verifier, ICurrentActor actor, IClock clock, IOutboxRepository outbox) : IRequestHandler<IssueBusinessCardCommand, IssuedBusinessCardView>
{
    public Task<IssuedBusinessCardView> Handle(IssueBusinessCardCommand r, CancellationToken ct) => BusinessCardExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        if (!await verifier.RepresentsAsync(account, r.CompanyId, ct)) throw new RequestFailure(400, "BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED");
        var plaintext = BusinessCardTokens.Generate();
        var card = BusinessCard.Issue(r.CompanyId, account, r.DisplayName, r.PositionTitle, BusinessCardTokens.Hash(plaintext), clock.UtcNow, r.ExpiresAt);
        return await uow.ExecuteAsync(async token =>
        {
            var company = await repository.CompanyAsync(r.CompanyId, token);
            if (company?.Status != "ACTIVE") throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
            if (card.ExpiresAt <= clock.UtcNow) throw new RequestFailure(400, "INVALID_BUSINESS_CARD_EXPIRY");
            repository.Add(card); await CardEvents.RecordAsync(outbox, card, "Issued", clock.UtcNow, token);
            return new IssuedBusinessCardView(BusinessCardView.From(card), plaintext);
        }, ct);
    });
}
public sealed class RevokeBusinessCardHandler(IBusinessCardRepository repository, IBusinessCardUnitOfWork uow,
    ICurrentActor actor, IClock clock, IOutboxRepository outbox) : IRequestHandler<RevokeBusinessCardCommand, BusinessCardView>
{
    public Task<BusinessCardView> Handle(RevokeBusinessCardCommand r, CancellationToken ct) => BusinessCardExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        return await uow.ExecuteAsync(async token =>
        {
            var card = await repository.OwnAsync(r.CompanyId, account, r.BusinessCardId, token) ?? throw new RequestFailure(404, "BUSINESS_CARD_NOT_FOUND");
            if (card.Revoke()) await CardEvents.RecordAsync(outbox, card, "Revoked", clock.UtcNow, token);
            return BusinessCardView.From(card);
        }, ct);
    });
}
public sealed class RequestConnectionFromBusinessCardHandler(BusinessCardResolver resolver, NetworkingMutations networking, ICurrentActor actor)
    : IRequestHandler<RequestConnectionFromBusinessCardCommand, ConnectionView>
{
    public async Task<ConnectionView> Handle(RequestConnectionFromBusinessCardCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        var card = await resolver.ResolveAsync(r.QrToken, r.TenantId, ct);
        // Shared Phase-4 workflow, no nested MediatR dispatch and no QR entitlement/provenance.
        return await networking.RequestAsync(new RequestConnectionCommand(r.CompanyId, card.CompanyId, r.TenantId, "DIRECT", null, r.Reason), ct);
    }
}
internal static class CardEvents
{
    public static Task RecordAsync(IOutboxRepository outbox, BusinessCard card, string action, DateTimeOffset now, CancellationToken ct) =>
        outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "BizConnect.B2BNetworking.BusinessCard" + action + ".v1",
            AggregateType = "BusinessCard",
            AggregateId = card.BusinessCardId,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(new BusinessCardChangedV1(card.BusinessCardId, card.CompanyId, card.Status, card.IssuedAt, card.ExpiresAt)),
            OccurredAt = now
        }, ct);
}

