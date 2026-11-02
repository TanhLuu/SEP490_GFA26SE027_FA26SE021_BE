namespace BizConnect.CommunityEvent.Domain.ValueObjects;
// Targets validated by the survey membership boundary.
public sealed record AudienceTarget(string AudienceType, Guid AudienceId);
