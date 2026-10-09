using BizConnect.B2BNetworking.Domain;

namespace BizConnect.B2BNetworking.Application.Opportunities;

public interface IAssociationOpportunityAccess
{
    Guid RequireManager(Guid tenantId);
}
// Authority is populated only by uncached live IAM permission evaluation.
public sealed class AssociationOpportunityAccess(ICurrentActor actor) : IAssociationOpportunityAccess
{
    public Guid RequireManager(Guid tenantId)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (tenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        if (actor.ScopeType != "TENANT" || actor.TenantId != tenantId || actor.Role == "BUSINESS_OWNER")
            throw new RequestFailure(403, "ASSOCIATION_TENANT_ACTOR_REQUIRED");
        if (actor.Role is not ("ASSOCIATION_ADMIN" or "CUSTOM") || !actor.Permissions.Contains("B2B_OPPORTUNITY_MANAGE"))
            throw new RequestFailure(403, "B2B_PERMISSION_REQUIRED");
        return actor.AccountId.Value;
    }
}
public static class OpportunityActor
{
    public static Guid CompanyOwner(ICurrentActor actor, Guid companyId) =>
        BusinessNeeds.BusinessNeedAuthorization.RequireCompanyOwner(actor, companyId);
}
public sealed record RequirementView(Guid RequirementId, string RequirementType, string RequirementText, bool IsMandatory);
public sealed record TradeOpportunityView(Guid TradeOpportunityId, Guid TenantId, Guid CreatedByAccountId,
    string Title, string Description, string SourceType, string? ExternalPartyName, string Visibility, string Status,
    DateTimeOffset? ValidUntil, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<RequirementView> Requirements)
{
    public static TradeOpportunityView From(TradeOpportunity opportunity) => new(opportunity.TradeOpportunityId,
        opportunity.TenantId, opportunity.CreatedByAccountId, opportunity.Title, opportunity.Description, opportunity.SourceType,
        opportunity.ExternalPartyName, opportunity.Visibility, opportunity.Status, opportunity.ValidUntil, opportunity.CreatedAt,
        opportunity.UpdatedAt, opportunity.Requirements.OrderBy(x => x.RequirementId)
            .Select(x => new RequirementView(x.RequirementId, x.RequirementType, x.RequirementText, x.IsMandatory)).ToArray());
}
public sealed record InvitationView(Guid OpportunityInvitationId, Guid TradeOpportunityId, Guid CompanyId,
    Guid InvitedByAccountId, string Status, DateTimeOffset InvitedAt, DateTimeOffset? RespondedAt)
{
    public static InvitationView From(OpportunityInvitation invitation) => new(invitation.OpportunityInvitationId,
        invitation.TradeOpportunityId, invitation.CompanyId, invitation.InvitedByAccountId, invitation.Status,
        invitation.InvitedAt, invitation.RespondedAt);
}
public sealed record SavedOpportunityView(Guid SavedOpportunityId, string ObjectType, Guid ObjectId, DateTimeOffset SavedAt,
    string Title);

public interface IOpportunityUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}
public interface IOpportunityRepository
{
    Task<bool> EligibleAsync(Guid tenantId, Guid companyId, CancellationToken ct);
    Task<TradeOpportunity?> GetForMutationAsync(Guid tenantId, Guid opportunityId, CancellationToken ct);
    Task<TradeOpportunity?> GetByIdForMutationAsync(Guid opportunityId, CancellationToken ct);
    void Add(TradeOpportunity opportunity);
    Task<bool> HasInvitationAsync(Guid opportunityId, Guid companyId, CancellationToken ct);
    void Add(OpportunityInvitation invitation);
    Task<OpportunityInvitation?> GetInvitationForMutationAsync(Guid invitationId, CancellationToken ct);
    Task<PagedResult<TradeOpportunityView>> ListAsync(GetTradeOpportunitiesQuery query, CancellationToken ct);
    Task<TradeOpportunityView?> GetManagedAsync(Guid tenantId, Guid opportunityId, CancellationToken ct);
    Task<PagedResult<TradeOpportunityView>> SearchAsync(SearchAvailableTradeOpportunitiesQuery query, Guid companyId, DateTimeOffset now, CancellationToken ct);
    Task<TradeOpportunityView?> GetVisibleAsync(Guid tenantId, Guid opportunityId, Guid companyId, DateTimeOffset now, CancellationToken ct);
    Task<PagedResult<InvitationView>> GetSentInvitationsAsync(Guid tenantId, Guid? opportunityId, string? status, int page, int pageSize, CancellationToken ct);
    Task<PagedResult<InvitationView>> GetInvitationsAsync(Guid companyId, int page, int pageSize, CancellationToken ct);
    Task<bool> HasSavedAsync(Guid accountId, Guid companyId, string type, Guid objectId, CancellationToken ct);
    void Add(SavedOpportunity bookmark);
    Task<SavedOpportunity?> GetSavedForMutationAsync(Guid bookmarkId, Guid accountId, Guid companyId, CancellationToken ct);
    void Remove(SavedOpportunity bookmark);
    // One policy shared by save and list, using local joins and Phase-2 visibility.
    Task<bool> IsObjectVisibleAsync(Guid companyId, string type, Guid objectId, DateTimeOffset now, CancellationToken ct);
    Task<PagedResult<SavedOpportunityView>> GetSavedAsync(Guid accountId, Guid companyId, string? objectType,
        int page, int pageSize, DateTimeOffset now, CancellationToken ct);
}
public static class OpportunityExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (OpportunityRuleViolation failure) { throw new RequestFailure(failure.Conflict ? 409 : 400, failure.Message); }
    }
}
public sealed record OpportunityChangedV1(Guid TradeOpportunityId, Guid TenantId, string Status, DateTimeOffset UpdatedAt);
public sealed record InvitationChangedV1(Guid OpportunityInvitationId, Guid TradeOpportunityId, Guid CompanyId,
    string Status, DateTimeOffset? RespondedAt);

