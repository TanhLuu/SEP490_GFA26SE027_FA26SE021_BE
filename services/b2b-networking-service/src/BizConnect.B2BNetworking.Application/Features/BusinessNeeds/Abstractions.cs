using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

public sealed record BusinessNeedView(Guid BusinessNeedId, Guid CompanyId, Guid CreatedByAccountId,
    string Title, string Description, string NeedType, string Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    long Version, IReadOnlyList<Guid> AssociationScopeTenantIds, BusinessNeedTradeDetails? Trade = null, string? UnitName = null, DateTimeOffset? ExpiresAt = null,
    string? PackContentUnitName = null, Features.ProductCategories.ProductCategorySummary? ProductCategory = null)
{
    public CompanyConnectionView? Connection { get; init; }
    /// <summary>Who posted it, when posts of several companies are read (association search and detail).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CompanyName { get; init; }
    public static BusinessNeedView From(BusinessNeed need, DateTimeOffset? now = null) => new(need.BusinessNeedId, need.CompanyId,
        need.CreatedByAccountId, need.Title, need.Description, need.NeedType.ToString(), BusinessNeedPolicy.EffectiveStatus(need.Status, need.ExpiresAt, now ?? DateTimeOffset.UtcNow).ToString(),
        need.CreatedAt, need.UpdatedAt, need.Version,
        need.Scopes.Select(x => x.TenantId).Order().ToArray(), need.Trade(), need.Unit?.Name, need.ExpiresAt, need.PackContentUnit?.Name,
        need.ProductCategory is { } category ? new(category.ProductCategoryId, category.Code, category.Name, category.Parent?.Name) : null);
}

public interface IBusinessNeedStore
{
    Task<ProductCategory> SelectableCategoryAsync(Guid? id, CancellationToken ct);
    Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken cancellationToken);
    Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken);
    Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) =>
        Task.FromException<IReadOnlyList<Guid>>(new RequestFailure(503, "MEMBERSHIP_BENEFIT_SOURCE_UNAVAILABLE"));
    Task ValidateTradeReferencesAsync(BusinessNeedTradeDetails? trade, BusinessNeedTradeDetails? previous, CancellationToken ct) =>
        trade?.UnitId is null ? Task.CompletedTask : Task.FromException(new RequestFailure(503, "MEASUREMENT_UNIT_CATALOG_UNAVAILABLE"));
    void Add(BusinessNeed need);
    /// <summary>Removes a draft with its association scopes.</summary>
    void Remove(BusinessNeed need) => throw new NotSupportedException();
    Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken cancellationToken);
    Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken cancellationToken);
    Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId,
        CancellationToken cancellationToken);
    Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId,
        CancellationToken cancellationToken);
}

public interface IBusinessNeedUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken);
}

public static class BusinessNeedAuthorization
{
    public static Guid RequireCompanyOwner(ICurrentActor actor, Guid companyId)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (companyId == Guid.Empty) throw new RequestFailure(400, "INVALID_COMPANY");
        if (actor.Role != "BUSINESS_OWNER" || actor.ScopeType != "COMPANY" || actor.CompanyId != companyId)
            throw new RequestFailure(403, "BUSINESS_NEED_OWNER_REQUIRED");
        return actor.AccountId.Value;
    }

    public static async Task RequireActiveCompanyAsync(IBusinessNeedStore repository, Guid companyId, CancellationToken ct)
    {
        if (!await repository.IsCompanyActiveAsync(companyId, ct))
            throw new RequestFailure(403, "ACTIVE_COMPANY_PROJECTION_REQUIRED");
    }
    public static async Task RequireScopesAsync(IBusinessNeedStore repository, Guid companyId,
        IReadOnlyCollection<Guid> scopes, CancellationToken ct)
    {
        if (!await repository.AreScopesEligibleAsync(companyId, scopes, ct))
            throw new RequestFailure(403, "ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED");
    }
}

public static class BusinessNeedExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (BusinessNeedRuleViolation failure)
        { throw new RequestFailure(failure.Conflict ? 409 : 400, failure.Message); }
    }
}

