using MediatR;

namespace BizConnect.B2BNetworking.Application.Opportunities;

public sealed class CreateTradeOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<CreateTradeOpportunityCommand, TradeOpportunityView>
{
    public Task<TradeOpportunityView> Handle(CreateTradeOpportunityCommand request, CancellationToken ct) => mutations.CreateAsync(request, ct);
}

public sealed class UpdateTradeOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<UpdateTradeOpportunityCommand, TradeOpportunityView>
{
    public Task<TradeOpportunityView> Handle(UpdateTradeOpportunityCommand request, CancellationToken ct) => mutations.ChangeAsync(request.TenantId, request.TradeOpportunityId, "Updated", request.Details, request.Requirements, ct);
}

public sealed class OpenTradeOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<OpenTradeOpportunityCommand, TradeOpportunityView>
{
    public Task<TradeOpportunityView> Handle(OpenTradeOpportunityCommand request, CancellationToken ct) => mutations.ChangeAsync(request.TenantId, request.TradeOpportunityId, "Opened", null, null, ct);
}

public sealed class CloseTradeOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<CloseTradeOpportunityCommand, TradeOpportunityView>
{
    public Task<TradeOpportunityView> Handle(CloseTradeOpportunityCommand request, CancellationToken ct) => mutations.ChangeAsync(request.TenantId, request.TradeOpportunityId, "Closed", null, null, ct);
}

public sealed class CancelTradeOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<CancelTradeOpportunityCommand, TradeOpportunityView>
{
    public Task<TradeOpportunityView> Handle(CancelTradeOpportunityCommand request, CancellationToken ct) => mutations.ChangeAsync(request.TenantId, request.TradeOpportunityId, "Cancelled", null, null, ct);
}

public sealed class InviteCompanyToOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<InviteCompanyToOpportunityCommand, InvitationView>
{
    public Task<InvitationView> Handle(InviteCompanyToOpportunityCommand request, CancellationToken ct) => mutations.InviteAsync(request, ct);
}

public sealed class AcceptOpportunityInvitationHandler(OpportunityMutations mutations) : IRequestHandler<AcceptOpportunityInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(AcceptOpportunityInvitationCommand request, CancellationToken ct) => mutations.RespondAsync(request.CompanyId, request.InvitationId, true, ct);
}

public sealed class DeclineOpportunityInvitationHandler(OpportunityMutations mutations) : IRequestHandler<DeclineOpportunityInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(DeclineOpportunityInvitationCommand request, CancellationToken ct) => mutations.RespondAsync(request.CompanyId, request.InvitationId, false, ct);
}

public sealed class CancelOpportunityInvitationHandler(OpportunityMutations mutations) : IRequestHandler<CancelOpportunityInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(CancelOpportunityInvitationCommand request, CancellationToken ct) => mutations.CancelInvitationAsync(request, ct);
}

public sealed class SaveOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<SaveOpportunityCommand, SavedOpportunityView>
{
    public Task<SavedOpportunityView> Handle(SaveOpportunityCommand request, CancellationToken ct) => mutations.SaveAsync(request, ct);
}

public sealed class RemoveSavedOpportunityHandler(OpportunityMutations mutations) : IRequestHandler<RemoveSavedOpportunityCommand, bool>
{
    public Task<bool> Handle(RemoveSavedOpportunityCommand request, CancellationToken ct) => mutations.RemoveAsync(request, ct);
}

