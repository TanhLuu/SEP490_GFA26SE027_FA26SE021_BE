using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
public sealed record SubmitAssociationLegalCommand(Guid tenantId, Guid verificationId, long version, string? taxId = null) : IRequest<AssociationLegalView>;
