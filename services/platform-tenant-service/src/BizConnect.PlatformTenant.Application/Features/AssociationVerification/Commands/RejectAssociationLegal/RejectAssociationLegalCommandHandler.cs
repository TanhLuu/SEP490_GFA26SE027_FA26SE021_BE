using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;
/// <summary>
/// Rejects a submitted legal dossier. An enforced reverification also suspends an active association and, in the same
/// lock, opens one new request for the same documents (14 days) that owns the suspension, so approving it restores the
/// association. Only types still required count: with none left, and for an optional request or an initial dossier,
/// rejecting only closes. A suspension set by hand is never taken over.
/// </summary>
public sealed class RejectAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<RejectAssociationLegalCommand, AssociationLegalView>
{
    public const string SuspensionReason = "Hồ sơ pháp lý xác minh lại không được chấp nhận.";

    public async Task<AssociationLegalView> Handle(RejectAssociationLegalCommand request, CancellationToken ct)
    {
        var verificationId = request.verificationId;
        var input = request.input;
        Platform();
        var located = await reader.CaseAsync(verificationId, false, ct) ?? throw new NotFoundException("Legal dossier was not found.");
        var reason = Required(input.Reason);
        var types = await catalog.ListAsync(ct);
        await WriteAsync(located.TenantId, async (tenant, now) =>
        {
            var current = (await reader.CaseAsync(verificationId, true, ct))!;
            if (current.Version != input.Version)
                throw Stale();
            if (current.Status != SUBMITTED)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            var self = await SelfSubmittedAsync(current, ct);
            if (input.Consequence is not null)
                RequireConsequence(input.Consequence, (await ConsequencesAsync(current, tenant, self, types, ct)).Reject);
            var required = current.Kind == AssociationVerificationKind.REVERIFICATION && current.Severity == AssociationVerificationSeverity.SUSPEND ? RequiredTypes(current.RequestedDocumentTypes, types) : [];
            var enforced = required.Length > 0;
            var owns = enforced && current.SuspendedByCase;
            if (enforced && tenant.Status == TenantStatus.ACTIVE)
            {
                tenant.SuspendAutomatically(SuspensionReason, now);
                StatusNotice(tenant, SuspensionReason, now);
                owns = true;
            }

            if (!enforced)
                Restore(current, tenant, "Giấy tờ được yêu cầu không còn bắt buộc.", now);
            current.Status = REJECTED;
            current.DecisionReason = reason;
            current.DecidedAt = now;
            current.DecidedByAccountId = Actor;
            current.SuspendedByCase = false;
            Touch(current, now);
            History(current, SUBMITTED, REJECTED, reason, now);
            Notice(current, "AA", now, self);
            if (!enforced)
                return;
            // The closed dossier leaves the one-open-dossier slot before the remediation request takes it.
            await writer.FlushAsync(ct);
            var next = new LegalVerificationCase
            {
                VerificationId = Guid.NewGuid(),
                TenantId = current.TenantId,
                Kind = AssociationVerificationKind.REVERIFICATION,
                Status = DRAFT,
                RequestedDocumentTypes = required,
                Reason = current.Reason,
                DueAt = now.AddDays(DefaultDueDays),
                Severity = AssociationVerificationSeverity.SUSPEND,
                SuspendedByCase = owns,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1
            };
            writer.AddCase(next);
            History(next, null, DRAFT, reason, now);
            Notice(next, "AA", now);
        }, ct);
        return await ViewAsync(located.TenantId, types, ct);
    }
}
