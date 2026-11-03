using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
public sealed record RejectAssociationLegalCommand(Guid verificationId, AssociationVerificationDecision input) : IRequest<AssociationLegalView>;
