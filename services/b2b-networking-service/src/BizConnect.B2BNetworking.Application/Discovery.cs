using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application;

public sealed record Pagination(int Page = 1, int PageSize = 20)
{
    public int Offset
    {
        get
        {
            if (Page < 1 || PageSize < 1 || PageSize > 100 || (long)(Page - 1) * PageSize > int.MaxValue)
                throw new RequestFailure(400, "INVALID_PAGINATION");
            return (Page - 1) * PageSize;
        }
    }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
public sealed record IndustryView(Guid IndustryId, string IndustryName, bool IsPrimary);
public sealed record CapabilityView(Guid CapabilityId, string Name, string Description);
public sealed record CompanyView(Guid CompanyId, string DisplayName, string? Description,
    string? LogoObjectKey, IReadOnlyList<IndustryView> Industries, IReadOnlyList<CapabilityView> Capabilities);
public sealed record DirectoryAccess(Guid TenantId, Guid? CompanyId, bool EligibleMember);

public static class DiscoveryVisibility
{
    // Unknown source values are denied. MEMBERS_ONLY is a local policy input,
    // not an assertion that the currently absent producer uses this literal.
    public static bool CanSee(string status, string visibility, bool ownCompany, bool eligibleMember) =>
        status == "ACTIVE" && (visibility == "PUBLIC" ||
            visibility == "MEMBERS_ONLY" && eligibleMember ||
            ownCompany && visibility is "PRIVATE" or "CONNECTED_ONLY");
}

public interface ICompanyDirectoryRepository
{
    Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken);
    Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access,
        CancellationToken cancellationToken);
    Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken cancellationToken);
}

public sealed class DirectoryAuthorization(ICurrentActor actor, ICompanyDirectoryRepository repository)
{
    public async Task<DirectoryAccess> AuthorizeAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty)
            throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (tenantId == Guid.Empty)
            throw new RequestFailure(400, "INVALID_TENANT");
        if (actor.Role == "BUSINESS_OWNER" && actor.ScopeType == "COMPANY" &&
            actor.CompanyId is { } companyId && companyId != Guid.Empty)
        {
            if (await repository.HasEligibleMembershipAsync(tenantId, companyId, cancellationToken))
                return new DirectoryAccess(tenantId, companyId, true);
            throw new RequestFailure(403, "ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED");
        }
        // IAM has no B2B permission catalog or scoped role contract yet.
        // Association admin/custom tenant staff must not receive implicit access.
        throw new RequestFailure(403, "B2B_PERMISSION_CATALOG_DEPENDENCY");
    }
}

public sealed record SearchCompaniesQuery(Guid TenantId, string? Keyword = null, Guid? IndustryId = null,
    Guid? CapabilityId = null, string? CapabilityKeyword = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<CompanyView>>;

public sealed record GetCompanyDirectoryProfileQuery(Guid TenantId, Guid CompanyId) : IRequest<CompanyView>;

public sealed class SearchCompaniesHandler(ICurrentActor actor, ICompanyDirectoryRepository repository)
    : IRequestHandler<SearchCompaniesQuery, PagedResult<CompanyView>>
{
    public async Task<PagedResult<CompanyView>> Handle(SearchCompaniesQuery request, CancellationToken cancellationToken)
    {
        _ = new Pagination(request.Page, request.PageSize).Offset;
        if (request.Keyword?.Length > 200 || request.CapabilityKeyword?.Length > 200 ||
            request.IndustryId == Guid.Empty || request.CapabilityId == Guid.Empty)
            throw new RequestFailure(400, "INVALID_SEARCH_FILTER");
        var access = await new DirectoryAuthorization(actor, repository).AuthorizeAsync(request.TenantId, cancellationToken);
        return await repository.SearchAsync(request, access, cancellationToken);
    }
}

public sealed class GetCompanyDirectoryProfileHandler(ICurrentActor actor, ICompanyDirectoryRepository repository)
    : IRequestHandler<GetCompanyDirectoryProfileQuery, CompanyView>
{
    public async Task<CompanyView> Handle(GetCompanyDirectoryProfileQuery request, CancellationToken cancellationToken)
    {
        var access = await new DirectoryAuthorization(actor, repository).AuthorizeAsync(request.TenantId, cancellationToken);
        return await repository.GetAsync(request.CompanyId, access, cancellationToken)
            ?? throw new RequestFailure(404, "COMPANY_NOT_FOUND");
    }
}
