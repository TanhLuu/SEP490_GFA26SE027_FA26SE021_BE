using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;
public sealed record CancelAssociationLegalCommand(Guid verificationId, AssociationVerificationDecision input) : IRequest<AssociationLegalView>;
