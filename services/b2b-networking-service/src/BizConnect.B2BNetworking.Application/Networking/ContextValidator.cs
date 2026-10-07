using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Opportunities;

namespace BizConnect.B2BNetworking.Application.Networking;

public sealed class ConnectionContextValidator(IOpportunityRepository opportunities, IBusinessNeedRepository needs,
    INetworkingRepository networking, IClock clock)
{
    public async Task RequirePairAsync(Guid tenant, Guid from, Guid to, EventContextProof? proof, CancellationToken ct)
    {
        if (proof?.AllowsCrossAssociation == true)
        {
            if (!await needs.IsCompanyActiveAsync(from, ct) || !await needs.IsCompanyActiveAsync(to, ct))
                throw new RequestFailure(403, "ACTIVE_COMPANIES_REQUIRED");
        }
        else if (!await opportunities.EligibleAsync(tenant, from, ct) || !await opportunities.EligibleAsync(tenant, to, ct))
            throw new RequestFailure(403, "SAME_TENANT_MEMBERSHIP_REQUIRED");
    }
    public async Task ValidateAsync(Guid tenant, Guid requester, Guid target, string source, Guid? reference,
        EventContextProof? proof, CancellationToken ct)
    {
        NetworkingPolicy.Context(tenant, source, reference);
        var pair = CompanyPair.Create(requester, target);
        await RequirePairAsync(tenant, requester, target, proof, ct);
        if (source == "BUSINESS_NEED")
        {
            var need = await needs.GetDiscoverableAsync(tenant, reference!.Value, requester, clock.UtcNow, ct);
            if (need is null || need.CompanyId != target) throw new RequestFailure(404, "CONNECTION_CONTEXT_NOT_VISIBLE");
        }
        else if (source == "TRADE_OPPORTUNITY")
        {
            if (await opportunities.GetVisibleAsync(tenant, reference!.Value, requester, clock.UtcNow, ct) is null)
                throw new RequestFailure(404, "CONNECTION_CONTEXT_NOT_VISIBLE");
        }
        else if (source == "INTRODUCTION")
        {
            var introduction = await networking.GetIntroductionAsync(reference!.Value, ct);
            if (introduction is null || introduction.Status != "ACCEPTED" ||
                CompanyPair.Create(introduction.FromCompanyId, introduction.ToCompanyId) != pair ||
                introduction.IntroducerType == "ASSOCIATION" && introduction.IntroducerId != tenant)
                throw new RequestFailure(404, "CONNECTION_CONTEXT_NOT_VISIBLE");
            // Revalidate any related provenance; a referral never grants hidden-object access.
            await IntroductionObjectsAsync(tenant, requester, target, introduction.BusinessNeedId,
                introduction.TradeOpportunityId, ct);
        }
        else if (source == "EVENT" && (proof is null || proof.EventId != reference || proof.TenantId != tenant || proof.Pair != pair))
            throw new RequestFailure(403, "EVENT_CONTEXT_PROOF_REQUIRED");
    }
    public async Task IntroductionObjectsAsync(Guid tenant, Guid from, Guid to, Guid? needId, Guid? opportunityId, CancellationToken ct, bool requireOwnerInPair = true)
    {
        if (needId.HasValue)
        {
            var fromView = await needs.GetDiscoverableAsync(tenant, needId.Value, from, clock.UtcNow, ct);
            var toView = await needs.GetDiscoverableAsync(tenant, needId.Value, to, clock.UtcNow, ct);
            if (fromView is null || toView is null || requireOwnerInPair && fromView.CompanyId != from && fromView.CompanyId != to)
                throw new RequestFailure(404, "INTRODUCTION_CONTEXT_NOT_VISIBLE");
        }
        if (opportunityId.HasValue && (await opportunities.GetVisibleAsync(tenant, opportunityId.Value, from, clock.UtcNow, ct) is null ||
            await opportunities.GetVisibleAsync(tenant, opportunityId.Value, to, clock.UtcNow, ct) is null))
            throw new RequestFailure(404, "INTRODUCTION_CONTEXT_NOT_VISIBLE");
    }
}
