namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public sealed record AssociationRegistrationHistoryResponse(Guid AssociationRegistrationHistoryId, string? FromStatus, string ToStatus, Guid? ChangedByAccountId, DateTimeOffset ChangedAt);
