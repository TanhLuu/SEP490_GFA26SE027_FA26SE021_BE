using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;
public sealed record CheckAssociationLegalAccessCommand(Guid tenantId, bool write) : IRequest;
