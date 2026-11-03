using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;
public sealed class SynchronizeAiEntitlementsCommandHandler(AiEntitlementsActions actions) : IRequestHandler<SynchronizeAiEntitlementsCommand, AiEntitlementSyncResult>
{
    public Task<AiEntitlementSyncResult> Handle(SynchronizeAiEntitlementsCommand request, CancellationToken cancellationToken) => actions.SynchronizeAiEntitlementsAsync(request.AfterTenant, request.Size, request.MaxPages, cancellationToken);
}
