using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.AssociationRegistrations;

public sealed record CreateAssociationRegistrationRequest(
    string LegalName,
    string? ShortName,
    string ContactEmail,
    string? ContactPhone,
    string? AddressText,
    string RepresentativeName,
    string RepresentativeEmail,
    Guid? RequestedPlanVersionId);

public sealed record UpdateAssociationRegistrationRequest(
    string LegalName,
    string? ShortName,
    string ContactEmail,
    string? ContactPhone,
    string? AddressText,
    string RepresentativeName,
    string RepresentativeEmail,
    Guid? RequestedPlanVersionId);

public sealed record AddAssociationRegistrationDocumentRequest(
    string DocumentType,
    string FileName,
    string ObjectKey,
    string? MimeType,
    string? Checksum);

public sealed record WithdrawAssociationRegistrationRequest(string? Reason);

public sealed record RequestRegistrationInformationRequest(string Message);

public sealed record RespondRegistrationInformationRequest(string Message);

public sealed record RejectAssociationRegistrationRequest(string Reason);

public sealed record RequestedPlanVersionResponse(
    Guid PlanVersionId,
    Guid PlanId,
    string PlanCode,
    string PlanName,
    int VersionNo,
    decimal PriceAmount,
    string Currency,
    BillingPeriod BillingPeriod,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo);

public sealed record AssociationRegistrationDocumentResponse(
    Guid AssociationRegistrationDocumentId,
    string DocumentType,
    string FileName,
    string ObjectKey,
    string? MimeType,
    string? Checksum,
    Guid UploadedByAccountId,
    DateTimeOffset CreatedAt);

public sealed record AssociationRegistrationInformationRequestResponse(
    Guid InformationRequestId,
    Guid RequestedByAccountId,
    string RequestMessage,
    InformationRequestStatus Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? RespondedAt,
    string? ResponseMessage,
    DateTimeOffset? ClosedAt);

public sealed record AssociationRegistrationHistoryResponse(
    Guid AssociationRegistrationHistoryId,
    AssociationRegistrationStatus? FromStatus,
    AssociationRegistrationStatus ToStatus,
    string? Reason,
    Guid? ChangedByAccountId,
    DateTimeOffset ChangedAt);

public sealed record AssociationRegistrationResponse(
    Guid AssociationRegistrationId,
    Guid SubmittedByAccountId,
    string LegalName,
    string? ShortName,
    string ContactEmail,
    string? ContactPhone,
    string? AddressText,
    string RepresentativeName,
    string RepresentativeEmail,
    RequestedPlanVersionResponse? RequestedPlanVersion,
    AssociationRegistrationStatus Status,
    Guid? ApprovedTenantId,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    Guid? ReviewedByAccountId,
    string? RejectionReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    IReadOnlyCollection<AssociationRegistrationDocumentResponse> Documents,
    IReadOnlyCollection<AssociationRegistrationInformationRequestResponse> InformationRequests,
    IReadOnlyCollection<AssociationRegistrationHistoryResponse> History);

public sealed record AssociationRegistrationListItemResponse(
    Guid AssociationRegistrationId,
    Guid SubmittedByAccountId,
    string LegalName,
    string? ShortName,
    AssociationRegistrationStatus Status,
    RequestedPlanVersionResponse? RequestedPlanVersion,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version);

public sealed record PagedResponse<T>(
    IReadOnlyCollection<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
