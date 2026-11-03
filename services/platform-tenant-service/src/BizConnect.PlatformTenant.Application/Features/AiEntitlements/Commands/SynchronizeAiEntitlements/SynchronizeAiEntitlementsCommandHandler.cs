using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;
public sealed class SynchronizeAiEntitlementsCommandHandler(IMediator mediator, IAiEntitlementClient client) : IRequestHandler<SynchronizeAiEntitlementsCommand, AiEntitlementSyncResult>
{
    public async Task<AiEntitlementSyncResult> Handle(SynchronizeAiEntitlementsCommand request, CancellationToken ct)
    {
        var afterTenant = request.AfterTenant;
        var size = request.Size;
        var maxPages = request.MaxPages;
        if (size is < 1 or > 200 || maxPages is < 1 or > 100 || afterTenant == Guid.Empty)
            throw new ArgumentException("Invalid reconciliation bounds.");
        var sent = 0;
        var failed = 0;
        for (var page = 0; page < maxPages; page++)
        {
            var tenants = await mediator.Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Queries.PageAiTenants.PageAiTenantsQuery(afterTenant, size), ct);
            foreach (var tenant in tenants)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    foreach (var capability in AiEntitlementRules.FeatureCodes)
                        await client.SendAsync(await mediator.Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.EvaluateAiEntitlement.EvaluateAiEntitlementCommand(tenant, capability), ct), ct);
                    sent++;
                }
                catch (OperationCanceledException)when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // One tenant must not starve other leases. The next full cycle
                    // retries it. Report the count without signed-client details.
                    failed++;
                }

                afterTenant = tenant;
            }

            if (tenants.Count < size)
                return new(sent, null, failed);
        }

        return new(sent, afterTenant, failed);
    }
}
