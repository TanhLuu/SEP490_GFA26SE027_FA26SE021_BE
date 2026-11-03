using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
public sealed class RequestAssociationLegalInformationCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<RequestAssociationLegalInformationCommand, AssociationLegalView>
{
    public Task<AssociationLegalView> Handle(RequestAssociationLegalInformationCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return DecideAsync(verificationId, input, (current, _, _) =>
        {
            if (current.Status != SUBMITTED)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = NEED_MORE_INFO;
            current.DecisionReason = Required(input.Reason);
        }, ct);
    }
}
