using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;
public sealed class CancelAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<CancelAssociationLegalCommand, AssociationLegalView>
{
    public Task<AssociationLegalView> Handle(CancelAssociationLegalCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return DecideAsync(verificationId, input, x => x.Cancel, (current, tenant, self, _, now) =>
        {
            // What the association added on its own is its own to cancel; the platform approves, returns or rejects it.
            if (self)
                throw Rule("LEGAL_VERIFICATION_SELF_SUBMITTED");
            if (current.Kind != AssociationVerificationKind.REVERIFICATION || !current.IsOpen())
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            current.Status = CANCELLED;
            current.DecisionReason = Required(input.Reason);
            current.DecidedAt = now;
            Restore(current, tenant, "Quản trị nền tảng đã hủy yêu cầu xác minh lại hồ sơ pháp lý.", now);
        }, ct);
    }
}
