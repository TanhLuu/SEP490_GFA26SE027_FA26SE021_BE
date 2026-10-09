using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Opportunities;

public sealed record GetTradeOpportunitiesQuery(Guid TenantId, string? Status = null, string? SourceType = null,
    string? Visibility = null, string? Keyword = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<TradeOpportunityView>>;
public sealed record GetTradeOpportunityQuery(Guid TenantId, Guid TradeOpportunityId, bool Management = false) : IRequest<TradeOpportunityView>;
public sealed record SearchAvailableTradeOpportunitiesQuery(Guid TenantId, string? Keyword = null, string? SourceType = null,
    int Page = 1, int PageSize = 20) : IRequest<PagedResult<TradeOpportunityView>>;
public sealed record GetMyOpportunityInvitationsQuery(Guid CompanyId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<InvitationView>>;
public sealed record GetSavedOpportunitiesQuery(Guid CompanyId, string? ObjectType = null,
    int Page = 1, int PageSize = 20) : IRequest<PagedResult<SavedOpportunityView>>;

public static class OpportunityQueryPolicy
{
    public static void Validate(string? keyword, string? source, int page, int size, string? status = null, string? visibility = null)
    {
        _ = new Pagination(page, size).Offset;
        if (keyword?.Length > 200 || source is not null && !TradeOpportunityPolicy.SourceTypes.Contains(source) ||
            status is not null && !TradeOpportunityPolicy.Statuses.Contains(status) ||
            visibility is not null && !TradeOpportunityPolicy.Visibilities.Contains(visibility))
            throw new RequestFailure(400, "INVALID_OPPORTUNITY_FILTER");
    }
    public static async Task<Guid> RequireViewerAsync(ICurrentActor actor, IOpportunityRepository repository, Guid tenant, CancellationToken ct)
    {
        if (tenant == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        var company = actor.CompanyId ?? Guid.Empty;
        OpportunityActor.CompanyOwner(actor, company);
        if (!await repository.EligibleAsync(tenant, company, ct)) throw new RequestFailure(403, "ELIGIBLE_COMPANY_MEMBERSHIP_REQUIRED");
        return company;
    }
}
public sealed class GetTradeOpportunitiesHandler(IAssociationOpportunityAccess access, IOpportunityRepository repository)
    : IRequestHandler<GetTradeOpportunitiesQuery, PagedResult<TradeOpportunityView>>
{
    public Task<PagedResult<TradeOpportunityView>> Handle(GetTradeOpportunitiesQuery request, CancellationToken ct)
    {
        access.RequireManager(request.TenantId);
        OpportunityQueryPolicy.Validate(request.Keyword, request.SourceType, request.Page, request.PageSize, request.Status, request.Visibility);
        return repository.ListAsync(request, ct);
    }
}
public sealed class GetTradeOpportunityHandler(ICurrentActor actor, IAssociationOpportunityAccess access,
    IOpportunityRepository repository, IClock clock) : IRequestHandler<GetTradeOpportunityQuery, TradeOpportunityView>
{
    public async Task<TradeOpportunityView> Handle(GetTradeOpportunityQuery request, CancellationToken ct)
    {
        TradeOpportunityView? result;
        if (request.Management)
        {
            access.RequireManager(request.TenantId);
            result = await repository.GetManagedAsync(request.TenantId, request.TradeOpportunityId, ct);
        }
        else
        {
            var company = await OpportunityQueryPolicy.RequireViewerAsync(actor, repository, request.TenantId, ct);
            result = await repository.GetVisibleAsync(request.TenantId, request.TradeOpportunityId, company, clock.UtcNow, ct);
        }
        return result ?? throw new RequestFailure(404, "OPPORTUNITY_NOT_FOUND");
    }
}
public sealed class SearchAvailableTradeOpportunitiesHandler(ICurrentActor actor, IOpportunityRepository repository, IClock clock)
    : IRequestHandler<SearchAvailableTradeOpportunitiesQuery, PagedResult<TradeOpportunityView>>
{
    public async Task<PagedResult<TradeOpportunityView>> Handle(SearchAvailableTradeOpportunitiesQuery request, CancellationToken ct)
    {
        OpportunityQueryPolicy.Validate(request.Keyword, request.SourceType, request.Page, request.PageSize);
        var company = await OpportunityQueryPolicy.RequireViewerAsync(actor, repository, request.TenantId, ct);
        return await repository.SearchAsync(request, company, clock.UtcNow, ct);
    }
}
public sealed class GetMyOpportunityInvitationsHandler(ICurrentActor actor, IOpportunityRepository repository)
    : IRequestHandler<GetMyOpportunityInvitationsQuery, PagedResult<InvitationView>>
{
    public Task<PagedResult<InvitationView>> Handle(GetMyOpportunityInvitationsQuery request, CancellationToken ct)
    {
        OpportunityActor.CompanyOwner(actor, request.CompanyId);
        _ = new Pagination(request.Page, request.PageSize).Offset;
        return repository.GetInvitationsAsync(request.CompanyId, request.Page, request.PageSize, ct);
    }
}
public sealed class GetSavedOpportunitiesHandler(ICurrentActor actor, IOpportunityRepository repository, IClock clock)
    : IRequestHandler<GetSavedOpportunitiesQuery, PagedResult<SavedOpportunityView>>
{
    public Task<PagedResult<SavedOpportunityView>> Handle(GetSavedOpportunitiesQuery request, CancellationToken ct)
    {
        var account = OpportunityActor.CompanyOwner(actor, request.CompanyId);
        _ = new Pagination(request.Page, request.PageSize).Offset;
        if (request.ObjectType is not null && !TradeOpportunityPolicy.SavedObjectTypes.Contains(request.ObjectType))
            throw new RequestFailure(400, "INVALID_SAVED_OBJECT_TYPE");
        return repository.GetSavedAsync(account, request.CompanyId, request.ObjectType, request.Page, request.PageSize, clock.UtcNow, ct);
    }
}

public sealed record GetSentOpportunityInvitationsQuery(Guid TenantId, Guid? OpportunityId = null, string? Status = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<InvitationView>>;
public sealed class GetSentOpportunityInvitationsHandler(IAssociationOpportunityAccess access, IOpportunityRepository repository)
    : IRequestHandler<GetSentOpportunityInvitationsQuery, PagedResult<InvitationView>>
{
    public Task<PagedResult<InvitationView>> Handle(GetSentOpportunityInvitationsQuery r, CancellationToken ct)
    {
        access.RequireManager(r.TenantId);
        _ = new Pagination(r.Page, r.PageSize).Offset;
        if (r.OpportunityId == Guid.Empty || r.Status is not null && !new[] { "PENDING", "ACCEPTED", "DECLINED", "CANCELLED" }.Contains(r.Status))
            throw new RequestFailure(400, "INVALID_INVITATION_FILTER");
        return repository.GetSentInvitationsAsync(r.TenantId, r.OpportunityId, r.Status, r.Page, r.PageSize, ct);
    }
}
