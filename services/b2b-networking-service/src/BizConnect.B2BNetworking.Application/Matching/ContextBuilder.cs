using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Application.Opportunities;
namespace BizConnect.B2BNetworking.Application.Matching;

public static class MatchingPolicy
{
    public static void Need(BusinessNeed need, Guid tenant, bool eligibleOwner, DateTimeOffset now)
    {
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (need.Visibility == "PRIVATE") throw new RequestFailure(403, "PRIVATE_NEED_AI_MATCHING_DENIED");
        if (need.Status != "ACTIVE" || !BusinessNeedPolicy.IsEffective(need.ValidFrom, need.ValidUntil, now))
            throw new RequestFailure(409, "MATCHING_NEED_NOT_EFFECTIVE");
        if (!eligibleOwner || !need.Scopes.Any(x => x.TenantId == tenant) ||
            need.Visibility is not ("ASSOCIATION_SCOPED" or "CROSS_ASSOCIATION_OPT_IN" or "PUBLIC"))
            throw new RequestFailure(403, "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
    }
    public static void Opportunity(TradeOpportunity opportunity, Guid tenant, DateTimeOffset now)
    {
        if (opportunity.TenantId != tenant) throw new RequestFailure(404, "MATCHING_OPPORTUNITY_NOT_FOUND");
        if (!TradeOpportunityPolicy.IsAvailable(opportunity.Status, opportunity.ValidUntil, now))
            throw new RequestFailure(409, "MATCHING_OPPORTUNITY_NOT_EFFECTIVE");
        if (opportunity.Visibility is not ("MEMBERS_ONLY" or "INVITED_ONLY"))
            throw new RequestFailure(403, "MATCHING_OPPORTUNITY_VISIBILITY_DENIED");
    }
    public static bool Candidate(string status, string membershipStatus, string visibility) =>
        status == "ACTIVE" && membershipStatus == "ACTIVE" && visibility is "PUBLIC" or "MEMBERS_ONLY";
    public static bool Capability(string status, string visibility) =>
        status == "ACTIVE" && visibility is "PUBLIC" or "MEMBERS_ONLY";
}
public sealed class MatchingContextBuilder(IMatchingContextRepository repository, ICurrentActor actor,
    IAssociationOpportunityAccess association, IClock clock, MatchingLimits limits)
{
    public async Task<MatchingContext> NeedAsync(Guid company, Guid id, Guid tenant, int? topK,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        var k = limits.TopK(topK);
        if (tenant == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        var need = await repository.NeedAsync(company, id, ct) ?? throw new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");
        MatchingPolicy.Need(need, tenant, await repository.EligibleAsync(tenant, company, ct), clock.UtcNow);
        var subject = new MatchingSubject("NEED", need.BusinessNeedId, limits.Text(need.Title), limits.Text(need.Description),
            need.NeedType, need.Visibility, need.ValidUntil, []);
        return new(tenant, subject, k, await repository.CandidatesAsync(tenant, company, limits, restrictTo, ct));
    }
    public async Task<MatchingContext> OpportunityAsync(Guid tenant, Guid id, int? topK,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        association.RequireManager(tenant);
        var k = limits.TopK(topK);
        var opportunity = await repository.OpportunityAsync(tenant, id, ct) ?? throw new RequestFailure(404, "MATCHING_OPPORTUNITY_NOT_FOUND");
        MatchingPolicy.Opportunity(opportunity, tenant, clock.UtcNow);
        if (opportunity.Requirements.Count > limits.MaxRequirements) throw new RequestFailure(400, "MATCHING_REQUIREMENT_LIMIT");
        var subject = new MatchingSubject("OPPORTUNITY", opportunity.TradeOpportunityId, limits.Text(opportunity.Title),
            limits.Text(opportunity.Description), opportunity.SourceType, opportunity.Visibility, opportunity.ValidUntil,
            opportunity.Requirements.OrderBy(x => x.RequirementId).Select(x => new MatchingRequirement(x.RequirementType,
                limits.Text(x.RequirementText), x.IsMandatory)).ToArray());
        // INVITED_ONLY candidates are suggestions to staff, not Company visibility grants/invitations.
        return new(tenant, subject, k, await repository.CandidatesAsync(tenant, null, limits, restrictTo, ct));
    }
}

