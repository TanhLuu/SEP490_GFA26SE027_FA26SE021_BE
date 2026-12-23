using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RequestAssociationLegalInformation;
public sealed class RequestAssociationLegalInformationCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<RequestAssociationLegalInformationCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(RequestAssociationLegalInformationCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return await DecideAsync(verificationId, input, x => x.RequestMoreInfo, (current, tenant, self, types, now) =>
        {
            if (current.Status != SUBMITTED)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = NEED_MORE_INFO;
            current.DecisionReason = Required(input.Reason);
            if (current.Kind != AssociationVerificationKind.REVERIFICATION)
                return;
            current.DueAt = now.AddDays(DefaultDueDays);
            // What the association adds on its own stays optional: required documents get their own request.
            if (self)
                return;
            // Goes back as one group, by what is required now: the optional part leaves an otherwise required request.
            var required = RequiredTypes(current.RequestedDocumentTypes, types);
            if (required.Length > 0)
            {
                current.RequestedDocumentTypes = required;
                current.Severity = AssociationVerificationSeverity.SUSPEND;
                return;
            }

            current.Severity = AssociationVerificationSeverity.NOTICE;
            Restore(current, tenant, "Giấy tờ được yêu cầu không còn bắt buộc.", now);
            current.SuspendedByCase = false;
        }, ct);
    }
}
