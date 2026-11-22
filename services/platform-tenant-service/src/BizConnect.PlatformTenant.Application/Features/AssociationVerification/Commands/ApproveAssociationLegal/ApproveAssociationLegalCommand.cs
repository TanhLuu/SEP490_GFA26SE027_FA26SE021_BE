using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;
public sealed record ApproveAssociationLegalCommand(Guid verificationId, AssociationVerificationDecision input) : IRequest<AssociationLegalView>;
