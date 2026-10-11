using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

// Records are retained for assigned-administrator discovery, initial billing and history.
// Association creation goes exclusively through the Super Admin managed-tenant flow.
public sealed class AssociationRegistrationService(
    IAssociationRegistrationRepository repository,
    ICurrentAccount currentAccount) : IAssociationRegistrationService
{
    public async Task<IReadOnlyList<AssociationRegistrationListItemResponse>> GetMineAsync(
        CancellationToken cancellationToken)
    {
        var registrations = await repository.GetMineAsync(
            GetCurrentAccountId(),
            cancellationToken);
        return registrations.Select(MapListItem).ToArray();
    }

    public async Task<AssociationRegistrationResponse> GetMineByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken) =>
        Map(await repository.GetOwnedDetailsAsync(
            registrationId,
            GetCurrentAccountId(),
            cancellationToken)
            ?? throw RegistrationNotFound(registrationId));

    private Guid GetCurrentAccountId() => currentAccount.AccountId
        ?? throw new ForbiddenException("A valid authenticated account ID is required.");

    private static NotFoundException RegistrationNotFound(Guid id) =>
        new($"Association registration '{id}' was not found.");

    private static AssociationRegistrationResponse Map(AssociationRegistration registration) =>
        new(
            registration.AssociationRegistrationId,
            registration.SubmittedByAccountId,
            registration.LegalName,
            registration.ShortName,
            registration.ContactEmail,
            registration.ContactPhone,
            registration.AddressText,
            registration.RepresentativeName,
            registration.RepresentativeEmail,
            MapPlanVersion(registration.RequestedPlanVersion),
            registration.Status,
            registration.ApprovedTenantId,
            registration.SubmittedAt,
            registration.ReviewedAt,
            registration.ReviewedByAccountId,
            registration.RejectionReason,
            registration.CreatedAt,
            registration.UpdatedAt,
            registration.Version,
            registration.Documents.OrderBy(item => item.CreatedAt).Select(MapDocument).ToArray(),
            registration.InformationRequests
                .OrderBy(item => item.RequestedAt)
                .Select(MapInformationRequest)
                .ToArray(),
            registration.History.OrderBy(item => item.ChangedAt).Select(MapHistory).ToArray());

    private static AssociationRegistrationListItemResponse MapListItem(
        AssociationRegistration registration) =>
        new(
            registration.AssociationRegistrationId,
            registration.SubmittedByAccountId,
            registration.LegalName,
            registration.ShortName,
            registration.Status,
            MapPlanVersion(registration.RequestedPlanVersion),
            registration.SubmittedAt,
            registration.CreatedAt,
            registration.UpdatedAt,
            registration.Version);

    private static RequestedPlanVersionResponse? MapPlanVersion(PlanVersion? version) =>
        version is null
            ? null
            : new RequestedPlanVersionResponse(
                version.PlanVersionId,
                version.PlanId,
                version.Plan.Code,
                version.Plan.Name,
                version.VersionNo,
                version.PriceAmount,
                version.BillingPeriod,
                version.EffectiveFrom,
                version.EffectiveTo);

    private static AssociationRegistrationDocumentResponse MapDocument(
        AssociationRegistrationDocument document) =>
        new(
            document.AssociationRegistrationDocumentId,
            document.DocumentType,
            document.FileName,
            document.ObjectKey,
            document.MimeType,
            document.Checksum,
            document.UploadedByAccountId,
            document.CreatedAt);

    private static AssociationRegistrationInformationRequestResponse MapInformationRequest(
        AssociationRegistrationInformationRequest request) =>
        new(
            request.InformationRequestId,
            request.RequestedByAccountId,
            request.RequestMessage,
            request.Status,
            request.RequestedAt,
            request.RespondedAt,
            request.ResponseMessage,
            request.ClosedAt);

    private static AssociationRegistrationHistoryResponse MapHistory(
        AssociationRegistrationHistory history) =>
        new(
            history.AssociationRegistrationHistoryId,
            history.FromStatus,
            history.ToStatus,
            history.Reason,
            history.ChangedByAccountId,
            history.ChangedAt);
}
