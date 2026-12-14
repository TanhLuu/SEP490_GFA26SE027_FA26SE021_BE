using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;
public sealed class OpenAssociationReverificationCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<OpenAssociationReverificationCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(OpenAssociationReverificationCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var input = request.input;
        Platform();
        var codes = input.DocumentTypes;
        if (codes is not { Length: >= 1 and <= 10 } || codes.Distinct(StringComparer.Ordinal).Count() != codes.Length)
            throw new ApplicationValidationException("Choose 1 to 10 different document types.", "LEGAL_DOCUMENT_TYPES_INVALID");
        if (input.DueDays < 1 || input.DueDays > MaximumDueDays)
            throw new ApplicationValidationException("The deadline must be 1 to 14 days.", "LEGAL_DUE_DAYS_INVALID");
        if (!Enum.IsDefined(input.Severity))
            throw new ApplicationValidationException("Unknown severity.", "INVALID_SEVERITY");
        var reason = Text(input.Reason, 5, 1000, "LEGAL_REASON_REQUIRED");
        var types = await catalog.ListAsync(ct);
        if (codes.Any(code => types.All(t => t.Code != code)))
            throw new ConflictException("A requested document type is not shown to associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        // A request for a document every association must hold cannot be a mere reminder.
        var severity = codes.Any(code => types.Any(t => t.Code == code && t.Required)) ? AssociationVerificationSeverity.SUSPEND : input.Severity;
        await WriteAsync(tenantId, async (tenant, now) =>
        {
            if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
                throw Rule("TENANT_NOT_ACTIVE");
            if (await OpenAsync(tenantId, ct)is not null)
                throw Rule("LEGAL_VERIFICATION_ALREADY_OPEN");
            var current = new LegalVerificationCase
            {
                VerificationId = Guid.NewGuid(),
                TenantId = tenantId,
                Kind = AssociationVerificationKind.REVERIFICATION,
                Status = DRAFT,
                RequestedDocumentTypes = codes,
                Reason = reason,
                DueAt = now.AddDays(input.DueDays),
                Severity = severity,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1
            };
            writer.AddCase(current);
            History(current, null, DRAFT, reason, now);
            Notice(current, "AA", now);
        }, ct);
        return await ViewAsync(tenantId, types, ct);
    }
}
