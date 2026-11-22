using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record SurveyAudienceInput([property: System.Text.Json.Serialization.JsonRequired] SurveyAudienceType AudienceType, Guid? AudienceId = null);
