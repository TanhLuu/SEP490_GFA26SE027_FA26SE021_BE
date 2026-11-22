namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
/// <summary>Directory entry for an association open to membership discovery: identity and public display name only.</summary>
/// <summary>LegalVerifiedAt: when the platform approved the association's legal dossier (null: not verified).</summary>
public sealed record AssociationDirectoryItemResponse(Guid TenantId, string DisplayName, string? ShortName, DateTimeOffset? LegalVerifiedAt = null);
