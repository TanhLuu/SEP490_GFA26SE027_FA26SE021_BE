using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Surveys;
public sealed class Survey
{
    internal readonly List<SurveyAudience> _audiences = [];
    internal readonly List<SurveyQuestion> _questions = [];
    public Guid SurveyId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public SurveyStatus Status { get; set; } = SurveyStatus.DRAFT;
    public bool AnonymousResponse { get; set; }
    public DateTimeOffset? OpensAt { get; set; }
    public DateTimeOffset? ClosesAt { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public IReadOnlyCollection<SurveyAudience> Audiences => _audiences.AsReadOnly();
    public IReadOnlyCollection<SurveyQuestion> Questions => _questions.AsReadOnly();
}
