namespace BizConnect.CommunityEvent.Domain.Content;

// Targets validated by the survey membership boundary.
public sealed record AudienceTarget(string AudienceType, Guid AudienceId);
