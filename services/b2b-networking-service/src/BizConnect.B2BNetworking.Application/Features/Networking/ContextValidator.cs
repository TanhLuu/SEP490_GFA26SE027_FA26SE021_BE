using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

public sealed class ConnectionContextValidator(IBusinessNeedStore needs,
    INetworkingStore networking)
{
    public async Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) =>
        await needs.IsCompanyActiveAsync(company, ct) && await needs.AreScopesEligibleAsync(company, [tenant], ct);

    public async Task RequirePairAsync(Guid tenant, Guid from, Guid to, EventContextProof? proof, CancellationToken ct)
    {
        if (proof?.AllowsCrossAssociation == true)
        {
            if (!await needs.IsCompanyActiveAsync(from, ct) || !await needs.IsCompanyActiveAsync(to, ct))
                throw new RequestFailure(403, "ACTIVE_COMPANIES_REQUIRED");
        }
        else if (!await EligibleAsync(tenant, from, ct) || !await EligibleAsync(tenant, to, ct))
            throw new RequestFailure(403, "SAME_TENANT_MEMBERSHIP_REQUIRED");
    }
    public async Task ValidateAsync(Guid tenant, Guid requester, Guid target, string source, Guid? reference,
        EventContextProof? proof, CancellationToken ct)
    {
        NetworkingPolicy.Context(tenant, source, reference);
        var pair = CompanyPairRules.Create(requester, target);
        await RequirePairAsync(tenant, requester, target, proof, ct);
        if (source == "BUSINESS_NEED")
        {
            var need = await needs.GetDiscoverableAsync(tenant, reference!.Value, requester, ct);
            if (need is null || need.CompanyId != target) throw new RequestFailure(404, "CONNECTION_CONTEXT_NOT_VISIBLE");
        }
        else if (source == "INTRODUCTION")
        {
            var introduction = await networking.GetIntroductionAsync(reference!.Value, ct);
            if (introduction is null || introduction.Status != IntroductionStatus.ACCEPTED ||
                CompanyPairRules.Create(introduction.FromCompanyId, introduction.ToCompanyId) != pair)
                throw new RequestFailure(404, "CONNECTION_CONTEXT_NOT_VISIBLE");
            // Revalidate any related provenance; a referral never grants hidden-object access.
            await IntroductionObjectsAsync(tenant, requester, target, introduction.BusinessNeedId, ct);
        }
        else if (source == "EVENT" && (proof is null || proof.EventId != reference || proof.TenantId != tenant || proof.Pair != pair))
            throw new RequestFailure(403, "EVENT_CONTEXT_PROOF_REQUIRED");
    }
    public async Task IntroductionObjectsAsync(Guid tenant, Guid from, Guid to, Guid? needId, CancellationToken ct, bool requireOwnerInPair = true)
    {
        if (needId.HasValue)
        {
            var fromView = await needs.GetDiscoverableAsync(tenant, needId.Value, from, ct);
            var toView = await needs.GetDiscoverableAsync(tenant, needId.Value, to, ct);
            if (fromView is null || toView is null || requireOwnerInPair && fromView.CompanyId != from && fromView.CompanyId != to)
                throw new RequestFailure(404, "INTRODUCTION_CONTEXT_NOT_VISIBLE");
        }

    }
}
