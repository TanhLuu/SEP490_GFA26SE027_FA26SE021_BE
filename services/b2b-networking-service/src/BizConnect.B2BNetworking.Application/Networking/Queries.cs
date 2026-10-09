using BizConnect.B2BNetworking.Domain;
using MediatR;
namespace BizConnect.B2BNetworking.Application.Networking;

public sealed record GetIntroductionQuery(Guid CompanyId, Guid IntroductionId) : IRequest<IntroductionView>;
public sealed record GetIntroductionsQuery(Guid CompanyId, string? Status = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<IntroductionView>>;
public sealed record GetConnectionQuery(Guid CompanyId, Guid ConnectionId, int ContextPage = 1, int ContextPageSize = 20) : IRequest<ConnectionDetailView>;
public sealed record GetConnectionsQuery(Guid CompanyId, string? Status = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<ConnectionView>>;
public sealed record GetConnectionHistoryQuery(Guid CompanyId, Guid ConnectionId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<ConnectionHistoryView>>;
public sealed record GetB2BInteractionHistoryQuery(Guid CompanyId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<InteractionView>>;

public static class NetworkingQueryPolicy
{
    public static void Validate(ICurrentActor actor, Guid company, int page, int size, string? status = null, bool introductions = false)
    {
        NetworkingExecution.Owner(actor, company);
        _ = new Pagination(page, size).Offset;
        if (status is not null && !(introductions ? NetworkingPolicy.IntroductionStatuses : NetworkingPolicy.ConnectionStatuses).Contains(status))
            throw new RequestFailure(400, "INVALID_NETWORKING_FILTER");
    }
}
public sealed class GetIntroductionHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetIntroductionQuery, IntroductionView>
{
    public async Task<IntroductionView> Handle(GetIntroductionQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await repository.GetIntroductionViewAsync(r.CompanyId, r.IntroductionId, ct) ?? throw new RequestFailure(404, "INTRODUCTION_NOT_FOUND");
    }
}
public sealed class GetIntroductionsHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetIntroductionsQuery, PagedResult<IntroductionView>>
{
    public Task<PagedResult<IntroductionView>> Handle(GetIntroductionsQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize, r.Status, true);
        return repository.ListIntroductionsAsync(r.CompanyId, r.Status, r.Page, r.PageSize, ct);
    }
}
public sealed class GetConnectionHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetConnectionQuery, ConnectionDetailView>
{
    public async Task<ConnectionDetailView> Handle(GetConnectionQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.ContextPage, r.ContextPageSize);
        return await repository.GetConnectionViewAsync(r.CompanyId, r.ConnectionId, r.ContextPage, r.ContextPageSize, ct) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
    }
}
public sealed class GetConnectionsHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetConnectionsQuery, PagedResult<ConnectionView>>
{
    public Task<PagedResult<ConnectionView>> Handle(GetConnectionsQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize, r.Status);
        return repository.ListConnectionsAsync(r.CompanyId, r.Status, r.Page, r.PageSize, ct);
    }
}
public sealed class GetConnectionHistoryHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetConnectionHistoryQuery, PagedResult<ConnectionHistoryView>>
{
    public async Task<PagedResult<ConnectionHistoryView>> Handle(GetConnectionHistoryQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize);
        return await repository.HistoryAsync(r.CompanyId, r.ConnectionId, r.Page, r.PageSize, ct) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
    }
}
public sealed class GetB2BInteractionHistoryHandler(ICurrentActor actor, INetworkingRepository repository) : IRequestHandler<GetB2BInteractionHistoryQuery, PagedResult<InteractionView>>
{
    public Task<PagedResult<InteractionView>> Handle(GetB2BInteractionHistoryQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize);
        return repository.InteractionsAsync(r.CompanyId, r.Page, r.PageSize, ct);
    }
}


public sealed record GetSentIntroductionsQuery(Guid TenantId, string? Status = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<IntroductionView>>;
public sealed class GetSentIntroductionsHandler(IAssociationIntroductionAccess access, INetworkingRepository repository)
    : IRequestHandler<GetSentIntroductionsQuery, PagedResult<IntroductionView>>
{
    public Task<PagedResult<IntroductionView>> Handle(GetSentIntroductionsQuery r, CancellationToken ct)
    {
        access.RequireManager(r.TenantId);
        _ = new Pagination(r.Page, r.PageSize).Offset;
        if (r.Status is not null && !NetworkingPolicy.IntroductionStatuses.Contains(r.Status)) throw new RequestFailure(400, "INVALID_NETWORKING_FILTER");
        return repository.ListSentIntroductionsAsync(r.TenantId, r.Status, r.Page, r.PageSize, ct);
    }
}
