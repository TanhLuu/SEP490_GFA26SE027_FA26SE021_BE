using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ResynchronizeAiEntitlements;
public sealed record ResynchronizeAiEntitlementsCommand(Guid? TenantId) : IRequest<AiEntitlementResyncResponse>;
