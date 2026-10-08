using MediatR;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Outcomes;

public sealed record GetConnectionOutcomesQuery(Guid CompanyId, Guid ConnectionId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<OutcomeView>>;
public sealed record GetConnectionOutcomeQuery(Guid CompanyId, Guid OutcomeId) : IRequest<OutcomeView>;
public sealed class GetConnectionOutcomesHandler(IOutcomeRepository repository, ICurrentActor actor) : IRequestHandler<GetConnectionOutcomesQuery, PagedResult<OutcomeView>>
{
    public async Task<PagedResult<OutcomeView>> Handle(GetConnectionOutcomesQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize).Offset;
        if (await repository.ConnectionAsync(r.CompanyId, r.ConnectionId, ct) is null) throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
        return await repository.ListAsync(r.CompanyId, r.ConnectionId, r.Page, r.PageSize, ct);
    }
}
public sealed class GetConnectionOutcomeHandler(IOutcomeRepository repository, ICurrentActor actor) : IRequestHandler<GetConnectionOutcomeQuery, OutcomeView>
{
    public async Task<OutcomeView> Handle(GetConnectionOutcomeQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await repository.DetailAsync(r.CompanyId, r.OutcomeId, ct) ?? throw new RequestFailure(404, "OUTCOME_NOT_FOUND");
    }
}

