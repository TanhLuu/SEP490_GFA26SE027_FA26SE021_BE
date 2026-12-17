using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Directory;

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

public sealed record IndustryView(Guid IndustryId, string IndustryName);

public sealed record CompanyView(Guid CompanyId, string DisplayName, string? Description,
    string? LogoObjectKey, IReadOnlyList<IndustryView> Industries, CompanyConnectionView? Connection = null, IReadOnlyList<Guid>? SharedTenantIds = null);

public sealed record CompanyConnectionView(Guid ConnectionId, string Status, bool IsIncoming, DateTimeOffset? RetryAt = null, long Version = 0);

public sealed record DirectoryAccess(Guid TenantId, Guid? CompanyId);

public interface ICompanyDirectoryStore
{
    Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken);
    Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access,
        CancellationToken cancellationToken);
    Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken cancellationToken);
}

public sealed class DirectoryAuthorization(ICurrentActor actor, ICompanyDirectoryStore repository)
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
                return new DirectoryAccess(tenantId, companyId);
            throw new RequestFailure(403, "ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED");
        }
        // IAM has no B2B permission catalog or scoped role contract yet.
        // Association admin/custom tenant staff must not receive implicit access.
        throw new RequestFailure(403, "B2B_PERMISSION_CATALOG_DEPENDENCY");
    }
}
