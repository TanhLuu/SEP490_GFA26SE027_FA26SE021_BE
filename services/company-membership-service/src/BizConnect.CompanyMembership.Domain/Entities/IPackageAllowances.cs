namespace BizConnect.CompanyMembership.Domain.Entities;

public interface IPackageAllowances
{
    long? AiQuestionsPerMonth { get; }
    long? ConnectionRequestsPerMonth { get; }
    long? MeetingRequestsPerMonth { get; }
    long? MaxOpenBusinessNeeds { get; }
}
