using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelOwnAssociationLegal;
public sealed record CancelOwnAssociationLegalCommand(Guid tenantId, Guid verificationId, long version) : IRequest<AssociationLegalView>;
