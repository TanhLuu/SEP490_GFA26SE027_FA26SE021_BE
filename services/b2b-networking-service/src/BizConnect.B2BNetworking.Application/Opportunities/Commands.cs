using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Opportunities;

public sealed record CreateTradeOpportunityCommand(Guid TenantId, TradeOpportunityDetails Details,
    IReadOnlyCollection<RequirementDetails> Requirements) : IRequest<TradeOpportunityView>;
public sealed record UpdateTradeOpportunityCommand(Guid TenantId, Guid TradeOpportunityId, TradeOpportunityDetails Details,
    IReadOnlyCollection<RequirementDetails> Requirements) : IRequest<TradeOpportunityView>;
public sealed record OpenTradeOpportunityCommand(Guid TenantId, Guid TradeOpportunityId) : IRequest<TradeOpportunityView>;
public sealed record CloseTradeOpportunityCommand(Guid TenantId, Guid TradeOpportunityId) : IRequest<TradeOpportunityView>;
public sealed record CancelTradeOpportunityCommand(Guid TenantId, Guid TradeOpportunityId) : IRequest<TradeOpportunityView>;
public sealed record InviteCompanyToOpportunityCommand(Guid TenantId, Guid TradeOpportunityId, Guid CompanyId) : IRequest<InvitationView>;
public sealed record AcceptOpportunityInvitationCommand(Guid CompanyId, Guid InvitationId) : IRequest<InvitationView>;
public sealed record DeclineOpportunityInvitationCommand(Guid CompanyId, Guid InvitationId) : IRequest<InvitationView>;
public sealed record CancelOpportunityInvitationCommand(Guid TenantId, Guid TradeOpportunityId, Guid InvitationId) : IRequest<InvitationView>;
public sealed record SaveOpportunityCommand(Guid CompanyId, string ObjectType, Guid ObjectId) : IRequest<SavedOpportunityView>;
public sealed record RemoveSavedOpportunityCommand(Guid CompanyId, Guid SavedOpportunityId) : IRequest<bool>;

public sealed class OpportunityMutations(ICurrentActor actor, IAssociationOpportunityAccess association,
    IOpportunityRepository repository, IOpportunityUnitOfWork unitOfWork, IOutboxRepository outbox, IClock clock)
{
    public Task<TradeOpportunityView> CreateAsync(CreateTradeOpportunityCommand request, CancellationToken ct)
    {
        var account = association.RequireManager(request.TenantId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var opportunity = TradeOpportunity.Create(request.TenantId, account, request.Details, request.Requirements, clock.UtcNow);
            repository.Add(opportunity);
            await OpportunityEventAsync(opportunity, "Created", token);
            return TradeOpportunityView.From(opportunity);
        }, ct));
    }
    public Task<TradeOpportunityView> ChangeAsync(Guid tenantId, Guid id, string action,
        TradeOpportunityDetails? details, IReadOnlyCollection<RequirementDetails>? requirements, CancellationToken ct)
    {
        association.RequireManager(tenantId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var opportunity = await repository.GetForMutationAsync(tenantId, id, token)
                ?? throw new RequestFailure(404, "OPPORTUNITY_NOT_FOUND");
            if (action == "Updated") opportunity.Update(details!, requirements!, clock.UtcNow);
            else if (action == "Opened") opportunity.Open(clock.UtcNow);
            else if (action == "Closed") opportunity.Close(clock.UtcNow);
            else if (action == "Cancelled") opportunity.Cancel(clock.UtcNow);
            else throw new RequestFailure(400, "INVALID_OPPORTUNITY_ACTION");
            await OpportunityEventAsync(opportunity, action, token);
            return TradeOpportunityView.From(opportunity);
        }, ct));
    }
    public Task<InvitationView> InviteAsync(InviteCompanyToOpportunityCommand request, CancellationToken ct)
    {
        var account = association.RequireManager(request.TenantId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var opportunity = await repository.GetForMutationAsync(request.TenantId, request.TradeOpportunityId, token)
                ?? throw new RequestFailure(404, "OPPORTUNITY_NOT_FOUND");
            Available(opportunity);
            if (!await repository.EligibleAsync(opportunity.TenantId, request.CompanyId, token))
                throw new RequestFailure(403, "ELIGIBLE_TARGET_COMPANY_REQUIRED");
            if (await repository.HasInvitationAsync(opportunity.TradeOpportunityId, request.CompanyId, token))
                throw new RequestFailure(409, "DUPLICATE_OPPORTUNITY_INVITATION");
            var invitation = OpportunityInvitation.Create(opportunity.TradeOpportunityId, request.CompanyId, account, clock.UtcNow);
            repository.Add(invitation);
            await InvitationEventAsync(invitation, "Created", token);
            return InvitationView.From(invitation);
        }, ct));
    }
    public Task<InvitationView> RespondAsync(Guid companyId, Guid invitationId, bool accept, CancellationToken ct)
    {
        OpportunityActor.CompanyOwner(actor, companyId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var invitation = await repository.GetInvitationForMutationAsync(invitationId, token);
            if (invitation is null || invitation.CompanyId != companyId) throw new RequestFailure(404, "INVITATION_NOT_FOUND");
            var opportunity = await repository.GetByIdForMutationAsync(invitation.TradeOpportunityId, token)
                ?? throw new RequestFailure(404, "OPPORTUNITY_NOT_FOUND");
            Available(opportunity);
            if (!await repository.EligibleAsync(opportunity.TenantId, companyId, token))
                throw new RequestFailure(403, "ELIGIBLE_COMPANY_MEMBERSHIP_REQUIRED");
            invitation.Respond(companyId, accept, clock.UtcNow);
            await InvitationEventAsync(invitation, "Responded", token);
            return InvitationView.From(invitation);
        }, ct));
    }
    public Task<InvitationView> CancelInvitationAsync(CancelOpportunityInvitationCommand request, CancellationToken ct)
    {
        association.RequireManager(request.TenantId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var opportunity = await repository.GetForMutationAsync(request.TenantId, request.TradeOpportunityId, token)
                ?? throw new RequestFailure(404, "OPPORTUNITY_NOT_FOUND");
            var invitation = await repository.GetInvitationForMutationAsync(request.InvitationId, token);
            if (invitation is null || invitation.TradeOpportunityId != opportunity.TradeOpportunityId)
                throw new RequestFailure(404, "INVITATION_NOT_FOUND");
            invitation.Cancel();
            await InvitationEventAsync(invitation, "Cancelled", token);
            return InvitationView.From(invitation);
        }, ct));
    }
    public Task<SavedOpportunityView> SaveAsync(SaveOpportunityCommand request, CancellationToken ct)
    {
        var account = OpportunityActor.CompanyOwner(actor, request.CompanyId);
        return OpportunityExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            if (!TradeOpportunityPolicy.SavedObjectTypes.Contains(request.ObjectType) || request.ObjectId == Guid.Empty)
                throw new RequestFailure(400, "INVALID_SAVED_OBJECT");
            if (!await repository.IsObjectVisibleAsync(request.CompanyId, request.ObjectType, request.ObjectId, clock.UtcNow, token))
                throw new RequestFailure(404, "SAVED_OBJECT_NOT_VISIBLE");
            if (await repository.HasSavedAsync(account, request.CompanyId, request.ObjectType, request.ObjectId, token))
                throw new RequestFailure(409, "DUPLICATE_SAVED_OPPORTUNITY");
            var bookmark = SavedOpportunity.Create(account, request.CompanyId, request.ObjectType, request.ObjectId, clock.UtcNow);
            repository.Add(bookmark);
            // Referenced contents are not returned by mutation; listing rechecks current visibility.
            return new SavedOpportunityView(bookmark.SavedOpportunityId, bookmark.ObjectType, bookmark.ObjectId, bookmark.SavedAt, "");
        }, ct));
    }
    public Task<bool> RemoveAsync(RemoveSavedOpportunityCommand request, CancellationToken ct)
    {
        var account = OpportunityActor.CompanyOwner(actor, request.CompanyId);
        return unitOfWork.ExecuteAsync(async token =>
        {
            var bookmark = await repository.GetSavedForMutationAsync(request.SavedOpportunityId, account, request.CompanyId, token)
                ?? throw new RequestFailure(404, "SAVED_OPPORTUNITY_NOT_FOUND");
            repository.Remove(bookmark);
            return true;
        }, ct);
    }
    private void Available(TradeOpportunity opportunity)
    {
        if (!TradeOpportunityPolicy.IsAvailable(opportunity.Status, opportunity.ValidUntil, clock.UtcNow))
            throw new RequestFailure(409, "OPPORTUNITY_NOT_AVAILABLE");
    }
    private Task OpportunityEventAsync(TradeOpportunity opportunity, string action, CancellationToken ct) =>
        AppendAsync("TradeOpportunity" + action, "TradeOpportunity", opportunity.TradeOpportunityId,
            new OpportunityChangedV1(opportunity.TradeOpportunityId, opportunity.TenantId, opportunity.Status, opportunity.UpdatedAt), ct);
    private Task InvitationEventAsync(OpportunityInvitation invitation, string action, CancellationToken ct) =>
        AppendAsync("OpportunityInvitation" + action, "OpportunityInvitation", invitation.OpportunityInvitationId,
            new InvitationChangedV1(invitation.OpportunityInvitationId, invitation.TradeOpportunityId, invitation.CompanyId,
                invitation.Status, invitation.RespondedAt), ct);
    private Task AppendAsync<T>(string eventName, string aggregate, Guid id, T payload, CancellationToken ct) =>
        outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "BizConnect.B2BNetworking." + eventName + ".v1",
            AggregateType = aggregate,
            AggregateId = id,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(payload),
            OccurredAt = clock.UtcNow
        }, ct);
}

