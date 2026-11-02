using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.ValueObjects;
public sealed record SurveyAnswerInput(Guid QuestionId, string? TextValue = null, decimal? NumberValue = null, IReadOnlyList<Guid>? OptionIds = null);
