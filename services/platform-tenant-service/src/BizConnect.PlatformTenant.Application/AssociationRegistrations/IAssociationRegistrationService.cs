using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

public interface IAssociationRegistrationService
{
    Task<AssociationRegistrationResponse> CreateDraftAsync(
        CreateAssociationRegistrationRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssociationRegistrationListItemResponse>> GetMineAsync(
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> GetMineByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> UpdateAsync(
        Guid registrationId,
        UpdateAssociationRegistrationRequest request,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> SubmitAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> WithdrawAsync(
        Guid registrationId,
        WithdrawAssociationRegistrationRequest request,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationDocumentResponse> AddDocumentAsync(
        Guid registrationId,
        AddAssociationRegistrationDocumentRequest request,
        CancellationToken cancellationToken);

    Task DeleteDocumentAsync(
        Guid registrationId,
        Guid documentId,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> RespondToInformationRequestAsync(
        Guid registrationId,
        Guid informationRequestId,
        RespondRegistrationInformationRequest request,
        CancellationToken cancellationToken);

    Task<PagedResponse<AssociationRegistrationListItemResponse>> GetAdminPageAsync(
        AssociationRegistrationStatus? status,
        DateTimeOffset? submittedFrom,
        DateTimeOffset? submittedTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> GetAdminByIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> StartReviewAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> RequestInformationAsync(
        Guid registrationId,
        RequestRegistrationInformationRequest request,
        CancellationToken cancellationToken);

    Task<AssociationRegistrationResponse> RejectAsync(
        Guid registrationId,
        RejectAssociationRegistrationRequest request,
        CancellationToken cancellationToken);
}
