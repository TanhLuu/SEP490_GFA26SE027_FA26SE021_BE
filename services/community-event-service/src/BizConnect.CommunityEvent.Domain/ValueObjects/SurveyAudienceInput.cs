using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record SurveyAudienceInput([property: System.Text.Json.Serialization.JsonRequired] SurveyAudienceType AudienceType, Guid? AudienceId = null);
