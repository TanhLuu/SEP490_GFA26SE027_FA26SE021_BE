using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelOwnAssociationLegal;
/// <summary>The administrator cancels the optional documents the association added on its own, any time before the platform
/// decides. A request of the platform or a Super Admin is not theirs to cancel. Files and history stay.</summary>
public sealed class CancelOwnAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<CancelOwnAssociationLegalCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(CancelOwnAssociationLegalCommand request, CancellationToken ct)
    {
        var types = await catalog.ListAsync(ct);
        await WriteAsync(request.tenantId, async (_, now) =>
        {
            var current = await OpenAsync(request.tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            RequireSame(current, request.verificationId, request.version);
            if (!await SelfSubmittedAsync(current, ct))
                throw Rule("LEGAL_VERIFICATION_NOT_OWN");
            var from = current.Status;
            current.Status = CANCELLED;
            // The platform's earlier message belongs to the round it returned (kept in the history), not to this end.
            current.DecisionReason = null;
            current.DecidedAt = null;
            Touch(current, now);
            History(current, from, CANCELLED, null, now);
        }, ct);
        return await ViewAsync(request.tenantId, types, ct);
    }
}
