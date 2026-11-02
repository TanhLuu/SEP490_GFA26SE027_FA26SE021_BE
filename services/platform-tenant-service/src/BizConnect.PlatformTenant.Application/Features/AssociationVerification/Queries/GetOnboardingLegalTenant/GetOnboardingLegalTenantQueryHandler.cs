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

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.GetOnboardingLegalTenant;
public sealed class GetOnboardingLegalTenantQueryHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<GetOnboardingLegalTenantQuery, Guid>
{
    public async Task<Guid> Handle(GetOnboardingLegalTenantQuery request, CancellationToken ct)
    {
        var registrationId = request.registrationId;
        if (!account.IsAuthenticated || account.IsSuperAdmin || account.AccountId is not { } actor)
            throw new ForbiddenException("The assigned association administrator is required.");
        var registration = await reader.RegistrationAsync(registrationId, ct);
        if (registration is null || registration.SubmittedByAccountId != actor)
            throw new NotFoundException("Association was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenantId)
            throw new ConflictException("The association has not been created yet.", "ASSOCIATION_NOT_ESTABLISHED");
        return tenantId;
    }
}
