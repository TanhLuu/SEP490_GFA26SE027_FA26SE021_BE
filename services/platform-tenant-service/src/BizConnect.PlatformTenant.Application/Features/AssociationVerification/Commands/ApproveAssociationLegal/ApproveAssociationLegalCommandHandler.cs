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

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;
public sealed class ApproveAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<ApproveAssociationLegalCommand, AssociationLegalView>
{
    public Task<AssociationLegalView> Handle(ApproveAssociationLegalCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return DecideAsync(verificationId, input, (current, tenant, now) =>
        {
            if (current.Status != SUBMITTED)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = APPROVED;
            current.DecisionReason = Clean(input.Reason);
            current.DecidedAt = now;
            Restore(current, tenant, "Hồ sơ pháp lý bổ sung đã được duyệt.", now);
        }, ct);
    }
}
