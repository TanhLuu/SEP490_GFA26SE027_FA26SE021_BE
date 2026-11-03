using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Reconcile;
public sealed class ReconcileCommandHandler(ISubscriptionReadStore reads, ISender mediator, ITenantAccessAuthorizer authorizer, TimeProvider clock, ISubscriptionInvoiceSynchronization? synchronization = null) : IRequestHandler<ReconcileCommand, SubscriptionResponse>
{
    public async Task<SubscriptionResponse> Handle(ReconcileCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (synchronization is null)
            throw new ServiceUnavailableException("Subscription synchronization is unavailable.");
        await synchronization.SynchronizeAsync(r.TenantId, r.SubscriptionId, null, ct);
        var tenantId = r.TenantId;
        var subscriptionId = r.SubscriptionId;
        var now = clock.GetUtcNow();
        {
            var term = await reads.FindAsync(tenantId, subscriptionId, ct) ?? throw new NotFoundException("Subscription was not found in this Tenant.");
            var immediate = term.Status == TenantSubscriptionStatus.PENDING_PAYMENT && (await ReadInstructionsAsync([subscriptionId], ct)).Contains(subscriptionId);
            return Map(term, now, immediate);
        }
    }

    private Task<HashSet<Guid>> ReadInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.ReadImmediateInstructions.ReadImmediateInstructionsQuery(ids), ct);
}
