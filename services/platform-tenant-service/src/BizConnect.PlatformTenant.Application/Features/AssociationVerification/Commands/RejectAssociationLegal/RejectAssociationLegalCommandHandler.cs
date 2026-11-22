using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
public sealed class RejectAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<RejectAssociationLegalCommand, AssociationLegalView>
{
    public Task<AssociationLegalView> Handle(RejectAssociationLegalCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return DecideAsync(verificationId, input, (current, _, now) =>
        {
            if (current.Status != SUBMITTED)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = REJECTED;
            current.DecisionReason = Required(input.Reason);
            current.DecidedAt = now;
        }, ct);
    }
}
