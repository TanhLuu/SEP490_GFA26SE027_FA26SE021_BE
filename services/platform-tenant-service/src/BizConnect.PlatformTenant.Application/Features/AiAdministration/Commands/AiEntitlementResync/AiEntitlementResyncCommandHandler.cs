using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.AiEntitlementResync;
/// <summary>Super Admin "sync now": pushes current AI entitlements without waiting for the background cycle.</summary>
public sealed class AiEntitlementResyncCommandHandler(ICurrentAccount account, ITenantStore tenants, BizConnect.PlatformTenant.Application.Features.AiEntitlements.IAiEntitlementClient client, IMediator sync) : IRequestHandler<AiEntitlementResyncCommand, AiEntitlementResyncResponse>
{
    public async Task<AiEntitlementResyncResponse> Handle(AiEntitlementResyncCommand command, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        if (command.TenantId is { } id && (id == Guid.Empty || await tenants.GetDetailsAsync(id, ct)is null))
            throw new NotFoundException("Association not found.");
        try
        {
            if (command.TenantId is { } tenant)
            {
                foreach (var capability in BizConnect.PlatformTenant.Application.Features.AiEntitlements.AiEntitlementRules.FeatureCodes)
                    await client.SendAsync(await sync.Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.EvaluateAiEntitlement.EvaluateAiEntitlementCommand(tenant, capability), ct), ct);
                return new(1);
            }

            var sent = 0;
            var failed = 0;
            Guid? after = null;
            do
            {
                var page = await sync.Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements.SynchronizeAiEntitlementsCommand(after, 100, 100), ct);
                sent += page.Sent;
                failed += page.Failed;
                after = page.NextTenant;
            }
            while (after is not null);
            return new(sent, failed);
        }
        catch (InvalidOperationException e)when (e.Message == "AI_SYNC_NOT_CONFIGURED")
        {
            throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
        }
        catch (Exception e)when (e is not OperationCanceledException and not NotFoundException and not AiAdministrationFailure)
        {
            throw new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE");
        }
    }
}
