using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.SendBusinessIntroduction;

/// <summary>An eligible member introduces two other companies of their association to each other.</summary>
public sealed class SendBusinessIntroductionCommandHandler(ICurrentActor actor, IMemberReferralFeatureGate feature,
    INetworkingStore repository, ConnectionContextValidator contexts, INetworkingUnitOfWork unitOfWork, IClock clock,
    NetworkingActions networking) : IRequestHandler<SendBusinessIntroductionCommand, IntroductionView>
{
    public async Task<IntroductionView> Handle(SendBusinessIntroductionCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        if (r.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        await feature.RequireEnabledAsync(r.TenantId, r.CompanyId, ct); // Resolve external entitlement before transaction.
        var (introducer, tenant, from, to, need) = (r.CompanyId, r.TenantId, r.FromCompanyId, r.ToCompanyId, r.BusinessNeedId);
        return await NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var introduction = BusinessIntroductionRules.Send("BUSINESS", introducer, from, to, need, r.Message, clock.UtcNow);
            await contexts.RequirePairAsync(tenant, from, to, null, token);
            if (!await contexts.EligibleAsync(tenant, introducer, token))
                throw new RequestFailure(403, "ELIGIBLE_INTRODUCER_REQUIRED");
            await contexts.IntroductionObjectsAsync(tenant, introducer, from, need, token, requireOwnerInPair: false);
            await contexts.IntroductionObjectsAsync(tenant, from, to, need, token);
            repository.Add(introduction);
            await networking.IntroductionEventAsync(introduction, "Sent", token);
            return IntroductionView.From(introduction);
        }, ct));
    }
}
