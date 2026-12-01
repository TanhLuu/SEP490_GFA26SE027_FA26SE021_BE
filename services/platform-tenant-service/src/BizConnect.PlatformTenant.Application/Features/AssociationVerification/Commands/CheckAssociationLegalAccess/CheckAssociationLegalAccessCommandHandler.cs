using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CheckAssociationLegalAccess;
public sealed class CheckAssociationLegalAccessCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<CheckAssociationLegalAccessCommand>
{
    public Task Handle(CheckAssociationLegalAccessCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var write = request.write;
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        // Legal documents are the association's legal identity and the platform reviews what is submitted:
        // only its administrator handles them, never staff holding the profile permissions.
        if (!account.Roles.Contains(AssociationAdmin, StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("Only the association administrator manages legal documents.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
        return Task.CompletedTask;
    }

    private const string AssociationAdmin = "ASSOCIATION_ADMIN";
}
