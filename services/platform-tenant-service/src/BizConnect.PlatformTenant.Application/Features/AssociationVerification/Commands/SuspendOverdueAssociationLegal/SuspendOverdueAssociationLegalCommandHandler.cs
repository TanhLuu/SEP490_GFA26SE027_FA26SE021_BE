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

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;
public sealed class SuspendOverdueAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<SuspendOverdueAssociationLegalCommand, AssociationLegalView>
{
    public Task<AssociationLegalView> Handle(SuspendOverdueAssociationLegalCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        return DecideAsync(verificationId, new AssociationVerificationDecision { Version = input.Version }, (current, tenant, now) =>
        {
            if (current.Kind != AssociationVerificationKind.REVERIFICATION || current.Severity != AssociationVerificationSeverity.SUSPEND || !current.IsOverdue(now) || current.SuspendedByCase)
                throw Rule("LEGAL_VERIFICATION_NOT_OVERDUE");
            if (tenant.Status != TenantStatus.ACTIVE)
                throw Rule("TENANT_NOT_ACTIVE");
            const string reason = "Quá hạn bổ sung hồ sơ pháp lý theo yêu cầu của quản trị nền tảng.";
            tenant.Suspend(Actor, reason, now);
            StatusNotice(tenant, reason, now);
            current.SuspendedByCase = true;
        }, ct, notify: false);
    }
}
