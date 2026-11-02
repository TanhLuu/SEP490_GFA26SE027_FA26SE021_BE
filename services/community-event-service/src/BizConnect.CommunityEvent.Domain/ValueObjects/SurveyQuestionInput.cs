using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record SurveyQuestionInput(string QuestionText, [property: System.Text.Json.Serialization.JsonRequired] SurveyQuestionType QuestionType, bool IsRequired, int SortOrder = 0, IReadOnlyList<SurveyOptionInput>? Options = null);
