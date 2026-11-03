using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;
public sealed record SynchronizeAiEntitlementsCommand(Guid? AfterTenant, int Size, int MaxPages) : IRequest<AiEntitlementSyncResult>;
