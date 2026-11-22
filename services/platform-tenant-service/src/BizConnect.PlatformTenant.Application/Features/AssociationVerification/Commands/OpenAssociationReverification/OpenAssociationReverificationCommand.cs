using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;
public sealed record OpenAssociationReverificationCommand(Guid tenantId, AssociationReverificationRequest input) : IRequest<AssociationLegalView>;
